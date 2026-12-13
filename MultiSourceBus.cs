using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using NAudio.Wave;

namespace MonitorSurround;

internal sealed class MultiSourceBus
{
    private sealed class Channel
    {
        private readonly object gate = new();
        private readonly Vector2[] ring;
        private readonly int primeFrames;
        private readonly int maxFrames;
        private int head;
        private int tail;
        private int count;
        private bool primed;
        private bool hadAudioLastBlock;
        private Vector2 lastSample;

        public string Id { get; }
        public SpatialMixer Mixer { get; set; }
        public SourcePlacement? Placement { get; set; }
        public float Peak { get; private set; }
        public long LastSignalTicks { get; private set; }

        public Channel(string id, int sampleRate, SpatialMixer mixer, SourcePlacement? placement)
        {
            Id = id;
            Mixer = mixer;
            Placement = placement;
            ring = new Vector2[Math.Max(1024, sampleRate / 5)]; // 200 ms capacity
            primeFrames = Math.Max(64, sampleRate * 15 / 1000);
            maxFrames = Math.Max(primeFrames * 2, sampleRate * 80 / 1000);
        }

        public void Push(ReadOnlySpan<float> interleavedStereo, long now)
        {
            int frames = interleavedStereo.Length / 2;
            if (frames <= 0) return;

            float blockPeak = 0;
            lock (gate)
            {
                if (frames >= maxFrames)
                {
                    int skip = (frames - maxFrames) * 2;
                    interleavedStereo = interleavedStereo[skip..];
                    frames = maxFrames;
                    head = tail = count = 0;
                }
                else
                {
                    int overflow = count + frames - maxFrames;
                    if (overflow > 0)
                    {
                        head = (head + overflow) % ring.Length;
                        count -= overflow;
                    }
                }

                for (int i = 0; i < frames; i++)
                {
                    float l = interleavedStereo[i * 2];
                    float r = interleavedStereo[i * 2 + 1];
                    if (!float.IsFinite(l)) l = 0;
                    if (!float.IsFinite(r)) r = 0;
                    blockPeak = Math.Max(blockPeak, Math.Max(MathF.Abs(l), MathF.Abs(r)));
                    ring[tail] = new Vector2(l, r);
                    tail = (tail + 1) % ring.Length;
                }
                count += frames;
                Peak = blockPeak;
                if (blockPeak >= 0.0001f) LastSignalTicks = now;
            }
        }

        public bool Pop(Span<float> destination, int frames)
        {
            var dest = MemoryMarshal.Cast<float, Vector2>(destination[..(frames * 2)]);
            lock (gate)
            {
                if (!primed)
                {
                    if (count < primeFrames)
                    {
                        if (!hadAudioLastBlock)
                        {
                            dest.Clear();
                            return false;
                        }
                        // Drain remaining frames cleanly when a stream stops before re-priming.
                    }
                    else
                    {
                        primed = true;
                    }
                }

                if (count == 0)
                {
                    primed = false;
                    Peak = 0;
                    if (hadAudioLastBlock && lastSample != Vector2.Zero)
                    {
                        int ramp = Math.Min(frames, 16);
                        for (int i = 0; i < ramp; i++)
                            dest[i] = lastSample * (1f - (float)(i + 1) / ramp);
                        dest[ramp..].Clear();
                        lastSample = Vector2.Zero;
                        hadAudioLastBlock = false;
                        return true;
                    }
                    dest.Clear();
                    hadAudioLastBlock = false;
                    return false;
                }

                int available = Math.Min(frames, count);
                for (int i = 0; i < available; i++)
                {
                    dest[i] = ring[head];
                    head = (head + 1) % ring.Length;
                }
                count -= available;
                lastSample = dest[available - 1];

                if (available < frames)
                {
                    primed = false;
                    int fade = Math.Min(frames - available, 16);
                    for (int i = 0; i < fade; i++)
                        dest[available + i] = lastSample * (1f - (float)(i + 1) / fade);
                    dest[(available + fade)..].Clear();
                    lastSample = Vector2.Zero;
                    hadAudioLastBlock = false;
                }
                else
                {
                    hadAudioLastBlock = true;
                }
                return true;
            }
        }

        public void Reset()
        {
            lock (gate)
            {
                head = tail = count = 0;
                primed = false;
                hadAudioLastBlock = false;
                lastSample = Vector2.Zero;
                Peak = 0;
                LastSignalTicks = 0;
            }
        }
    }

    private readonly object gate = new();
    private readonly int sampleRate;
    private readonly bool expandStereo;
    private readonly OutputMode mode;
    private readonly SourceFormat sourceFormat;
    private readonly Dictionary<string, Channel> channels = new(StringComparer.OrdinalIgnoreCase);
    private SpeakerSetup[] currentLayout;
    private int outputCount;
    private float[] scratchStereo = [];
    private float[][] scratchOutputs = [];
    private long lastBusSignalTicks;

    public WaveFormat Format => sourceFormat.Format;
    public int ActiveSourceCount { get { lock (gate) return channels.Count; } }

