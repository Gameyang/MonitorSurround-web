using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MonitorSurround;

internal enum PlaybackTest
{
    None,
    Device,
    Spatial,
    Simultaneous
}

internal sealed record Endpoint(string Id, string Name, bool Display, bool Default, string Label)
{
    public override string ToString() => Default
        ? L.F("{0} · Windows 기본", "{0} · Windows default", "{0} · Windows既定", "{0} · Windows 默认", Label)
        : Label;

    public static Endpoint? GetDefault()
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = GetDefaultDevice(enumerator);
        return device == null ? null : Describe(device, device.ID);
    }

    public static Endpoint[] Discover()
    {
        using var enumerator = new MMDeviceEnumerator();
        using var defaultDevice = GetDefaultDevice(enumerator);
        var devices = new List<Endpoint>();
        foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            using (device)
                devices.Add(Describe(device, defaultDevice?.ID));
        }
        return devices.OrderByDescending(device => device.Display).ThenBy(device => device.Name)
            .Select(device => devices.Count(other => other.Label == device.Label) == 1 ? device
                : device with { Label = device.Label + " · " + device.Id[^7..^1] })
            .ToArray();
    }

    private static MMDevice? GetDefaultDevice(MMDeviceEnumerator enumerator)
    {
        try { return enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia); }
        catch (COMException error) when (error.HResult == unchecked((int)0x80070490)) // E_NOTFOUND
        {
            return null;
        }
    }

    private static Endpoint Describe(MMDevice device, string? defaultId)
    {
        var property = device.Properties[PropertyKeys.PKEY_AudioEndpoint_FormFactor];
        // mmdeviceapi.h EndpointFormFactor.DigitalAudioDisplayDevice.
        bool display = property?.Value is uint form && form == 9;
        string name = device.FriendlyName;
        string adapter = $"({device.DeviceFriendlyName})";
        string label = display && name.EndsWith(adapter, StringComparison.Ordinal) && name.Length > adapter.Length
            ? name[..^adapter.Length].TrimEnd() : name;
        return new Endpoint(device.ID, name, display, device.ID == defaultId, label);
    }
}

internal sealed class AudioSession : IDisposable
{
    private sealed record Output(Endpoint Device, SpeakerBuffer Buffer, IWavePlayer Player);

    private sealed class RenderPipeline(SourceFormat source, Output[] outputs, bool expand, OutputMode mode,
        SpeakerSetup[] layout, SoundPosition? position)
    {
        private readonly SpatialMixer mixer = new(source, layout, expand, mode, position);
        private readonly float[][] mixed = outputs.Select(_ => new float[512 * 2]).ToArray();

        public void UpdateLayout(SpeakerSetup[] layout, SoundPosition? position) => mixer.UpdateLayout(layout, position);

        public void Feed(ReadOnlySpan<byte> data, float sourceGain = 1)
        {
            int frameSize = source.Format.BlockAlign;
            while (data.Length >= frameSize)
            {
                int frames = Math.Min(512, data.Length / frameSize);
                int bytes = frames * frameSize;
                mixer.Mix(data[..bytes], mixed, sourceGain);
                for (int output = 0; output < outputs.Length; output++)
                    outputs[output].Buffer.Add(mixed[output].AsSpan(0, frames * 2));
                data = data[bytes..];
            }
        }
    }

    private sealed class LoopbackCapture(MMDevice device) : WasapiCapture(device, true, 40)
    {
        protected override AudioClientStreamFlags GetAudioClientStreamFlags() => AudioClientStreamFlags.Loopback;
    }

