using System.Buffers.Binary;
using System.ComponentModel;
using System.Numerics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace MonitorSurround;

internal sealed class DeviceMixOutput(MMDevice device, bool raw) : IWavePlayer
{
    private readonly string deviceId = device.ID;
    private readonly SynchronizationContext? context = SynchronizationContext.Current;
    private readonly object gate = new();
    private readonly AutoResetEvent control = new(false);
    private Thread? worker;
    private volatile PlaybackState state;
    private volatile bool disposed;
    private bool stopRequested;
    private bool workerExited;
    private volatile float volume = 1;

    public bool RawActive { get; private set; }
    public WaveFormat OutputWaveFormat { get; private set; } = null!;
    public PlaybackState PlaybackState => state;
    public event EventHandler<StoppedEventArgs>? PlaybackStopped;

    public float Volume
    {
        get => volume;
        set
        {
            if (!float.IsFinite(value) || value is < 0 or > 1)
                throw new ArgumentOutOfRangeException(nameof(value));
            volume = value;
        }
    }

    public void Init(IWaveProvider waveProvider)
    {
        var format = waveProvider.WaveFormat;
        if (format.Encoding != WaveFormatEncoding.IeeeFloat || format.Channels != 2 || format.BitsPerSample != 32)
            throw new ArgumentException("The output source must provide 32-bit stereo float samples.", nameof(waveProvider));

        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (worker != null) throw new InvalidOperationException("Output is already initialized.");
            var thread = new Thread(() => Render(waveProvider, ready)) { IsBackground = true, Name = "Monitor Surround WASAPI" };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
            worker = thread;
        }
        ready.Task.GetAwaiter().GetResult();
    }

    public void Play()
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (worker == null || workerExited || OutputWaveFormat == null)
                throw new InvalidOperationException("Output is unavailable.");
            state = PlaybackState.Playing;
            control.Set();
        }
    }

    public void Pause()
    {
        lock (gate)
        {
            if (disposed || state != PlaybackState.Playing) return;
            state = PlaybackState.Paused;
            control.Set();
        }
    }

    public void Stop()
    {
        lock (gate)
        {
            if (disposed || state == PlaybackState.Stopped) return;
            state = PlaybackState.Stopped;
            stopRequested = true;
            control.Set();
        }
    }

    private void Render(IWaveProvider waveProvider, TaskCompletionSource ready)
    {
        Exception? error = null;
        try
        {
            using var samplesReady = new AutoResetEvent(false);
            using var client = OpenClient(samplesReady, out var format, out var writer);
            int capacity = client.BufferSize;
            var stereo = new float[checked(capacity * 2)];
            var data = new byte[checked(capacity * format.BlockAlign)];
            var source = waveProvider.ToSampleProvider();
            var renderClient = client.AudioRenderClient;
            OutputWaveFormat = format;
            ready.SetResult();

            WaitHandle[] signals = [control, samplesReady];
            var playback = source;
            bool running = false, endOfInput = false;
            try
            {
                while (!disposed)
                {
                    PlaybackState requested;
                    bool reset;
                    lock (gate)
                    {
                        requested = state;
                        reset = stopRequested;
                        stopRequested = false;
                    }

                    if (reset)
                    {
                        if (running) client.Stop();
                        running = false;
                        client.Reset();
                        endOfInput = false;
                        playback = source;
                        PostStopped(null);
                    }

                    if (requested != PlaybackState.Playing)
                    {
                        if (running) client.Stop();
                        running = false;
                        control.WaitOne();
                        continue;
                    }

                    if (ReferenceEquals(playback, source) && format.SampleRate != source.WaveFormat.SampleRate)
                        playback = new WdlResamplingSampleProvider(source, format.SampleRate);

                    int padding = client.CurrentPadding;
                    int available = capacity - padding;
                    if (available > 0 && !endOfInput)
                    {
                        int samples = playback.Read(stereo, 0, available * 2);
                        endOfInput = samples == 0;
                        if (samples != 0) Submit(renderClient, writer, stereo.AsSpan(0, samples), data, volume);
                    }

                    if (endOfInput && padding == 0)
                    {
                        if (running) client.Stop();
                        running = false;
                        client.Reset();
                        playback = source;
                        endOfInput = false;
                        bool notify;
                        lock (gate)
                        {
                            notify = !stopRequested;
                            if (notify) state = PlaybackState.Stopped;
                        }
                        if (notify) PostStopped(null);
                        continue;
                    }

                    if (!running)
                    {
                        client.Start();
                        running = true;
                    }

                    // Wake periodically so device invalidation surfaces even if its event stops firing.
                    WaitHandle.WaitAny(signals, 1000);
                }
            }
            finally
            {
                if (running) client.Stop();
            }
        }
        catch (Exception failure)
        {
            error = failure;
        }
        finally
        {
            lock (gate)
            {
                state = PlaybackState.Stopped;
                workerExited = true;
            }
            if (error != null && !ready.TrySetException(error)) PostStopped(error);
        }
    }

    private AudioClient OpenClient(EventWaitHandle samplesReady, out WaveFormat format, out MixFormatWriter writer)
    {
        if (raw)
        {
            try
            {
                var client = InitializeClient(deviceId, samplesReady, true, out format, out writer);
                RawActive = true;
                return client;
            }
            catch (Exception error) when (error is COMException or NotSupportedException or ArgumentException
                or InvalidCastException or NotImplementedException)
            {
                RawActive = false;
            }
        }
        return InitializeClient(deviceId, samplesReady, false, out format, out writer);
    }

    private static AudioClient InitializeClient(string id, EventWaitHandle samplesReady, bool useRaw,
        out WaveFormat format, out MixFormatWriter writer)
    {
        var classId = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        Guid interfaceId = typeof(INativeDeviceEnumerator).GUID;
        const uint inProcessServer = 0x1; // CLSCTX_INPROC_SERVER
        Marshal.ThrowExceptionForHR(CoCreateInstance(in classId, IntPtr.Zero, inProcessServer,
            in interfaceId, out var enumerator));
        try
        {
            enumerator.GetDevice(id, out var device);
            try
            {
                Guid iid = typeof(IAudioClient).GUID;
                const uint allServerContexts = 0x17; // CLSCTX_ALL
                device.Activate(ref iid, allServerContexts, IntPtr.Zero, out var instance);
                var client = new AudioClient(instance);
                try
                {
                    if (useRaw) SetRaw(instance);
                    format = client.MixFormat;
                    writer = new MixFormatWriter(format);
                    client.Initialize(AudioClientShareMode.Shared,
                        AudioClientStreamFlags.EventCallback | AudioClientStreamFlags.NoPersist,
                        0, 0, format, Guid.Empty);
                    client.SetEventHandle(samplesReady.SafeWaitHandle.DangerousGetHandle());
                    return client;
                }
                catch
                {
                    client.Dispose();
                    throw;
                }
            }
            finally
            {
                Marshal.ReleaseComObject(device);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(enumerator);
        }
    }

    private static void SetRaw(IAudioClient instance)
    {
        var unknown = Marshal.GetIUnknownForObject(instance);
        try
        {
            Guid iid = typeof(IAudioClient2).GUID;
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unknown, in iid, out var client2));
            try
            {
                // audioclient.h puts SetClientProperties after IUnknown, IAudioClient and IsOffloadCapable.
                const int setClientPropertiesSlot = 3 + 12 + 1;
                var vtable = Marshal.ReadIntPtr(client2);
                var method = Marshal.ReadIntPtr(vtable, setClientPropertiesSlot * IntPtr.Size);
                var setProperties = Marshal.GetDelegateForFunctionPointer<SetClientProperties>(method);
                var properties = new AudioClientProperties
                {
                    cbSize = (uint)Marshal.SizeOf<AudioClientProperties>(),
                    eCategory = AudioStreamCategory.Media,
                    Options = AudioClientStreamOptions.Raw
                };
                Marshal.ThrowExceptionForHR(setProperties(client2, ref properties));
            }
            finally
            {
                Marshal.Release(client2);
            }
        }
        finally
        {
            Marshal.Release(unknown);
        }
    }

    private static void Submit(AudioRenderClient client, MixFormatWriter writer, ReadOnlySpan<float> stereo,
        byte[] data, float gain)
    {
        int frames = stereo.Length / 2;
        int bytes = frames * writer.BlockAlign;
        bool audible = writer.Write(stereo, data.AsSpan(0, bytes), gain);
        var target = client.GetBuffer(frames);
        var flags = AudioClientBufferFlags.Silent;
        try
        {
            if (audible)
            {
                Marshal.Copy(data, 0, target, bytes);
                flags = AudioClientBufferFlags.None;
            }
        }
        finally
        {
            client.ReleaseBuffer(frames, flags);
        }
    }

    private void PostStopped(Exception? error)
    {
        if (disposed) return;
        void Notify(object? _)
        {
            if (!disposed) PlaybackStopped?.Invoke(this, new StoppedEventArgs(error));
        }
        try
        {
            if (context != null) context.Post(Notify, null);
            else ThreadPool.QueueUserWorkItem(Notify);
        }
        catch (Exception failure) when (disposed && failure is InvalidOperationException or InvalidAsynchronousStateException)
        {
            // The UI context can close while a device stops.
        }
    }

    public void Dispose()
    {
        Thread? thread;
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            state = PlaybackState.Stopped;
            thread = worker;
            control.Set();
        }
        thread?.Join();
        control.Dispose();
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int SetClientProperties(IntPtr client, ref AudioClientProperties properties);

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoCreateInstance(in Guid classId, IntPtr outer, uint flags, in Guid interfaceId,
        [MarshalAs(UnmanagedType.Interface)] out INativeDeviceEnumerator enumerator);

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface INativeDeviceEnumerator
    {
        void EnumAudioEndpoints(DataFlow dataFlow, DeviceState state, out IntPtr devices);
        void GetDefaultAudioEndpoint(DataFlow dataFlow, Role role, out INativeDevice device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out INativeDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface INativeDevice
    {
        void Activate(ref Guid iid, uint flags, IntPtr parameters,
            [MarshalAs(UnmanagedType.Interface)] out IAudioClient client);
    }

    internal sealed class MixFormatWriter
    {
        private static readonly Guid Pcm = new("00000001-0000-0010-8000-00AA00389B71");
        private static readonly Guid Float = new("00000003-0000-0010-8000-00AA00389B71");
        private readonly bool floatingPoint;
        private readonly bool mono;
        private readonly int sampleBytes;
        private readonly int pcmShift;
        private readonly long pcmScale;
        private readonly byte silence;

        public int BlockAlign { get; }

        public MixFormatWriter(WaveFormat format)
        {
            bool pcm = format.Encoding == WaveFormatEncoding.Pcm;
            floatingPoint = format.Encoding == WaveFormatEncoding.IeeeFloat;
            int validBits = format.BitsPerSample;
            uint mask = 0;
            if (format.Encoding == WaveFormatEncoding.Extensible && format.ExtraSize >= 22)
            {
                // Serialize includes a 4-byte payload length before WAVEFORMATEXTENSIBLE.
                using var bytes = new MemoryStream();
                using var binary = new BinaryWriter(bytes);
                format.Serialize(binary);
                var payload = bytes.GetBuffer().AsSpan(0, (int)bytes.Length);
                if (payload.Length < 44) throw new NotSupportedException("Incomplete endpoint mix format.");
                validBits = BinaryPrimitives.ReadUInt16LittleEndian(payload[22..]);
                if (validBits == 0) validBits = format.BitsPerSample;
                mask = BinaryPrimitives.ReadUInt32LittleEndian(payload[24..]);
                var subFormat = new Guid(payload.Slice(28, 16));
                pcm = subFormat == Pcm;
                floatingPoint = subFormat == Float;
            }

            BlockAlign = format.BlockAlign;
            sampleBytes = format.BitsPerSample / 8;
            if ((!pcm && !floatingPoint) || (floatingPoint && format.BitsPerSample is not (32 or 64)) ||
                (pcm && format.BitsPerSample is not (8 or 16 or 24 or 32)) || validBits <= 0 ||
                validBits > format.BitsPerSample || format.Channels < 1 || BlockAlign != format.Channels * sampleBytes)
                throw new NotSupportedException($"Unsupported endpoint mix format ({format}).");

            mono = format.Channels == 1;
            const uint frontStereo = 0b11;
            if (!mono && (mask == 0 ? format.Channels != 2 : (mask & frontStereo) != frontStereo ||
                BitOperations.PopCount(mask) != format.Channels))
                throw new NotSupportedException("The endpoint mix format needs front left and front right channels.");

            pcmShift = format.BitsPerSample - validBits;
            pcmScale = pcm ? 1L << (validBits - 1) : 0;
            silence = pcm && sampleBytes == 1 ? (byte)128 : (byte)0;
        }

        public bool Write(ReadOnlySpan<float> stereo, Span<byte> data, float gain)
        {
            data.Fill(silence);
            bool audible = false;
            for (int frame = 0; frame < stereo.Length / 2; frame++)
            {
                var output = data.Slice(frame * BlockAlign, BlockAlign);
                float left = Normalize(stereo[frame * 2]);
                float right = Normalize(stereo[frame * 2 + 1]);
                if (mono)
                    audible |= WriteSample(output, (left + right) * 0.5f * gain);
                else
                {
                    // Front left and front right are the first two speaker bits in WAVEFORMATEXTENSIBLE.
                    audible |= WriteSample(output, left * gain);
                    audible |= WriteSample(output[sampleBytes..], right * gain);
                }
            }
            return audible;
        }

        private static float Normalize(float value) => float.IsFinite(value) ? Math.Clamp(value, -1, 1) : 0;

        private bool WriteSample(Span<byte> output, float value)
        {
            if (floatingPoint)
            {
                if (sampleBytes == 4) BinaryPrimitives.WriteSingleLittleEndian(output, value);
                else BinaryPrimitives.WriteDoubleLittleEndian(output, value);
                return value != 0;
            }

            int sample = (int)(Math.Clamp((long)Math.Round(value * (double)pcmScale), -pcmScale, pcmScale - 1) << pcmShift);
            if (sampleBytes == 1) output[0] = (byte)(sample + 128);
            else
                for (int index = 0; index < sampleBytes; index++)
                    output[index] = (byte)(sample >> (index * 8));
            return sample != 0;
        }
    }
}