    public MultiSourceBus(int sampleRate, IReadOnlyList<SpeakerSetup> outputs, bool expandStereo, OutputMode mode)
    {
        this.sampleRate = sampleRate;
        this.expandStereo = expandStereo;
        this.mode = mode;
        sourceFormat = new SourceFormat(WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 2));
        currentLayout = outputs.ToArray();
        outputCount = currentLayout.Length;
    }

    public void UpsertSource(string id, SourcePlacement? placement)
    {
        lock (gate)
        {
            if (channels.TryGetValue(id, out var existing))
            {
                if (existing.Placement != placement)
                {
                    existing.Placement = placement;
                    existing.Mixer.UpdateLayout(currentLayout, placement);
                }
                return;
            }
            var mixer = new SpatialMixer(sourceFormat, currentLayout, expandStereo, mode, placement);
            channels[id] = new Channel(id, sampleRate, mixer, placement);
        }
    }

    public void RemoveSource(string id)
    {
        lock (gate)
        {
            channels.Remove(id);
        }
    }

    public void PushSamples(string id, ReadOnlySpan<float> interleavedStereo, long now)
    {
        Channel? channel;
        lock (gate)
        {
            channels.TryGetValue(id, out channel);
        }
        channel?.Push(interleavedStereo, now);
    }

    public void UpdateLayout(IReadOnlyList<SpeakerSetup> outputs, IReadOnlyDictionary<string, SourcePlacement?> placements, bool positionEffect)
    {
        lock (gate)
        {
            bool countChanged = outputs.Count != outputCount;
            currentLayout = outputs.ToArray();
            outputCount = currentLayout.Length;
            foreach (var channel in channels.Values)
            {
                var placement = positionEffect && placements.TryGetValue(channel.Id, out var p) ? p : null;
                channel.Placement = placement;
                if (countChanged)
                    channel.Mixer = new SpatialMixer(sourceFormat, currentLayout, expandStereo, mode, placement);
                else
                    channel.Mixer.UpdateLayout(currentLayout, placement);
            }
        }
    }

    public bool MixBlock(int frames, float[][] outputBuffers, long now)
    {
        if (frames <= 0) return false;
        int outputs = outputBuffers.Length;
        for (int o = 0; o < outputs; o++)
            outputBuffers[o].AsSpan(0, frames * 2).Clear();

        Channel[] snapshot;
        lock (gate)
        {
            if (channels.Count == 0 || outputs == 0) return false;
            snapshot = channels.Values.ToArray();
        }

        int stereoLen = frames * 2;
        if (scratchStereo.Length < stereoLen)
            scratchStereo = new float[stereoLen];
        if (scratchOutputs.Length != outputs || (outputs > 0 && scratchOutputs[0].Length < stereoLen))
        {
            scratchOutputs = new float[outputs][];
            for (int o = 0; o < outputs; o++)
                scratchOutputs[o] = new float[stereoLen];
        }

        bool anyAudio = false;
        foreach (var channel in snapshot)
        {
            var stereo = scratchStereo.AsSpan(0, stereoLen);
            if (!channel.Pop(stereo, frames)) continue;
            anyAudio = true;
            channel.Mixer.Mix(MemoryMarshal.AsBytes(stereo), scratchOutputs);
            for (int o = 0; o < outputs; o++)
            {
                var src = scratchOutputs[o];
                var dst = outputBuffers[o];
                for (int i = 0; i < stereoLen; i++)
                    dst[i] += src[i];
            }
        }

        if (!anyAudio) return false;

        bool audible = false;
        for (int o = 0; o < outputs; o++)
        {
            var dst = outputBuffers[o];
            for (int i = 0; i < stereoLen; i++)
            {
                float limited = SpatialMixer.SoftLimit(dst[i]);
                dst[i] = limited;
                if (MathF.Abs(limited) >= 0.0001f) audible = true;
            }
        }
        if (audible) Volatile.Write(ref lastBusSignalTicks, now);
        return true;
    }

    public bool HasRecentSignal(long now, int idleMilliseconds = 750)
    {
        long last = Volatile.Read(ref lastBusSignalTicks);
        if (last > 0 && Stopwatch.GetElapsedTime(last, now).TotalMilliseconds < idleMilliseconds)
            return true;

        Channel[] snapshot;
        lock (gate)
        {
            snapshot = channels.Values.ToArray();
        }
        foreach (var channel in snapshot)
        {
            long sig = channel.LastSignalTicks;
            if (sig > 0 && Stopwatch.GetElapsedTime(sig, now).TotalMilliseconds < idleMilliseconds)
                return true;
        }
        return false;
    }

    public float GetPeak(string id)
    {
        Channel? channel;
        lock (gate)
        {
            channels.TryGetValue(id, out channel);
        }
        return channel?.Peak ?? 0;
    }

    public void ResetSignal()
    {
        Volatile.Write(ref lastBusSignalTicks, 0);
        lock (gate)
        {
            foreach (var channel in channels.Values)
                channel.Reset();
        }
    }
}
