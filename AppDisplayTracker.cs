using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace MonitorSurround;

internal sealed record TrackedApp(uint RootPid, string Id, string Name, string? GdiDeviceName, float Peak, bool Muted);

internal sealed record WindowCandidate(
    nint Handle, uint Pid, int Left, int Top, int Right, int Bottom,
    string? GdiDeviceName, int MonitorWidth, int MonitorHeight,
    bool IsForeground, bool WasLastForeground, int ZOrder);

internal static class AppDisplayResolver
{
    public static uint ResolveRootPid(uint pid, IReadOnlyDictionary<uint, (uint ParentPid, string Name)> processTable)
    {
        if (!processTable.TryGetValue(pid, out var current)) return pid;
        uint cursor = pid;
        var visited = new HashSet<uint> { pid };
        for (int depth = 0; depth < 32; depth++)
        {
            if (current.ParentPid == 0 || !visited.Add(current.ParentPid)) break;
            if (!processTable.TryGetValue(current.ParentPid, out var parent)) break;
            if (!string.Equals(parent.Name, current.Name, StringComparison.OrdinalIgnoreCase)) break;
            cursor = current.ParentPid;
            current = parent;
        }
        return cursor;
    }

    public static HashSet<uint> CollectTreePids(uint rootPid, IReadOnlyDictionary<uint, (uint ParentPid, string Name)> processTable)
    {
        var pids = new HashSet<uint> { rootPid };
        foreach (var pid in processTable.Keys)
        {
            if (ResolveRootPid(pid, processTable) == rootPid)
                pids.Add(pid);
        }
        return pids;
    }

    public static Dictionary<uint, uint> MapCoveredDescendants(
        IReadOnlyCollection<uint> rootPids,
        IReadOnlyDictionary<uint, (uint ParentPid, string Name)> processTable)
    {
        var covered = new Dictionary<uint, uint>();
        foreach (uint pid in rootPids)
        {
            uint cursor = pid;
            uint? topAncestor = null;
            var visited = new HashSet<uint> { pid };
            for (int depth = 0; depth < 32; depth++)
            {
                if (!processTable.TryGetValue(cursor, out var info) || info.ParentPid == 0 || !visited.Add(info.ParentPid))
                    break;
                cursor = info.ParentPid;
                if (rootPids.Contains(cursor))
                    topAncestor = cursor;
            }
            if (topAncestor is uint ancestor)
                covered[pid] = ancestor;
        }
        return covered;
    }

    public static string? PickBestDisplay(IReadOnlyList<WindowCandidate> candidates)
    {
        string? bestDisplay = null;
        long bestScore = long.MinValue;
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate.GdiDeviceName)) continue;
            int width = candidate.Right - candidate.Left;
            int height = candidate.Bottom - candidate.Top;
            if (width < 120 || height < 80) continue;

            long score = 0;
            if (candidate.MonitorWidth > 0 && candidate.MonitorHeight > 0 &&
                width >= candidate.MonitorWidth * 0.95 && height >= candidate.MonitorHeight * 0.95)
            {
                score += 100_000;
            }
            if (candidate.IsForeground) score += 50_000;
            if (candidate.WasLastForeground) score += 20_000;

            long area = (long)width * height;
            score += Math.Min(10_000, area / 200);
            score -= (long)candidate.ZOrder * 10;

            if (score > bestScore)
            {
                bestScore = score;
                bestDisplay = candidate.GdiDeviceName;
            }
        }
        return bestDisplay;
    }
}

internal sealed class AppDisplayTracker : IDisposable
{
    private const uint Th32csSnapProcess = 0x00000002;
    private const uint DwmwaCloaked = 14;
    private const uint MonitorDefaultToNearest = 2;
    private const int GraceMs = 5000;

    private readonly string endpointId;
    private readonly uint selfPid = (uint)Environment.ProcessId;
    private readonly Dictionary<uint, long> lastActiveTicks = [];
    private readonly Dictionary<uint, nint> lastForegroundWindow = [];
    private readonly Dictionary<uint, string> cachedNames = [];
    private readonly object disposeGate = new();
    private bool disposed;

    public AppDisplayTracker(string endpointId)
    {
        this.endpointId = endpointId;
    }

