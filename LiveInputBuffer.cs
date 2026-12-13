using System.Diagnostics;

namespace MonitorSurround;

// Accessed under the audio session's capture lock.
internal sealed class LiveInputBuffer(SourceFormat source, int idleMilliseconds = 750)
{
    private readonly int maximumBytes = source.Format.AverageBytesPerSecond / 2;
    private readonly Queue<byte[]> pending = new();
    private long? lastSignal;
    private long? lastPacket;

    public int BufferedBytes { get; private set; }

    public bool IsSignalRecent(long now) => lastSignal is long last
        && Stopwatch.GetElapsedTime(last, now).TotalMilliseconds < idleMilliseconds;

    public void Accept(ReadOnlySpan<byte> data, long now, bool bufferForStart)
    {
        if (data.IsEmpty) return;
        lastPacket = now;
        if (!IsSignalRecent(now)) Clear();
        if (source.HasSignal(data)) lastSignal = now;
        if (!bufferForStart || !IsSignalRecent(now)) return;

        if (data.Length > maximumBytes)
        {
            int frames = maximumBytes / source.Format.BlockAlign;
            data = data[^(frames * source.Format.BlockAlign)..];
        }
        var copy = data.ToArray();
        pending.Enqueue(copy);
        BufferedBytes += copy.Length;
        while (BufferedBytes > maximumBytes)
            BufferedBytes -= pending.Dequeue().Length;
    }

    public bool CapturePaused(long now)
    {
        if (!IsSignalRecent(now) || lastPacket is not long packet ||
            Stopwatch.GetElapsedTime(packet, now).TotalMilliseconds < 90)
            return false;

        lastPacket = null;
        return true;
    }

    public IReadOnlyList<byte[]> Drain()
    {
        var buffered = pending.ToArray();
        Clear();
        return buffered;
    }

    public void DiscardPending() => Clear();

    public void Reset()
    {
        lastSignal = null;
        lastPacket = null;
        Clear();
    }

    private void Clear()
    {
        pending.Clear();
        BufferedBytes = 0;
    }
}
