using System.Buffers.Binary;
using System.Numerics;
using NAudio.Wave;

namespace MonitorSurround;

// Dimensions and mounting fractions refer to the unrotated display, in metres.
internal sealed record DisplayPanel(decimal Width, decimal Height, int Rotation,
    bool AutoSize = true, bool AutoRotation = true, decimal Yaw = 0,
    decimal Spread = 0.8m, decimal Bottom = 0.08m)
{
    public decimal Spacing => Math.Round(Width * Spread, 4);
    public decimal Inches => (decimal)Math.Sqrt((double)(Width * Width + Height * Height)) / 0.0254m;

    public Vector3 DriverOffset(int side)
    {
        decimal x = side * Spacing / 2;
        decimal z = (Bottom - 0.5m) * Height;
        (x, z) = Rotation switch
        {
            90 => (z, -x),
            180 => (-x, -z),
            270 => (-z, x),
            _ => (x, z)
        };
        float angle = (float)Yaw * MathF.PI / 180;
        return new((float)x * MathF.Cos(angle), (float)x * MathF.Sin(angle), (float)z);
    }
}

internal sealed record SpeakerSetup(
    string Id, bool Enabled, decimal X, decimal Y, decimal Z,
    decimal Width, decimal Gain, decimal Delay, DisplayPanel? Panel = null)
{
    public Vector3 Center => new((float)X, (float)Y, (float)Z);
    public Vector3 Left => Center + (Panel?.DriverOffset(-1) ?? new Vector3(-(float)Width / 2, 0, 0));
    public Vector3 Right => Center + (Panel?.DriverOffset(1) ?? new Vector3((float)Width / 2, 0, 0));
    // Zero yaw points from the screen toward -Y. A positive yaw turns its face toward +X.
    public decimal FacingYaw => X == 0 && Y == 0
        ? Panel?.Yaw ?? 0
        : Math.Round((decimal)(Math.Atan2(-(double)X, (double)Y) * 180 / Math.PI), 1);
}

internal sealed record SoundPosition(decimal X, decimal Y, decimal Z)
{
    public Vector3 Center => new((float)X, (float)Y, (float)Z);
    public static SoundPosition Default { get; } = new(0, 0.50m, 0);
}

internal sealed record SourcePlacement(
    SoundPosition Position,
    bool OrientToPosition = false,
    SpeakerSetup? AnchorDisplay = null);

internal sealed class SourceFormat
{
    private static readonly Guid Pcm = new("00000001-0000-0010-8000-00aa00389b71");
    private static readonly Guid Float = new("00000003-0000-0010-8000-00aa00389b71");
    private static readonly Vector3[] Directions =
    [
        At(-30), At(30), At(0), Vector3.Zero, At(-150), At(150),
        At(-15), At(15), At(180), At(-100), At(100), Vector3.UnitZ,
        At(-30, 45), At(0, 45), At(30, 45), At(-150, 45), At(180, 45), At(150, 45)
    ];

    private readonly bool floatingPoint;
    private readonly int sampleBytes;
    public WaveFormat Format { get; }
    public Vector3[] Channels { get; }

    public SourceFormat(WaveFormat format)
    {
        Format = format;
        uint mask = 0;
        bool pcm = format.Encoding == WaveFormatEncoding.Pcm;
        floatingPoint = format.Encoding == WaveFormatEncoding.IeeeFloat;
        if (format.Encoding == WaveFormatEncoding.Extensible && format.ExtraSize >= 22)
        {
            // NAudio exposes native mix formats and WAV fmt chunks as different types.
            // Both serialize the length-prefixed WAVEFORMATEXTENSIBLE payload.
            using var bytes = new MemoryStream();
            using var writer = new BinaryWriter(bytes);
            format.Serialize(writer);
            if (bytes.Length >= 44)
            {
                var payload = bytes.GetBuffer().AsSpan();
                mask = BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(24, 4));
                var subFormat = new Guid(payload.Slice(28, 16));
                pcm = subFormat == Pcm;
                floatingPoint = subFormat == Float;
            }
        }

        if ((!pcm && !floatingPoint) || (floatingPoint && format.BitsPerSample != 32) ||
            (pcm && format.BitsPerSample is not (8 or 16 or 24 or 32)) ||
            format.SampleRate is < 8000 or > 192000 || format.Channels is < 1 or > 18 ||
            format.BlockAlign != format.Channels * (format.BitsPerSample / 8))
        {
            throw new NotSupportedException(L.T("PCM 8·16·24·32비트 또는 32비트 float 입력이 필요합니다.",
                "Input must be 8-, 16-, 24-, or 32-bit PCM or 32-bit float.",
                "入力には8・16・24・32ビットPCMまたは32ビット浮動小数点形式が必要です。",
                "输入必须为 8、16、24 或 32 位 PCM，或 32 位浮点格式。"));
        }