    public TrackedApp[] Poll()
    {
        lock (disposeGate)
        {
            if (disposed || !OperatingSystem.IsWindows()) return [];
        }

        long now = Environment.TickCount64;
        var processTable = ReadProcessTable();

        var sessionStats = new Dictionary<uint, (float Peak, bool AnyUnmuted, bool IsActive)>();
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDevice(endpointId);
            var manager = device.AudioSessionManager;
            try
            {
                var sessions = manager.Sessions;
                for (int i = 0; i < sessions.Count; i++)
                {
                    using var session = sessions[i];
                    uint pid = session.GetProcessID;
                    if (pid == 0 || pid == selfPid || session.IsSystemSoundsSession) continue;

                    float peak = 0;
                    bool muted = false;
                    try { peak = session.AudioMeterInformation.MasterPeakValue; }
                    catch (COMException) { }
                    try { muted = session.SimpleAudioVolume.Mute; }
                    catch (COMException) { }

                    bool active = session.State == AudioSessionState.AudioSessionStateActive || peak >= 0.0001f;
                    uint rootPid = AppDisplayResolver.ResolveRootPid(pid, processTable);
                    if (active) lastActiveTicks[rootPid] = now;

                    if (sessionStats.TryGetValue(rootPid, out var existing))
                    {
                        sessionStats[rootPid] = (
                            Math.Max(existing.Peak, peak),
                            existing.AnyUnmuted || !muted,
                            existing.IsActive || active);
                    }
                    else
                    {
                        sessionStats[rootPid] = (peak, !muted, active);
                    }
                }
            }
            finally
            {
                manager.Dispose();
            }
        }
        catch (COMException)
        {
            return [];
        }

        var trackedPids = new List<uint>();
        foreach (var (rootPid, stats) in sessionStats)
        {
            bool recent = lastActiveTicks.TryGetValue(rootPid, out long last) && now - last <= GraceMs;
            if ((stats.IsActive || recent) && processTable.ContainsKey(rootPid))
                trackedPids.Add(rootPid);
        }

        // Also keep tracked apps still alive inside the grace window even if a session briefly disappeared.
        foreach (var (rootPid, last) in lastActiveTicks.ToArray())
        {
            if (now - last > GraceMs || !processTable.ContainsKey(rootPid))
            {
                lastActiveTicks.Remove(rootPid);
                lastForegroundWindow.Remove(rootPid);
                cachedNames.Remove(rootPid);
                continue;
            }
            if (!sessionStats.ContainsKey(rootPid))
            {
                trackedPids.Add(rootPid);
                sessionStats[rootPid] = (0f, true, false);
            }
        }

        if (trackedPids.Count == 0) return [];

        var covered = AppDisplayResolver.MapCoveredDescendants(trackedPids, processTable);
        if (covered.Count > 0)
        {
            foreach (var (childRoot, ancestorRoot) in covered)
            {
                if (sessionStats.TryGetValue(childRoot, out var childStats) &&
                    sessionStats.TryGetValue(ancestorRoot, out var ancestorStats))
                {
                    sessionStats[ancestorRoot] = (
                        Math.Max(ancestorStats.Peak, childStats.Peak),
                        ancestorStats.AnyUnmuted || childStats.AnyUnmuted,
                        ancestorStats.IsActive || childStats.IsActive);
                }
                if (lastActiveTicks.TryGetValue(childRoot, out long childTicks))
                {
                    if (!lastActiveTicks.TryGetValue(ancestorRoot, out long ancTicks) || childTicks > ancTicks)
                        lastActiveTicks[ancestorRoot] = childTicks;
                }
                trackedPids.Remove(childRoot);
            }
        }

        trackedPids.Sort();

        var pidToRoot = new Dictionary<uint, uint>();
        foreach (uint rootPid in trackedPids)
        {
            foreach (uint treePid in AppDisplayResolver.CollectTreePids(rootPid, processTable))
                pidToRoot.TryAdd(treePid, rootPid);
        }
        foreach (var (childRoot, ancestorRoot) in covered)
        {
            foreach (uint treePid in AppDisplayResolver.CollectTreePids(childRoot, processTable))
                pidToRoot.TryAdd(treePid, ancestorRoot);
        }

        var candidatesByRoot = trackedPids.ToDictionary(pid => pid, _ => new List<WindowCandidate>());
        CollectWindowCandidates(processTable, pidToRoot, candidatesByRoot);