    private readonly List<Output> outputs = [];
    private readonly CancellationTokenSource cancel = new();
    private readonly SynchronizationContext context;
    private readonly bool expand;
    private readonly OutputMode mode;
    private readonly SourceFormat source;
    private readonly Endpoint[] speakers;
    private readonly Dictionary<string, SpeakerSetup> layout;
    private readonly int bufferMs;
    private readonly bool endpointMix, raw, testing;
    private readonly object captureGate = new();
    private readonly LiveInputBuffer? liveInput;
    private SoundPosition? position;
    private volatile RenderPipeline? pipeline;
    private volatile Output[] active = [];
    private IWaveProvider? file;
    private LoopbackCapture? capture;
    private MMDevice? inputDevice;
    private AudioEndpointVolume? sourceVolume;
    private bool sourceUsesHardwareVolume;
    private volatile float sourceGain = 1;
    private Task? reader;
    private bool disposed;

    public string Format => L.F("{0}채널 · {1:0.#} kHz", "{0} ch · {1:0.#} kHz",
        "{0}チャンネル · {1:0.#} kHz", "{0} 声道 · {1:0.#} kHz", source.Format.Channels, source.Format.SampleRate / 1000.0);
    public int OutputCount => active.Length;
    public int RawOutputCount => active.Count(output => output.Player is DeviceMixOutput { RawActive: true });
    public int SelectedOutputCount => speakers.Length;
    public bool IsLive => liveInput != null;
    public float SourceGain => sourceGain;
    public List<string> Warnings { get; } = [];
    public event Action<AudioSession, string, bool>? StatusChanged;

    private AudioSession(SourceFormat source, bool expand, OutputMode mode,
        IReadOnlyList<(Endpoint, SpeakerSetup)> speakers, int bufferMs, bool live, bool endpointMix, bool raw,
        bool testing, SoundPosition? position)
    {
        this.source = source;
        this.expand = expand;
        this.mode = mode;
        this.speakers = speakers.Select(pair => pair.Item1).ToArray();
        layout = speakers.ToDictionary(pair => pair.Item1.Id, pair => pair.Item2, StringComparer.OrdinalIgnoreCase);
        this.bufferMs = bufferMs;
        this.endpointMix = endpointMix;
        this.raw = raw;
        this.testing = testing;
        this.position = testing ? null : position;
        liveInput = live ? new LiveInputBuffer(source) : null;
        context = SynchronizationContext.Current ?? throw new InvalidOperationException(L.T(
            "Windows UI 컨텍스트가 필요합니다.", "A Windows UI context is required.",
            "WindowsのUIコンテキストが必要です。", "需要 Windows UI 上下文。"));
    }

