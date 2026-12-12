using System.Numerics;
using System.Runtime.InteropServices;
using NAudio.Wave;

namespace MonitorSurround;

internal sealed class SpeakerBuffer : IWaveProvider
{
    private sealed record DelayTaps(int Left, int Right)
    {
        public int Longest => Math.Max(Left, Right);
    }

    // 200 ms of manual delay plus the largest propagation difference in the layout editor.
    private const int MaxDelayMs = 320;
    private readonly object gate = new();
    private readonly Vector2[] samples;
    private readonly int target, queueLimit, fadeFrames;
    private readonly Vector2[] speakerDelay;
    private volatile DelayTaps requestedDelay;
    private DelayTaps currentDelay, nextDelay;
    private int fadeRemaining;
    private int delayPosition, tail, head, available;
    private bool primed, completed, abandoned;
    private double fraction, smoothedError;
    private float peak;

    public WaveFormat WaveFormat { get; }
    public int InputLimit { get; }
    public float Peak => Volatile.Read(ref peak);

    public SpeakerBuffer(int rate, int bufferMs, double leftMs, double rightMs)
    {
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(rate, 2);
        target = rate * bufferMs / 1000;
        InputLimit = target + rate * 45 / 1000;
        fadeFrames = rate * 30 / 1000;
        requestedDelay = currentDelay = nextDelay = new DelayTaps(DelayFrames(leftMs), DelayFrames(rightMs));
        speakerDelay = new Vector2[DelayFrames(MaxDelayMs) + 1];
        queueLimit = rate / 2;
        samples = new Vector2[queueLimit + speakerDelay.Length];
    }

    public int Pending
    {
        get { lock (gate) return available; }
    }

    public void UpdateDelay(double leftMs, double rightMs) =>
        requestedDelay = new DelayTaps(DelayFrames(leftMs), DelayFrames(rightMs));

    private int DelayFrames(double milliseconds) => double.IsNaN(milliseconds) ? 0
        : (int)Math.Round(WaveFormat.SampleRate * Math.Clamp(milliseconds, 0, MaxDelayMs) / 1000);

    public void Add(ReadOnlySpan<float> input)
    {
        lock (gate)
        {
            if (abandoned || completed) return;
            var requested = requestedDelay;
            BeginDelayChange(requested);
            for (int index = 0; index < input.Length; index += 2)
                AddFrame(new Vector2(input[index], input[index + 1]), requested);
            if (available >= queueLimit)
            {
                // Discard stale audio after a stalled device rather than building up latency.
                head = (tail + samples.Length - InputLimit) % samples.Length;
                available = InputLimit;
                fraction = 0;
            }
        }
    }

    public void Complete()
    {
        lock (gate)
        {
            if (abandoned || completed) return;
            AppendDelayTail(0);
            completed = true;
        }
    }

    public void FlushLiveTail()
    {
        lock (gate)
        {
            if (abandoned || completed) return;
            // Drain delay lines and permit a brief sound shorter than the startup buffer.
            AppendDelayTail(1);
            Array.Clear(speakerDelay);
            primed = true;
        }
    }

    private void AppendDelayTail(int extraFrames)
    {
        var requested = requestedDelay;
        BeginDelayChange(requested);
        int tailFrames = Math.Max(requested.Longest, Math.Max(currentDelay.Longest, nextDelay.Longest));
        for (int frame = 0; frame < tailFrames + extraFrames; frame++)
            AddFrame(Vector2.Zero, requested);
    }

    public void Abandon()
    {
        lock (gate)
        {
            abandoned = true;
            available = 0;
        }
    }

    private void BeginDelayChange(DelayTaps requested)
    {
        // Finish the running tap crossfade before picking up the latest edit.
        if (fadeRemaining > 0 || requested == currentDelay) return;
        nextDelay = requested;
        fadeRemaining = fadeFrames;
    }

    private Vector2 ReadTaps(DelayTaps taps) => new(
        speakerDelay[(delayPosition + speakerDelay.Length - taps.Left) % speakerDelay.Length].X,
        speakerDelay[(delayPosition + speakerDelay.Length - taps.Right) % speakerDelay.Length].Y);

    private void AddFrame(Vector2 sample, DelayTaps requested)
    {
        speakerDelay[delayPosition] = sample;
        Vector2 delayed = ReadTaps(currentDelay);
        if (fadeRemaining > 0)
        {
            fadeRemaining--;
            float blend = 1 - (float)fadeRemaining / fadeFrames;
            delayed = Vector2.Lerp(delayed, ReadTaps(nextDelay), blend);
            if (fadeRemaining == 0)
            {
                currentDelay = nextDelay;
                BeginDelayChange(requested);
            }
        }
        delayPosition = (delayPosition + 1) % speakerDelay.Length;
        samples[tail] = delayed;
        tail = (tail + 1) % samples.Length;
        if (available == samples.Length) head = tail;
        else available++;
    }

    public int Read(byte[] buffer, int offset, int count)
    {
        var output = MemoryMarshal.Cast<byte, Vector2>(buffer.AsSpan(offset, count));
        lock (gate)
        {
            if (abandoned || (completed && available == 0)) return 0;
            if (!primed)
            {
                output.Clear();
                if (available < target + output.Length && !completed)
                {
                    Volatile.Write(ref peak, 0);
                    return count;
                }
                primed = true;
            }

            // Endpoint clocks are independent. Slowly steer each read cursor by its queue depth.
            smoothedError += (available - output.Length - target - smoothedError) * 0.02;
            double step = completed ? 1 : 1 + Math.Clamp(smoothedError / (WaveFormat.SampleRate * 2), -0.003, 0.003);
            float blockPeak = 0;
            int frame;
            for (frame = 0; frame < output.Length && available > (completed ? 0 : 1); frame++)
            {
                Vector2 first = samples[head];
                output[frame] = available > 1
                    ? Vector2.Lerp(first, samples[(head + 1) % samples.Length], (float)fraction) : first;
                blockPeak = Math.Max(blockPeak, Math.Max(Math.Abs(output[frame].X), Math.Abs(output[frame].Y)));
                fraction += step;
                int consumed = Math.Min((int)fraction, available);
                head = (head + consumed) % samples.Length;
                available -= consumed;
                fraction -= consumed;
            }
            Volatile.Write(ref peak, blockPeak);
            if (completed) return frame * WaveFormat.BlockAlign;
            if (frame < output.Length)
            {
                output[frame..].Clear();
                primed = false;
                smoothedError = fraction = 0;
            }
            return count;
        }
    }
}