        var result = new TrackedApp[trackedPids.Count];
        for (int i = 0; i < trackedPids.Count; i++)
        {
            uint rootPid = trackedPids[i];
            var stats = sessionStats[rootPid];
            string? gdiName = AppDisplayResolver.PickBestDisplay(candidatesByRoot[rootPid]);
            string name = ResolveDisplayName(rootPid, processTable);
            result[i] = new TrackedApp(rootPid, $"pid:{rootPid}", name, gdiName, stats.Peak, !stats.AnyUnmuted);
        }
        return result;
    }

    private string ResolveDisplayName(uint rootPid, IReadOnlyDictionary<uint, (uint ParentPid, string Name)> processTable)
    {
        if (cachedNames.TryGetValue(rootPid, out var cached)) return cached;
        string raw = processTable.TryGetValue(rootPid, out var info) ? info.Name : $"App {rootPid}";
        string name = raw.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? raw[..^4] : raw;
        if (name.Length > 0 && char.IsLower(name[0]))
            name = char.ToUpperInvariant(name[0]) + name[1..];
        if (name.Length > 22) name = name[..22];
        cachedNames[rootPid] = name;
        return name;
    }

    private void CollectWindowCandidates(
        IReadOnlyDictionary<uint, (uint ParentPid, string Name)> processTable,
        IReadOnlyDictionary<uint, uint> pidToRoot,
        IReadOnlyDictionary<uint, List<WindowCandidate>> candidatesByRoot)
    {
        nint foreground = GetForegroundWindow();
        int zOrder = 0;

        EnumWindowsProc topCallback = (hwnd, lParam) =>
        {
            zOrder++;
            if (!IsWindowVisible(hwnd) || IsIconic(hwnd)) return true;
            if (DwmGetWindowAttribute(hwnd, DwmwaCloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                return true;
            if (!GetWindowRect(hwnd, out var rect)) return true;
            if (rect.Right - rect.Left < 120 || rect.Bottom - rect.Top < 80) return true;

            GetWindowThreadProcessId(hwnd, out uint winPid);
            if (!pidToRoot.TryGetValue(winPid, out uint rootPid))
            {
                if (!processTable.TryGetValue(winPid, out var proc) ||
                    !proc.Name.Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                uint matchedChildRoot = 0;
                EnumWindowsProc childCallback = (child, childParam) =>
                {
                    GetWindowThreadProcessId(child, out uint childPid);
                    if (pidToRoot.TryGetValue(childPid, out uint childRoot))
                    {
                        matchedChildRoot = childRoot;
                        return false;
                    }
                    return true;
                };
                EnumChildWindows(hwnd, childCallback, IntPtr.Zero);
                GC.KeepAlive(childCallback);
                if (matchedChildRoot == 0) return true;
                rootPid = matchedChildRoot;
            }

            nint monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
            if (monitor == IntPtr.Zero) return true;

            var mi = new MonitorInfoEx { Size = (uint)Marshal.SizeOf<MonitorInfoEx>() };
            if (!GetMonitorInfoW(monitor, ref mi)) return true;

            bool isForeground = hwnd == foreground;
            if (isForeground) lastForegroundWindow[rootPid] = hwnd;
            bool wasLastForeground = lastForegroundWindow.TryGetValue(rootPid, out nint lastFg) && lastFg == hwnd;

            candidatesByRoot[rootPid].Add(new WindowCandidate(
                hwnd,
                winPid,
                rect.Left,
                rect.Top,
                rect.Right,
                rect.Bottom,
                mi.DeviceName,
                mi.Monitor.Right - mi.Monitor.Left,
                mi.Monitor.Bottom - mi.Monitor.Top,
                isForeground,
                wasLastForeground,
                zOrder));
            return true;
        };

        EnumWindows(topCallback, IntPtr.Zero);
        GC.KeepAlive(topCallback);
    }

    private static Dictionary<uint, (uint ParentPid, string Name)> ReadProcessTable()
    {
        var table = new Dictionary<uint, (uint ParentPid, string Name)>();
        IntPtr snapshot = CreateToolhelp32Snapshot(Th32csSnapProcess, 0);
        if (snapshot == IntPtr.Zero || snapshot == new IntPtr(-1)) return table;
        try
        {
            var entry = new ProcessEntry32 { Size = (uint)Marshal.SizeOf<ProcessEntry32>() };
            if (!Process32FirstW(snapshot, ref entry)) return table;
            do
            {
                table[entry.ProcessId] = (entry.ParentProcessId, entry.ExeFile ?? "");
            }
            while (Process32NextW(snapshot, ref entry));
        }
        finally
        {
            CloseHandle(snapshot);
        }
        return table;
    }

    public void Dispose()
    {
        lock (disposeGate)
        {
            disposed = true;
        }
    }

    private delegate bool EnumWindowsProc(nint hwnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public uint Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string? DeviceName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry32
    {
        public uint Size;
        public uint Usage;
        public uint ProcessId;
        public nuint DefaultHeapId;
        public uint ModuleId;
        public uint Threads;
        public uint ParentProcessId;
        public int PriClassBase;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string? ExeFile;
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern bool Process32FirstW(IntPtr snapshot, ref ProcessEntry32 entry);

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern bool Process32NextW(IntPtr snapshot, ref ProcessEntry32 entry);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool EnumChildWindows(nint parent, EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool GetWindowRect(nint hwnd, out Rect rect);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint MonitorFromWindow(nint hwnd, uint flags);

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfoEx info);

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmGetWindowAttribute(nint hwnd, uint attribute, out int value, int size);
}