        sampleBytes = format.BitsPerSample / 8;
        Channels = mask == 0 ? format.Channels switch
        {
            1 => [Directions[2]],
            2 => [Directions[0], Directions[1]],
            4 => [Directions[0], Directions[1], Directions[4], Directions[5]],
            6 => [Directions[0], Directions[1], Directions[2], Directions[3], Directions[9], Directions[10]],
            8 => [Directions[0], Directions[1], Directions[2], Directions[3], Directions[4], Directions[5], Directions[9], Directions[10]],
            _ => throw new NotSupportedException(L.T("입력 채널에 스피커 위치 정보가 없습니다.",
                "The input channels have no speaker position information.",
                "入力チャンネルにスピーカーの位置情報がありません。", "输入声道缺少扬声器位置信息。"))
        } : FromMask(mask, format.Channels);
    }

    public float ReadSample(ReadOnlySpan<byte> frame, int channel)
    {
        var sample = frame.Slice(channel * sampleBytes, sampleBytes);
        if (floatingPoint)
        {
            var value = BinaryPrimitives.ReadSingleLittleEndian(sample);
            return float.IsFinite(value) ? Math.Clamp(value, -1, 1) : 0;
        }

        return sampleBytes switch
        {
            1 => (sample[0] - 128) / 128f,
            2 => BinaryPrimitives.ReadInt16LittleEndian(sample) / 32768f,
            3 => (sample[0] | (sample[1] << 8) | ((sbyte)sample[2] << 16)) / 8388608f,
            _ => BinaryPrimitives.ReadInt32LittleEndian(sample) / 2147483648f
        };
    }

    public bool HasSignal(ReadOnlySpan<byte> samples)
    {
        const float threshold = 0.0001f;
        while (samples.Length >= Format.BlockAlign)
        {
            for (int channel = 0; channel < Channels.Length; channel++)
            {
                if (MathF.Abs(ReadSample(samples, channel)) >= threshold) return true;
            }
            samples = samples[Format.BlockAlign..];
        }
        return false;
    }

    public static Vector3 At(float azimuth, float elevation = 0)
    {
        var horizontal = azimuth * MathF.PI / 180;
        var vertical = elevation * MathF.PI / 180;
        return new(MathF.Sin(horizontal) * MathF.Cos(vertical),
            MathF.Cos(horizontal) * MathF.Cos(vertical), MathF.Sin(vertical));
    }

    private static Vector3[] FromMask(uint mask, int count)
    {
        if (mask >> Directions.Length != 0 || BitOperations.PopCount(mask) != count)
            throw new NotSupportedException(L.T("지원하지 않는 WAV 스피커 채널 배치입니다.",
                "The WAV speaker channel layout is unsupported.", "このWAVのスピーカーチャンネル配置には対応していません。",
                "不支持此 WAV 扬声器声道布局。"));

        return Directions.Where((_, index) => (mask & (1u << index)) != 0).ToArray();
    }
}

internal enum OutputMode
{
    Spatial,
    Simultaneous,
    Direct
}

internal sealed class SpatialMixer
{
    private readonly float[][] startMatrix;
    private float[][] targetMatrix;
    private volatile float[][] requestedMatrix;
    private readonly SourceFormat source;
    private readonly int blockAlign, outputCount, rampFrames;
    private readonly bool expandStereo;
    private readonly OutputMode mode;
    private int remainingFrames;

    public SpatialMixer(SourceFormat source, IReadOnlyList<SpeakerSetup> outputs,
        bool expandStereo, OutputMode mode = OutputMode.Spatial, SoundPosition? position = null)
        : this(source, outputs, expandStereo, mode, position == null ? null : new SourcePlacement(position))
    {
    }

    public SpatialMixer(SourceFormat source, IReadOnlyList<SpeakerSetup> outputs,
        bool expandStereo, OutputMode mode, SourcePlacement? placement)
    {
        this.source = source;
        this.mode = mode;
        blockAlign = source.Format.BlockAlign;
        outputCount = outputs.Count;
        rampFrames = source.Format.SampleRate * 30 / 1000;
        this.expandStereo = expandStereo && mode == OutputMode.Spatial && source.Channels.Length == 2;
        requestedMatrix = targetMatrix = BuildMatrix(outputs, placement);
        startMatrix = targetMatrix.Select(channel => new float[channel.Length]).ToArray();
    }