    public static AudioSession Start(Endpoint? input, string? wav, IReadOnlyList<(Endpoint, SpeakerSetup)> speakers,
        int bufferMs, bool expand, OutputMode mode = OutputMode.Spatial, PlaybackTest test = PlaybackTest.None,
        bool mirrorDefault = false, bool raw = false, bool endpointMix = false, bool compensateSource = true,
        SoundPosition? position = null)
    {
        if (mirrorDefault && input == null) throw new InvalidOperationException(L.T(
            "Windows 기본 재생 장치를 찾을 수 없습니다.", "The Windows default playback device could not be found.",
            "Windowsの既定の再生デバイスが見つかりません。", "找不到 Windows 默认播放设备。"));
        if (input != null && mirrorDefault)
            speakers = speakers.Where(pair => !Matches(pair.Item1.Id, input.Id)).ToArray();
        if (speakers.Count == 0) throw new InvalidOperationException(mirrorDefault
            ? L.T("Windows 기본 스피커에 더해 소리를 보낼 장치를 한 대 이상 선택하세요.",
                "Select at least one device to play alongside the Windows default speakers.",
                "Windowsの既定のスピーカーに加えて再生するデバイスを1台以上選択してください。",
                "请至少选择一台与 Windows 默认扬声器一起播放的设备。")
            : L.T("출력할 장치를 한 대 이상 선택하세요.", "Select at least one output device.",
                "出力デバイスを1台以上選択してください。", "请至少选择一台输出设备。"));
        if (input != null && speakers.Any(pair => Matches(pair.Item1.Id, input.Id)))
            throw new InvalidOperationException(L.T(
                "소리를 받을 장치는 출력 목록에서 해제하세요. 같은 장치를 선택하면 소리가 되돌아옵니다.",
                "Deselect the input device from the output list. Using it for both causes audio feedback.",
                "入力デバイスを出力一覧で選択解除してください。同じデバイスを使うと音がループします。",
                "请在输出列表中取消选中输入设备。同时用于输入和输出会造成音频回授。"));
        if (input == null && wav == null && test == PlaybackTest.None)
            throw new InvalidOperationException(L.T("재생할 WAV 파일을 선택하세요.", "Select a WAV file to play.",
                "再生するWAVファイルを選択してください。", "请选择要播放的 WAV 文件。"));

        using var enumerator = new MMDeviceEnumerator();
        MMDevice? captureDevice = input == null ? null : enumerator.GetDevice(input.Id);
        IWaveProvider? file = null;
        AudioSession? session = null;
        try
        {
            using var captureClient = captureDevice?.AudioClient;
            OutputMode outputMode = test switch
            {
                PlaybackTest.Device => OutputMode.Direct,
                PlaybackTest.Spatial => OutputMode.Spatial,
                PlaybackTest.Simultaneous => OutputMode.Simultaneous,
                _ => mirrorDefault ? OutputMode.Simultaneous : mode
            };
            file = test != PlaybackTest.None ? new TestTone(test) : wav == null ? null : new WaveFileReader(wav);
            WaveFormat format = file?.WaveFormat ?? captureClient!.MixFormat;
            session = new AudioSession(new SourceFormat(format), expand && test == PlaybackTest.None,
                outputMode, speakers, bufferMs, captureDevice != null, mirrorDefault || endpointMix, raw,
                test != PlaybackTest.None, position) { file = file };
            if (captureDevice != null)
            {
                session.capture = new LoopbackCapture(captureDevice) { WaveFormat = format };
                session.inputDevice = captureDevice;
                captureDevice = null;
                if (mirrorDefault && compensateSource) session.WatchSourceVolume();
            }
            else
                session.StartOutputs();
            session.StartSource();
            return session;
        }
        catch
        {
            if (session != null) session.Dispose();
            else (file as IDisposable)?.Dispose();
            throw;
        }
        finally
        {
            captureDevice?.Dispose();
        }
    }

