using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;

namespace MonitorSurround;

internal sealed class ProcessLoopbackCapture : IDisposable
{
    private const string VirtualAudioDeviceProcessLoopback = @"VAD\Process_Loopback";
    private const int ActivationTypeProcessLoopback = 1;
    private const int ProcessLoopbackIncludeTree = 0;
    private const ushort VtBlob = 65;

    public static bool IsSupported => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348);

    private readonly Action<ReadOnlySpan<float>> onSamples;
    private readonly Action<Exception?>? onStopped;
    private readonly ManualResetEvent stopEvent = new(false);
    private Thread? worker;
    private volatile bool disposed;

    public uint ProcessId { get; }
    public WaveFormat WaveFormat { get; }

    public ProcessLoopbackCapture(uint processId, int sampleRate, Action<ReadOnlySpan<float>> onSamples,
        Action<Exception?>? onStopped = null)
    {
        if (!IsSupported)
            throw new NotSupportedException(L.T(
                "앱별 오디오 분리는 Windows 10 빌드 20348 또는 Windows 11 이상이 필요합니다.",
                "Per-app audio separation requires Windows 10 build 20348 or Windows 11 or later.",
                "アプリ別の音声分離には Windows 10 ビルド 20348 または Windows 11 以降が必要です。",
                "按应用分离音频需要 Windows 10 版本 20348 或 Windows 11 及更高版本。"));

        ProcessId = processId;
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 2);
        this.onSamples = onSamples;
        this.onStopped = onStopped;
    }

    public void Start()
    {
        if (disposed || worker != null) return;
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() => Run(ready))
        {
            IsBackground = true,
            Name = $"ProcessLoopback:{ProcessId}"
        };
        thread.SetApartmentState(ApartmentState.MTA);
        worker = thread;
        thread.Start();
        if (!ready.Task.Wait(5000))
            throw new TimeoutException(L.T("앱 오디오 캡처 초기화 시간이 초과되었습니다.",
                "Timed out initializing per-app audio capture.",
                "アプリ音声キャプチャの初期化がタイムアウトしました。",
                "初始化应用音频采集超时。"));
        ready.Task.GetAwaiter().GetResult();
    }

    private void Run(TaskCompletionSource ready)
    {
        Exception? failure = null;
        AudioClient? client = null;
        AudioCaptureClient? captureClient = null;
        AutoResetEvent? packetReady = null;
        bool started = false;
        try
        {
            var nativeClient = ActivateProcessLoopback(ProcessId);
            client = new AudioClient(nativeClient);

            const AudioClientStreamFlags autoFlags = AudioClientStreamFlags.Loopback
                | AudioClientStreamFlags.EventCallback
                | AudioClientStreamFlags.AutoConvertPcm
                | AudioClientStreamFlags.SrcDefaultQuality;
            const AudioClientStreamFlags basicFlags = AudioClientStreamFlags.Loopback
                | AudioClientStreamFlags.EventCallback;

            try
            {
                client.Initialize(AudioClientShareMode.Shared, autoFlags, 200_000, 0, WaveFormat, Guid.Empty);
            }
            catch (Exception error) when (error is COMException or ArgumentException or NotSupportedException)
            {
                client.Initialize(AudioClientShareMode.Shared, basicFlags, 200_000, 0, WaveFormat, Guid.Empty);
            }

            packetReady = new AutoResetEvent(false);
            client.SetEventHandle(packetReady.SafeWaitHandle.DangerousGetHandle());
            captureClient = client.AudioCaptureClient;
            client.Start();
            started = true;
            ready.TrySetResult();

            WaitHandle[] signals = [stopEvent, packetReady];
            float[] scratch = [];
            while (!disposed)
            {
                int signaled = WaitHandle.WaitAny(signals, 40);
                if (disposed || signaled == 0) break;

                while (!disposed)
                {
                    int packetSize = captureClient.GetNextPacketSize();
                    if (packetSize <= 0) break;

                    IntPtr ptr = captureClient.GetBuffer(out int frames, out AudioClientBufferFlags flags);
                    try
                    {
                        if (frames <= 0) continue;
                        int samples = frames * 2;
                        if (scratch.Length < samples)
                            scratch = new float[samples];

                        if ((flags & AudioClientBufferFlags.Silent) != 0 || ptr == IntPtr.Zero)
                            scratch.AsSpan(0, samples).Clear();
                        else
                            Marshal.Copy(ptr, scratch, 0, samples);

                        onSamples(scratch.AsSpan(0, samples));
                    }
                    finally
                    {
                        captureClient.ReleaseBuffer(frames);
                    }
                }
            }
        }
        catch (Exception error)
        {
            failure = error;
            ready.TrySetException(error);
        }
        finally
        {
            if (started && client != null)
            {
                try { client.Stop(); }
                catch (COMException) { }
            }
            captureClient?.Dispose();
            packetReady?.Dispose();
            client?.Dispose();
            if (!disposed)
                onStopped?.Invoke(failure);
        }
    }

    private static IAudioClient ActivateProcessLoopback(uint processId)
    {
        var activation = new AudioClientActivationParams
        {
            ActivationType = ActivationTypeProcessLoopback,
            TargetProcessId = processId,
            ProcessLoopbackMode = ProcessLoopbackIncludeTree
        };

        int paramSize = Marshal.SizeOf<AudioClientActivationParams>();
        IntPtr pParams = Marshal.AllocHGlobal(paramSize);
        IntPtr pPropVar = Marshal.AllocHGlobal(Marshal.SizeOf<PropVariantBlob>());
        IActivateAudioInterfaceAsyncOperation? asyncOp = null;
        try
        {
            Marshal.WriteInt64(pPropVar, 0, 0);
            Marshal.WriteInt64(pPropVar, 8, 0);
            Marshal.WriteInt64(pPropVar, 16, 0);
            Marshal.StructureToPtr(activation, pParams, false);
            var blob = new PropVariantBlob
            {
                Vt = VtBlob,
                Size = (uint)paramSize,
                Data = pParams
            };
            Marshal.StructureToPtr(blob, pPropVar, false);

            var handler = new CompletionHandler();
            Guid iid = typeof(IAudioClient).GUID;
            int hr = ActivateAudioInterfaceAsync(VirtualAudioDeviceProcessLoopback, in iid, pPropVar, handler, out asyncOp);
            Marshal.ThrowExceptionForHR(hr);

            if (!handler.Task.Wait(4000))
                throw new TimeoutException(L.T("프로세스 오디오 인터페이스 활성화 시간이 초과되었습니다.",
                    "Timed out activating the process audio interface.",
                    "プロセス音声インターフェースの有効化がタイムアウトしました。",
                    "激活进程音频接口超时。"));

            var completedOp = handler.Task.GetAwaiter().GetResult() ?? asyncOp;
            completedOp.GetActivateResult(out int activateHr, out object? activated);
            Marshal.ThrowExceptionForHR(activateHr);
            if (activated is not IAudioClient audioClient)
                throw new InvalidCastException("ActivateAudioInterfaceAsync did not return IAudioClient.");
            return audioClient;
        }
        finally
        {
            if (asyncOp != null && Marshal.IsComObject(asyncOp))
                Marshal.FinalReleaseComObject(asyncOp);
            Marshal.FreeHGlobal(pPropVar);
            Marshal.FreeHGlobal(pParams);
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        try { stopEvent.Set(); }
        catch (ObjectDisposedException) { }
        worker?.Join(1500);
        stopEvent.Dispose();
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct AudioClientActivationParams
    {
        [FieldOffset(0)] public int ActivationType;
        [FieldOffset(4)] public uint TargetProcessId;
        [FieldOffset(8)] public int ProcessLoopbackMode;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariantBlob
    {
        [FieldOffset(0)] public ushort Vt;
        [FieldOffset(8)] public uint Size;
        [FieldOffset(16)] public IntPtr Data;
    }

    [ComImport, Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAgileObject
    {
    }

    [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IActivateAudioInterfaceCompletionHandler
    {
        [PreserveSig]
        int ActivateCompleted(IActivateAudioInterfaceAsyncOperation activateOperation);
    }

    [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IActivateAudioInterfaceAsyncOperation
    {
        void GetActivateResult(out int activateResult, [MarshalAs(UnmanagedType.IUnknown)] out object? activatedInterface);
    }

    [ComVisible(true)]
    private sealed class CompletionHandler : IActivateAudioInterfaceCompletionHandler, IAgileObject
    {
        private readonly TaskCompletionSource<IActivateAudioInterfaceAsyncOperation?> tcs =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<IActivateAudioInterfaceAsyncOperation?> Task => tcs.Task;

        public int ActivateCompleted(IActivateAudioInterfaceAsyncOperation activateOperation)
        {
            tcs.TrySetResult(activateOperation);
            return 0;
        }
    }

    [DllImport("mmdevapi.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int ActivateAudioInterfaceAsync(
        string deviceInterfacePath,
        in Guid riid,
        IntPtr activationParams,
        IActivateAudioInterfaceCompletionHandler completionHandler,
        out IActivateAudioInterfaceAsyncOperation activationOperation);
}