    public void UpdateLayout(IReadOnlyList<SpeakerSetup> outputs, SoundPosition? position) =>
        UpdateLayout(outputs, position == null ? null : new SourcePlacement(position));

    public void UpdateLayout(IReadOnlyList<SpeakerSetup> outputs, SourcePlacement? placement)
    {
        if (outputs.Count != outputCount)
            throw new ArgumentException(L.T("재생 출력 수를 변경할 수 없습니다.", "The number of playback outputs cannot change.",
                "再生出力の数は変更できません。", "无法更改播放输出的数量。"), nameof(outputs));
        if (mode != OutputMode.Direct)
            requestedMatrix = BuildMatrix(outputs, placement);
    }

    private float[][] BuildMatrix(IReadOnlyList<SpeakerSetup> outputs, SourcePlacement? placement)
    {
        Vector3[] baseChannels = expandStereo
            ? [.. source.Channels, SourceFormat.At(-120), SourceFormat.At(120)]
            : source.Channels;
        bool orient = placement is { OrientToPosition: true } && mode != OutputMode.Direct;
        Vector3[] channels = orient
            ? OrientChannels(baseChannels, placement!.Position.Center, placement.AnchorDisplay)
            : baseChannels;

        var matrix = mode switch
        {
            OutputMode.Direct => [[0.75f, 0], [0, 0.75f]],
            OutputMode.Simultaneous => CreateSimultaneousMatrix(source.Channels, outputs),
            _ => CreateMatrix(channels, outputs)
        };
        if (placement != null && mode != OutputMode.Direct)
        {
            Vector3 music = placement.Position.Center;
            float distance = music.Length();
            // Fade directional influence near the listener, where the heading is ambiguous.
            // At the listener all directions coincide. Introduce panning over the first half metre.
            Vector3 musicDirection = music / Math.Max(distance, 0.5f);
            float spread = Math.Min(1, distance / 0.5f);
            float sourceLevel = 0.25f + 0.75f / (1 + 0.4f * distance);
            if (orient)
            {
                float bestAlignment = 0f;
                for (int output = 0; output < outputs.Count; output++)
                {
                    bestAlignment = Math.Max(bestAlignment, Alignment(outputs[output].Left, musicDirection));
                    bestAlignment = Math.Max(bestAlignment, Alignment(outputs[output].Right, musicDirection));
                }
                for (int output = 0; output < outputs.Count; output++)
                {
                    float left = FocusLevel(outputs[output].Left, musicDirection, spread, bestAlignment) * sourceLevel;
                    float right = FocusLevel(outputs[output].Right, musicDirection, spread, bestAlignment) * sourceLevel;
                    foreach (var channel in matrix)
                    {
                        channel[output * 2] *= left;
                        channel[output * 2 + 1] *= right;
                    }
                }
            }
            else
            {
                for (int output = 0; output < outputs.Count; output++)
                {
                    float left = PositionLevel(outputs[output].Left, musicDirection, spread) * sourceLevel;
                    float right = PositionLevel(outputs[output].Right, musicDirection, spread) * sourceLevel;
                    foreach (var channel in matrix)
                    {
                        channel[output * 2] *= left;
                        channel[output * 2 + 1] *= right;
                    }
                }
            }
        }
        return matrix;
    }