    private static bool Matches(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    public float Peak(string id) => active.FirstOrDefault(output => output.Device.Id == id)?.Buffer.Peak ?? 0;

    public void UpdateLayout(IReadOnlyList<SpeakerSetup> layout, SoundPosition? position)
    {
        if (disposed || testing) return;
        bool changed = position != this.position;
        foreach (var setup in layout)
        {
            if (!this.layout.TryGetValue(setup.Id, out var previous) || setup == previous) continue;
            this.layout[setup.Id] = setup;
            changed = true;
        }
        if (!changed) return;
        this.position = position;

        var current = active;
        if (current.Length == 0) return;
        var currentLayout = current.Select(output => this.layout[output.Device.Id]).ToArray();
        pipeline?.UpdateLayout(currentLayout, position);
        float farthest = FarthestSpeaker();
        for (int index = 0; index < current.Length; index++)
        {
            var (left, right) = Delays(currentLayout[index], farthest);
            current[index].Buffer.UpdateDelay(left, right);
        }
    }

    public bool UpdateLiveOutputs()
    {
        if (liveInput == null) return false;
        float previousGain = sourceGain;
        RefreshSourceGain();
        lock (captureGate)
        {
            if (sourceGain == 0) liveInput.Reset();
            long now = Stopwatch.GetTimestamp();
            bool hasSignal = liveInput.IsSignalRecent(now);
            if (hasSignal && active.Length > 0 && liveInput.CapturePaused(now))
            {
                foreach (var output in active)
                    output.Buffer.FlushLiveTail();
            }
            if (hasSignal == (active.Length > 0)) return previousGain != sourceGain;
            if (!hasSignal) UpdateOutputs([]);
        }

        if (outputs.Count > 0)
        {
            CloseOutputs();
            Warnings.Clear();
        }
        else
        {
            StartOutputs();
        }
        return true;
    }

    private void WatchSourceVolume()
    {
        try
        {
            var volume = inputDevice!.AudioEndpointVolume;
            sourceUsesHardwareVolume = (volume.HardwareSupport & EEndpointHardwareSupport.Volume) != 0;
            sourceVolume = volume;
            RefreshSourceGain();
        }
        catch (Exception error) when (error is COMException or NotImplementedException or NotSupportedException)
        {
            sourceVolume = null;
        }
    }

    private void RefreshSourceGain()
    {
        if (sourceVolume == null) return;
        try
        {
            sourceGain = SpatialMixer.SourceVolumeGain(sourceUsesHardwareVolume ? 0 : sourceVolume.MasterVolumeLevel,
                sourceUsesHardwareVolume, sourceVolume.Mute);
        }
        catch (Exception error) when (error is COMException or NotImplementedException or NotSupportedException)
        {
            sourceVolume = null;
            sourceGain = 1;
        }
    }

    private void StartOutputs()
    {
        using var enumerator = new MMDeviceEnumerator();
        float farthest = FarthestSpeaker();
        foreach (var endpoint in speakers)
            OpenOutput(enumerator, endpoint, layout[endpoint.Id], bufferMs, farthest);
        if (outputs.Count == 0)
            throw new InvalidOperationException(L.F("출력을 열 수 없습니다. {0}", "Could not open the outputs. {0}",
                "出力を開けませんでした。 {0}", "无法打开输出。 {0}", string.Join(" ", Warnings)));

        lock (captureGate)
        {
            UpdateOutputs(outputs.ToArray());
            if (liveInput != null)
            {
                foreach (var buffered in liveInput.Drain())
                    pipeline!.Feed(buffered, sourceGain);
            }
        }
        foreach (var output in outputs)
            output.Player.Play();
    }

    private void CloseOutputs()
    {
        var closing = outputs.ToArray();
        outputs.Clear();
        foreach (var output in closing)
            output.Player.Dispose();
    }

    private void OpenOutput(MMDeviceEnumerator enumerator, Endpoint endpoint, SpeakerSetup setup, int bufferMs,
        float farthest)
    {
        IWavePlayer? player = null;
        try
        {
            using var device = enumerator.GetDevice(endpoint.Id);
            var (left, right) = Delays(setup, farthest);
            var buffer = new SpeakerBuffer(source.Format.SampleRate, bufferMs, left, right);
            player = endpointMix ? new DeviceMixOutput(device, raw) : new WasapiOut(device, AudioClientShareMode.Shared, true, 25);
            player.Init(buffer);
            var output = new Output(endpoint, buffer, player);
            player.PlaybackStopped += (_, args) => OnOutputStopped(output, args.Exception);
            outputs.Add(output);
        }
        catch (Exception error)
        {
            player?.Dispose();
            Warnings.Add($"{endpoint.Label} · {error.Message}");
        }
    }

    private float FarthestSpeaker() => layout.Values.Max(setup => Math.Max(setup.Left.Length(), setup.Right.Length()));

    private (double Left, double Right) Delays(SpeakerSetup setup, float farthest)
    {
        if (mode == OutputMode.Direct) return (0, 0);
        float manual = (float)setup.Delay;
        if (endpointMix) return (manual, manual);
        return (manual + (farthest - setup.Left.Length()) * (1000 / 343f),
            manual + (farthest - setup.Right.Length()) * (1000 / 343f));
    }

    private void UpdateOutputs(Output[] remaining)
    {
        pipeline = remaining.Length == 0 ? null : new RenderPipeline(source, remaining, expand, mode,
            remaining.Select(output => layout[output.Device.Id]).ToArray(), position);
        active = remaining;
    }

    private void StartSource()
    {
        if (capture != null)
        {
            capture.DataAvailable += (_, args) =>
            {
                if (args.BytesRecorded == 0) return;
                lock (captureGate)
                {
                    var data = args.Buffer.AsSpan(0, args.BytesRecorded);
                    float gain = sourceGain;
                    if (gain > 0) liveInput!.Accept(data, Stopwatch.GetTimestamp(), pipeline == null);
                    pipeline?.Feed(data, gain);
                }
            };
            capture.RecordingStopped += (_, args) =>
            {
                if (!disposed)
                    StatusChanged?.Invoke(this, args.Exception?.Message ?? L.T("시스템 오디오 수신이 종료됐습니다.",
                        "System audio capture ended.", "システム音声の取り込みが終了しました。", "系统音频采集已结束。"), true);
            };
            capture.StartRecording();
        }
        else
        {
            reader = Task.Run(ReadFile);
        }
    }

    private void ReadFile()
    {
        try
        {
            var bytes = new byte[512 * source.Format.BlockAlign];
            while (!cancel.IsCancellationRequested)
            {
                var current = active;
                if (current.Length == 0) return;
                if (current.Any(output => output.Buffer.Pending > output.Buffer.InputLimit))
                {
                    cancel.Token.WaitHandle.WaitOne(4);
                    continue;
                }
                int count = file!.Read(bytes, 0, bytes.Length);
                if (count == 0)
                {
                    foreach (var output in current) output.Buffer.Complete();
                    return;
                }
                pipeline?.Feed(bytes.AsSpan(0, count));
            }
        }
        catch (Exception error)
        {
            context.Post(_ =>
            {
                if (!disposed) StatusChanged?.Invoke(this, error.Message, true);
            }, null);
        }
    }

    private void OnOutputStopped(Output output, Exception? error)
    {
        if (disposed || !outputs.Contains(output)) return;
        output.Buffer.Abandon();
        var remaining = active.Where(candidate => candidate != output).ToArray();
        UpdateOutputs(remaining);
        if (error != null || remaining.Length == 0)
        {
            var message = error == null ? L.PlaybackCompleted : $"{output.Device.Label} · {error.Message}";
            StatusChanged?.Invoke(this, message, remaining.Length == 0);
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        cancel.Cancel();
        capture?.Dispose();
        inputDevice?.Dispose();
        reader?.GetAwaiter().GetResult();
        CloseOutputs();
        (file as IDisposable)?.Dispose();
        cancel.Dispose();
    }

    private sealed class TestTone(PlaybackTest test) : IWaveProvider
    {
        private const int Rate = 48000, Slot = Rate * 3 / 5;
        private readonly int[][] order = test switch
        {
            PlaybackTest.Spatial => [[0], [2], [1], [7], [5], [4], [6]],
            PlaybackTest.Simultaneous => [[0, 1], [0, 1], [0, 1]],
            _ => [[0], [1]]
        };
        private int position;
        public WaveFormat WaveFormat { get; } = new(Rate, 16, test == PlaybackTest.Spatial ? 8 : 2);

        public int Read(byte[] buffer, int offset, int count)
        {
            int frames = Math.Min(count / WaveFormat.BlockAlign, order.Length * Slot - position);
            var samples = MemoryMarshal.Cast<byte, short>(buffer.AsSpan(offset, frames * WaveFormat.BlockAlign));
            samples.Clear();
            for (int frame = 0; frame < frames; frame++, position++)
            {
                int slot = position / Slot;
                int tick = position % Slot;
                double envelope = Math.Clamp(Math.Min(tick, Slot - 4800 - tick) / 960.0, 0, 1);
                short sample = (short)(4000 * envelope * Math.Sin(2 * Math.PI * (440 + 45 * slot) * tick / Rate));
                foreach (int channel in order[slot])
                    samples[frame * WaveFormat.Channels + channel] = sample;
            }
            return frames * WaveFormat.BlockAlign;
        }
    }
}
