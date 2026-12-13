using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;

namespace MonitorSurround;

internal sealed record DisplayInfo(string Key, string Name, decimal Width, decimal Height, int Rotation)
{
    public Guid? ContainerId { get; init; }
    public string? GdiName { get; init; }
}

internal sealed record DisplayMatchCandidate(string Id, string Label, bool IsDisplay, bool Enabled, DisplayInfo? Physical);

internal static class DisplayDiscovery
{
    private const uint OnlyActivePaths = 2;
    private const uint GetSourceName = 1;
    private const uint GetTargetName = 2;
    private const uint IndirectVirtual = 17;
    private const int InsufficientBuffer = 122;
    private const uint GuidPropertyType = 13;
    private static readonly Guid MonitorInterface = new("e6f07b5f-ee97-4a90-b076-33f57bf4eaa7");
    private static readonly Guid SystemContainer = new("00000000-0000-0000-ffff-ffffffffffff");
    private static readonly DevicePropertyKey ContainerKey = new(new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), 2);

    public static DisplayInfo[] Discover()
    {
        if (!OperatingSystem.IsWindows()) return [];

        // Paths can change between the size query and the read during a hot plug.
        for (int attempt = 0; attempt < 4; attempt++)
        {
            if (GetDisplayConfigBufferSizes(OnlyActivePaths, out uint pathCount, out uint modeCount) != 0)
                return [];
            if (pathCount == 0) return [];

            var paths = new PathInfo[pathCount];
            int result = QueryDisplayConfig(OnlyActivePaths, ref pathCount, paths, ref modeCount,
                new ModeInfo[modeCount], IntPtr.Zero);
            if (result == InsufficientBuffer) continue;
            if (result != 0) return [];

            var displays = new Dictionary<string, DisplayInfo>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < pathCount; index++)
            {
                var display = ReadDisplay(paths[index].Source, paths[index].Target);
                if (display != null) displays.TryAdd(display.Key, display);
            }
            return displays.Values.ToArray();
        }
        return [];
    }

    public static DisplayInfo? MatchAudioEndpoint(string endpointId, IReadOnlyList<DisplayInfo> displays)
    {
        if (AudioContainerId(endpointId) is not Guid container) return null;
        var matches = displays.Where(display => display.ContainerId == container).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    public static int MatchGdiDisplay(string? gdiName, IReadOnlyList<DisplayMatchCandidate> candidates,
        IReadOnlyList<DisplayInfo> allDisplays)
    {
        if (string.IsNullOrWhiteSpace(gdiName)) return -1;

        int fallbackIndex = -1;
        for (int i = 0; i < candidates.Count; i++)
        {
            if (!string.Equals(candidates[i].Physical?.GdiName, gdiName, StringComparison.OrdinalIgnoreCase)) continue;
            if (candidates[i].Enabled) return i;
            if (fallbackIndex < 0) fallbackIndex = i;
        }
        if (fallbackIndex >= 0) return fallbackIndex;

        var display = allDisplays.FirstOrDefault(item =>
            string.Equals(item.GdiName, gdiName, StringComparison.OrdinalIgnoreCase));
        if (display == null || string.IsNullOrWhiteSpace(display.Name)) return -1;

        var nameMatches = new List<int>();
        for (int i = 0; i < candidates.Count; i++)
        {
            var candidate = candidates[i];
            if (!candidate.IsDisplay || candidate.Physical != null || string.IsNullOrWhiteSpace(candidate.Label)) continue;
            if (candidate.Label.Contains(display.Name, StringComparison.OrdinalIgnoreCase) ||
                display.Name.Contains(candidate.Label, StringComparison.OrdinalIgnoreCase))
            {
                nameMatches.Add(i);
            }
        }
        if (nameMatches.Count == 1) return nameMatches[0];
        var enabledMatches = nameMatches.Where(idx => candidates[idx].Enabled).ToArray();
        return enabledMatches.Length == 1 ? enabledMatches[0] : -1;
    }

    public static Guid? AudioContainerId(string endpointId)
    {
        if (!OperatingSystem.IsWindows() || endpointId.Length > 128 ||
            endpointId.Any(character => !char.IsAsciiHexDigit(character) && character is not ('.' or '{' or '}' or '-')))
            return null;
        return ReadContainerId(@"SWD\MMDEVAPI\" + endpointId);
    }

    private static DisplayInfo? ReadDisplay(SourcePath source, TargetPath target)
    {
        if (target.Available == 0 || target.OutputTechnology == IndirectVirtual) return null;
        var info = new TargetName
        {
            Header = new DeviceInfoHeader
            {
                Type = GetTargetName,
                Size = (uint)Marshal.SizeOf<TargetName>(),
                Adapter = target.Adapter,
                Id = target.Id
            }
        };
        if (DisplayConfigGetDeviceInfo(ref info) != 0 || !TryMonitorInstance(info.Path, out var model, out var instance))
            return null;

        var sourceInfo = new SourceName
        {
            Header = new DeviceInfoHeader
            {
                Type = GetSourceName,
                Size = (uint)Marshal.SizeOf<SourceName>(),
                Adapter = source.Adapter,
                Id = source.Id
            }
        };
        string? gdiName = DisplayConfigGetDeviceInfo(ref sourceInfo) == 0 && !string.IsNullOrWhiteSpace(sourceInfo.ViewGdiDeviceName)
            ? sourceInfo.ViewGdiDeviceName.Trim() : null;

        var (width, height) = ReadSize(instance);
        string name = string.IsNullOrWhiteSpace(info.FriendlyName) ? model : info.FriendlyName.Trim();
        int rotation = target.Rotation is >= 1 and <= 4 ? ((int)target.Rotation - 1) * 90 : 0;
        return new DisplayInfo(info.Path!, name, width, height, rotation)
        {
            ContainerId = ReadContainerId(instance),
            GdiName = gdiName
        };
    }

    private static bool TryMonitorInstance(string? path, out string model, out string instance)
    {
        model = instance = "";
        var parts = path?.Split('#');
        if (parts is not { Length: 4 } || !parts[0].Equals(@"\\?\DISPLAY", StringComparison.OrdinalIgnoreCase) ||
            !Guid.TryParse(parts[3], out var interfaceId) || interfaceId != MonitorInterface ||
            !IsDevicePathPart(parts[1]) || !IsDevicePathPart(parts[2]))
            return false;

        model = parts[1];
        instance = $@"DISPLAY\{model}\{parts[2]}";
        return true;
    }

    private static bool IsDevicePathPart(string part) => part.Length > 0 &&
        part.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '&' or '-');

    private static (decimal Width, decimal Height) ReadSize(string instance)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\{instance}\Device Parameters");
            if (key?.GetValue("EDID") is not byte[] { Length: >= 128 } edid) return (0, 0);
            ReadOnlySpan<byte> header = [0, 255, 255, 255, 255, 255, 255, 0];
            if (!edid.AsSpan(0, 8).SequenceEqual(header)) return (0, 0);

            int checksum = 0;
            foreach (byte value in edid.AsSpan(0, 128)) checksum += value;
            // A zero in either dimension means the EDID does not report a physical size pair.
            return checksum % 256 == 0 && edid[21] > 0 && edid[22] > 0
                ? (edid[21] / 100m, edid[22] / 100m)
                : (0, 0);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            return (0, 0);
        }
    }

    private static Guid? ReadContainerId(string instance)
    {
        uint size = 16;
        if (CM_Locate_DevNode(out uint node, instance, 0) != 0 ||
            CM_Get_DevNode_Property(node, in ContainerKey, out uint type, out Guid container, ref size, 0) != 0 ||
            type != GuidPropertyType || size != 16 || container == Guid.Empty || container == SystemContainer)
            return null;
        return container;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdapterId
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SourcePath
    {
        public AdapterId Adapter;
        public uint Id, ModeIndex, Status;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TargetPath
    {
        public AdapterId Adapter;
        public uint Id, ModeIndex, OutputTechnology, Rotation, Scaling;
        public uint RefreshNumerator, RefreshDenominator, ScanLineOrdering, Available, Status;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PathInfo
    {
        public SourcePath Source;
        public TargetPath Target;
        public uint Flags;
    }

    // DISPLAYCONFIG_MODE_INFO is a 16-byte header followed by a 48-byte union aligned to 8 bytes.
    [StructLayout(LayoutKind.Explicit, Size = 64)]
    private struct ModeInfo
    {
        [FieldOffset(16)] public ulong ModeData;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceInfoHeader
    {
        public uint Type, Size;
        public AdapterId Adapter;
        public uint Id;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SourceName
    {
        public DeviceInfoHeader Header;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string? ViewGdiDeviceName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct TargetName
    {
        public DeviceInfoHeader Header;
        public uint Flags, OutputTechnology;
        public ushort ManufactureId, ProductCodeId;
        public uint ConnectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string? FriendlyName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string? Path;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct DevicePropertyKey(Guid format, uint property)
    {
        public readonly Guid Format = format;
        public readonly uint Property = property;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] PathInfo[] pathInfo,
        ref uint modes, [Out] ModeInfo[] modeInfo, IntPtr topology);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int DisplayConfigGetDeviceInfo(ref SourceName info);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int DisplayConfigGetDeviceInfo(ref TargetName info);

    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Locate_DevNodeW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint CM_Locate_DevNode(out uint node, string instance, uint flags);

    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_DevNode_PropertyW", ExactSpelling = true)]
    private static extern uint CM_Get_DevNode_Property(uint node, in DevicePropertyKey key, out uint type,
        out Guid property, ref uint size, uint flags);
}