    private static Vector3[] OrientChannels(Vector3[] channels, Vector3 target, SpeakerSetup? anchor)
    {
        float dist = target.Length();
        if (dist < 0.05f) return channels;

        float spread = Math.Min(1f, dist / 0.5f);
        float horiz = MathF.Sqrt(target.X * target.X + target.Y * target.Y);
        float yaw = MathF.Atan2(target.X, target.Y) * spread;
        float pitch = Math.Clamp(MathF.Atan2(target.Z, horiz), -MathF.PI / 3f, MathF.PI / 3f) * spread;

        float? screenSpan = null;
        if (anchor != null)
        {
            Vector3 left = anchor.Left.LengthSquared() < 0.0025f ? Vector3.UnitY : Vector3.Normalize(anchor.Left);
            Vector3 right = anchor.Right.LengthSquared() < 0.0025f ? Vector3.UnitY : Vector3.Normalize(anchor.Right);
            float halfAngle = MathF.Acos(Math.Clamp(Vector3.Dot(left, right), -1f, 1f)) * 0.5f;
            screenSpan = Math.Clamp(halfAngle, 8f * MathF.PI / 180f, 30f * MathF.PI / 180f);
        }

        float cosP = MathF.Cos(pitch), sinP = MathF.Sin(pitch);
        float cosY = MathF.Cos(yaw), sinY = MathF.Sin(yaw);
        var result = new Vector3[channels.Length];
        for (int i = 0; i < channels.Length; i++)
        {
            Vector3 d = channels[i];
            if (d == Vector3.Zero)
            {
                result[i] = Vector3.Zero;
                continue;
            }

            if (screenSpan is float span)
            {
                float elev = MathF.Asin(Math.Clamp(d.Z, -1f, 1f));
                float azim = MathF.Atan2(d.X, d.Y);
                if (MathF.Abs(elev) < 1f * MathF.PI / 180f && MathF.Abs(azim) <= 35f * MathF.PI / 180f)
                {
                    float scaled = azim / (30f * MathF.PI / 180f) * span;
                    d = new Vector3(MathF.Sin(scaled) * MathF.Cos(elev),
                        MathF.Cos(scaled) * MathF.Cos(elev), MathF.Sin(elev));
                }
            }

            // Pitch around +X (tilts +Y toward +Z), then yaw around -Z (turns +Y toward +X).
            float dx1 = d.X;
            float dy1 = d.Y * cosP - d.Z * sinP;
            float dz1 = d.Y * sinP + d.Z * cosP;
            Vector3 rotated = new(dx1 * cosY + dy1 * sinY, -dx1 * sinY + dy1 * cosY, dz1);
            result[i] = rotated.LengthSquared() > 1e-8f ? Vector3.Normalize(rotated) : Vector3.UnitY;
        }
        return result;
    }

    private static float Alignment(Vector3 speaker, Vector3 targetDirection)
    {
        float distance = speaker.Length();
        Vector3 direction = speaker / Math.Max(distance, 0.05f);
        return Math.Max(0f, Vector3.Dot(targetDirection, direction));
    }

    private static float FocusLevel(Vector3 speaker, Vector3 targetDirection, float spread, float bestAlignment)
    {
        float distance = speaker.Length();
        Vector3 direction = speaker / Math.Max(distance, 0.05f);
        float rawAlign = Math.Max(0f, Vector3.Dot(targetDirection, direction));
        float rel = bestAlignment > 0.1f ? Math.Clamp(rawAlign / bestAlignment, 0f, 1f) : 0f;
        float focused = 0.10f + 0.90f * MathF.Pow(rel, 8f);
        float directionLevel = float.Lerp(1f, focused, spread);
        float speakerLevel = 0.35f + 0.65f / (1 + 0.25f * distance);
        return directionLevel * speakerLevel;
    }

    internal static float SoftLimit(float sample)
    {
        if (!float.IsFinite(sample)) return 0;
        float magnitude = MathF.Abs(sample);
        if (magnitude <= 0.85f) return sample;
        return Math.Clamp(MathF.CopySign(0.85f + 0.10f * MathF.Tanh((magnitude - 0.85f) / 0.10f), sample), -0.95f, 0.95f);
    }

    private static float PositionLevel(Vector3 speaker, Vector3 musicDirection, float spread)
    {
        float distance = speaker.Length();
        Vector3 direction = speaker / Math.Max(distance, 0.05f);
        float alignment = Math.Clamp(Vector3.Dot(musicDirection, direction), -spread, spread);
        float directionLevel = 1 - 0.38f * (spread - alignment);
        float speakerLevel = 0.35f + 0.65f / (1 + 0.25f * distance);
        return directionLevel * speakerLevel;
    }

    internal static float SourceVolumeGain(float endpointDecibels, bool hardwareVolume, bool muted)
    {
        if (muted) return 0;
        if (hardwareVolume || !float.IsFinite(endpointDecibels)) return 1;
        return MathF.Pow(10, Math.Clamp(-endpointDecibels, 0, 30) / 20);
    }

    public void Mix(ReadOnlySpan<byte> input, float[][] buffers, float sourceGain = 1)
    {
        var requested = requestedMatrix;
        if (requested != targetMatrix)
        {
            // Begin a new ramp at the gains already reached, even during a drag.
            float progress = 1 - (float)remainingFrames / rampFrames;
            for (int channel = 0; channel < targetMatrix.Length; channel++)
            {
                var start = startMatrix[channel];
                var target = targetMatrix[channel];
                for (int speaker = 0; speaker < start.Length; speaker++)
                    start[speaker] = float.Lerp(start[speaker], target[speaker], progress);
            }
            targetMatrix = requested;
            remainingFrames = rampFrames;
        }

        Span<float> channels = stackalloc float[targetMatrix.Length];
        int frames = input.Length / blockAlign;
        for (int frame = 0; frame < frames; frame++)
        {
            var bytes = input.Slice(frame * blockAlign, blockAlign);
            for (int channel = 0; channel < source.Channels.Length; channel++)
                channels[channel] = source.ReadSample(bytes, channel);

            if (expandStereo)
            {
                // Side energy derives from stereo differences; mono vocals stay in front.
                channels[2] = (channels[0] - channels[1]) * 0.35f;
                channels[3] = -channels[2];
            }

            remainingFrames = Math.Max(0, remainingFrames - 1);
            float blend = 1 - (float)remainingFrames / rampFrames;
            for (int output = 0; output < buffers.Length; output++)
            {
                float left = 0;
                float right = 0;
                for (int channel = 0; channel < channels.Length; channel++)
                {
                    var target = targetMatrix[channel];
                    int speaker = output * 2;
                    float leftGain = target[speaker];
                    float rightGain = target[speaker + 1];
                    if (blend < 1)
                    {
                        var start = startMatrix[channel];
                        leftGain = float.Lerp(start[speaker], leftGain, blend);
                        rightGain = float.Lerp(start[speaker + 1], rightGain, blend);
                    }
                    left += channels[channel] * leftGain;
                    right += channels[channel] * rightGain;
                }

                buffers[output][frame * 2] = Math.Clamp(left * sourceGain, -0.95f, 0.95f);
                buffers[output][frame * 2 + 1] = Math.Clamp(right * sourceGain, -0.95f, 0.95f);
            }
        }
    }

    internal static float[][] CreateMatrix(Vector3[] channels, IReadOnlyList<SpeakerSetup> outputs)
    {
        var speakers = outputs.SelectMany(setup => new[] { setup.Left, setup.Right }).ToArray();
        var normalized = speakers.Select(position => position.LengthSquared() < 0.0025f
            ? Vector3.UnitY : Vector3.Normalize(position)).ToArray();
        var levels = outputs.Select(setup => MathF.Pow(10, (float)setup.Gain / 20)).ToArray();
        var matrix = new float[channels.Length][];
        for (int channel = 0; channel < channels.Length; channel++)
        {
            var direction = channels[channel];
            bool bass = direction == Vector3.Zero;
            var alignment = normalized.Select(speaker => Vector3.Dot(speaker, direction)).ToArray();
            float closest = alignment.Max();
            var gains = alignment.Select(dot =>
                bass || (closest <= 0.001f && closest - dot < 0.001f)
                    ? 1f : MathF.Pow(Math.Max(0, dot) / Math.Max(closest, 0.001f), 8)).ToArray();
            float energy = MathF.Sqrt(gains.Sum(gain => gain * gain));
            // Peak headroom for summing correlated channels, with a lower level for LFE.
            float headroom = (bass ? 0.20f : 0.74f) / MathF.Sqrt(Math.Max(1, channels.Length / 2f));
            for (int speaker = 0; speaker < gains.Length; speaker++)
                gains[speaker] = gains[speaker] / Math.Max(energy, 1e-12f) * headroom * levels[speaker / 2];
            matrix[channel] = gains;
        }
        return matrix;
    }

    private static float[][] CreateSimultaneousMatrix(Vector3[] channels, IReadOnlyList<SpeakerSetup> outputs)
    {
        var frontLeft = SourceFormat.At(-30);
        var frontRight = SourceFormat.At(30);
        var stereo = channels.Select(direction => direction switch
        {
            _ when direction == frontLeft => Vector2.UnitX,
            _ when direction == frontRight => Vector2.UnitY,
            _ when direction == Vector3.Zero => new Vector2(0.25f),
            _ when MathF.Abs(direction.X) < 0.001f => new Vector2(0.7071f),
            _ => direction.X < 0 ? new Vector2(0.5f, 0) : new Vector2(0, 0.5f)
        }).ToArray();
        float headroom = 0.9f / MathF.Max(1, MathF.Max(stereo.Sum(pair => pair.X), stereo.Sum(pair => pair.Y)));
        var levels = outputs.Select(setup => headroom * MathF.Pow(10, (float)setup.Gain / 20)).ToArray();
        return stereo.Select(pair => levels.SelectMany(level =>
            new[] { pair.X * level, pair.Y * level }).ToArray()).ToArray();
    }
}
