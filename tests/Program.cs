using System.Buffers.Binary;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using MonitorSurround;
using NAudio.Wave;

Run("XYZ speaker gains", CheckPositions);
Run("Display panel mounts and center spacing follow physical geometry", CheckDisplayPanelGeometry);
Run("Display panels can turn horizontally to face the listener", CheckFacingYaw);
Run("Stereo and anti-phase signals", CheckStereo);
Run("Simultaneous stereo and surround downmix", CheckSimultaneous);
Run("Live mirror follows source position and restores stereo", CheckLivePosition);
Run("Live mirror follows mounted speakers into portrait", CheckLivePanelRotation);
Run("Default mirror compensates software endpoint volume", CheckSourceVolume);
Run("WAVEFORMATEXTENSIBLE mask ordering", CheckChannelMask);
Run("PCM and floating-point decoding", CheckSampleDecoding);
Run("Endpoint float encoding and 7.1 front channel routing", CheckEndpointFloatEncoding);
Run("Endpoint signed PCM24 encoding and valid-bit alignment", CheckEndpointPcm24Encoding);
Run("Endpoint unsigned PCM silence", CheckEndpointSilence);
Run("Live outputs wait for a signal and stop after silence", CheckLiveIdle);
Run("Live startup preserves recent frames within its buffer", CheckLivePreRoll);
Run("Live signal detection reads multichannel PCM and float", CheckLiveSignalFormats);
Run("Independent channel delay and end drain", CheckDelay);
Run("Live delay changes preserve queued audio and drain the active tail", CheckLiveDelay);
Run("Short live audio survives a capture pause", CheckShortLiveAudio);
Run("Independent render clock drift", CheckDrift);
Run("Language selection, regional fallback and formatting", CheckLanguages);
Run("Screen-oriented spatial placement focuses audio on target display", CheckScreenOrientedSpatial);
Run("Multi-source bus separates concurrent app streams by display", CheckMultiSourceSeparation);
Run("Multi-source soft limiter bounds peaks cleanly", CheckMultiSourceSoftLimit);
Run("Multi-source lifecycle updates placements and idles cleanly", CheckMultiSourceLifecycle);
Run("App process tree and window display matching", CheckAppDisplaySelection);
Run("Process loopback capture initializes and stops cleanly", CheckProcessLoopbackSmoke);
Run("Release update parsing, version comparison and SHA-256 verification", CheckAppUpdater);
Run("Live mirror discard drops stale startup pre-roll while staying active", CheckLiveDiscardPending);
Run("Process tracker prunes descendant sessions covered by ancestor tree", CheckAncestorDescendantPruning);

static void CheckLanguages()
{
    if (L.Resolve("ja", "ko-KR") != "ja" || L.Resolve(null, "zh-Hans") != "zh-CN" ||
        L.Resolve("broken", "ko-KR") != "ko" || L.Resolve(null, "es-MX") != "en")
        throw new Exception("Language fallback failed.");
    var previous = L.Code;
    var messages = new HashSet<string>();
    for (int i = 0; i < L.Codes.Length; i++)
    {
        L.Initialize(L.Codes[i]);
        if (L.F("한국어 {0}", "English {0}", "日本語 {0}", "简体中文 {0}", 7) != L.Names[i] + " 7" ||
            !messages.Add(L.PlaybackCompleted)) throw new Exception("Localized messages failed.");
    }
    L.Initialize(previous);
}

static void Run(string name, Action check)
{
    check();
    Console.WriteLine($"PASS {name}");
}

static SpeakerSetup Speaker(string id, decimal x, decimal y, decimal z, decimal width = 0) =>
    new(id, true, x, y, z, width, 0, 0);

static void CheckPositions()
{
    SpeakerSetup[] outputs =
    [
        Speaker("front", 0, 1, 0),
        Speaker("right", 1, 0, 0),
        Speaker("top", 0, 0, 1),
        Speaker("rear", 0, -1, 0),
        Speaker("left", -1, 0, 0),
        Speaker("bottom", 0, 0, -1)
    ];
    var matrix = SpatialMixer.CreateMatrix(
        [Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitY, -Vector3.UnitX, -Vector3.UnitZ],
        outputs);
    for (int channel = 0; channel < matrix.Length; channel++)
    {
        for (int speaker = 0; speaker < outputs.Length; speaker++)
        {
            float left = matrix[channel][speaker * 2];
            float right = matrix[channel][speaker * 2 + 1];
            Near(left, right, "Co-located speakers receive the same gain");
            if (speaker == channel)
                Require(left > 0.2f, $"Channel {channel} should favor aligned speaker {speaker}");
            else
                Near(left, 0, $"Channel {channel} should reject orthogonal or opposing speaker {speaker}");
        }
    }
}

static void CheckDisplayPanelGeometry()
{
    var panel = new DisplayPanel(0.60m, 0.34m, 0);
    var speaker = Speaker("display", 0, 0, 0, width: 1.2m) with { Panel = panel };
    Near((float)panel.Spacing, 0.48f, "Default mount spacing uses the panel width");
    NearVector(speaker.Left, new(-0.24f, 0, -0.1428f), "Default left mount");
    NearVector(speaker.Right, new(0.24f, 0, -0.1428f), "Default right mount");

    panel = panel with { Width = 2, Height = 1, Spread = 0.60m, Bottom = 0.20m };
    (int Rotation, Vector3 Left, Vector3 Right)[] positions =
    [
        (0, new(-0.6f, 0, -0.3f), new(0.6f, 0, -0.3f)),
        (90, new(-0.3f, 0, 0.6f), new(-0.3f, 0, -0.6f)),
        (180, new(0.6f, 0, 0.3f), new(-0.6f, 0, 0.3f)),
        (270, new(0.3f, 0, -0.6f), new(0.3f, 0, 0.6f))
    ];
    foreach (var (rotation, left, right) in positions)
    {
        speaker = speaker with { Panel = panel with { Rotation = rotation } };
        NearVector(speaker.Left, left, $"Left mount at {rotation} degrees clockwise");
        NearVector(speaker.Right, right, $"Right mount at {rotation} degrees clockwise");
        Near(Vector3.Distance(speaker.Left, speaker.Right), 1.2f, "Rotating a panel preserves mount spacing");
    }

    var translated = speaker with { X = 3, Y = 4, Z = 5, Panel = panel with { Rotation = 90, Yaw = 90 } };
    NearVector(translated.Center, new(3, 4, 5), "Translation sets the display center");
    NearVector(translated.Left, new(3, 3.7f, 5.6f), "Yaw and translation move the portrait left mount");
    NearVector(translated.Right, new(3, 3.7f, 4.4f), "Yaw and translation move the portrait right mount");
    var adjacent = translated with { Id = "adjacent", X = 6, Y = 8, Panel = new DisplayPanel(1, 1, 0) };
    Near(Vector3.Distance(translated.Center, adjacent.Center), 5, "Adjacent display spacing is measured center to center");

    static void NearVector(Vector3 actual, Vector3 expected, string message) =>
        Near(Vector3.Distance(actual, expected), 0, message);
}

static void CheckFacingYaw()
{
    var panel = new DisplayPanel(1, 0.6m, 0, Yaw: -27.5m);
    var front = Speaker("display", 0, 3, 0, width: 1.2m) with { Panel = panel };
    Require(front.FacingYaw == 0, "A display in front faces the listener with zero yaw");
    Require((front with { X = -1 }).FacingYaw == 18.4m, "A display front-left turns right by the rounded angle");
    Require((front with { X = 1 }).FacingYaw == -18.4m, "A display front-right turns left by the rounded angle");
    Require((front with { X = 3, Y = 0 }).FacingYaw == -90, "A display directly right turns a quarter turn left");
    Require(Math.Abs((front with { Y = -3 }).FacingYaw) == 180, "A display behind the listener turns around");
    Require((front with { X = -1, Y = -1 }).FacingYaw == 135, "A display behind-left faces inward through the correct quadrant");
    Require((front with { X = -1, Z = 5, Panel = panel with { Rotation = 90 } }).FacingYaw == 18.4m,
        "Panel roll and elevation leave the horizontal facing angle unchanged");
    Require((front with { Y = 0, Z = 4 }).FacingYaw == panel.Yaw &&
        (front with { Y = 0, Z = -4 }).FacingYaw == panel.Yaw,
        "A panel directly above or below the listener keeps its existing yaw");
    Require((front with { Y = 0, Panel = null }).FacingYaw == 0,
        "A layout without a panel uses zero yaw where no horizontal direction exists");

    var left = front with { X = -3, Y = 0, Z = 2 };
    var turned = left with { Panel = panel with { Yaw = left.FacingYaw } };
    Require(left.FacingYaw == 90 && turned.Center == left.Center && turned.Width == left.Width,
        "Turning a display directly left toward the listener keeps its center and width");
    Near(Vector3.Distance(turned.Left, turned.Right), Vector3.Distance(left.Left, left.Right),
        "Turning toward the listener preserves driver spacing");
    Vector3 mountedAxis = turned.Right - turned.Left;
    Near(Vector3.Distance(mountedAxis, new Vector3(0, (float)panel.Spacing, 0)), 0,
        "Positive rightward yaw rotates the mounted left-to-right axis toward positive Y");
}

static void CheckStereo()
{
    var source = new SourceFormat(WaveFormat.CreateIeeeFloatWaveFormat(48000, 2));
    var front = Speaker("front", 0, 1, 0, 1.15m);
    var rearLeft = Speaker("rear left", -0.866m, -0.5m, 0);
    var rearRight = Speaker("rear right", 0.866m, -0.5m, 0);
    var mixer = new SpatialMixer(source, [front, rearLeft, rearRight], expandStereo: true);
    float[][] outputs = [new float[8], new float[8], new float[8]];
    float[] input = [0.5f, 0, 0, 0.5f, 0.5f, 0.5f, 0.5f, -0.5f];

    mixer.Mix(MemoryMarshal.AsBytes(input.AsSpan()), outputs);

    Require(outputs[0][0] > 10 * Math.Abs(outputs[0][1]), "Left impulse favors front left");
    Require(outputs[0][3] > 10 * Math.Abs(outputs[0][2]), "Right impulse favors front right");
    Near(outputs[1][4], 0, "Correlated signal stays out of rear left");
    Near(outputs[2][4], 0, "Correlated signal stays out of rear right");
    Require(outputs[0][6] > 0.1f && outputs[0][7] < -0.1f, "Anti-phase stereo survives front routing");
    Require(outputs[1][6] > 0.05f && outputs[2][6] < -0.05f, "Anti-phase stereo feeds the side channels");
}

static void CheckSimultaneous()
{
    const decimal quietGain = -6;
    SpeakerSetup[] speakers =
    [
        Speaker("front", 0, 1, 0, 1.15m),
        Speaker("rear right", 0.8m, -0.6m, -0.2m),
        Speaker("top left", -0.6m, 0, 0.8m) with { Gain = quietGain }
    ];
    float quietLevel = MathF.Pow(10, (float)quietGain / 20);
    var stereo = new SourceFormat(WaveFormat.CreateIeeeFloatWaveFormat(48000, 2));
    float[] impulses = [0.5f, 0, 0, 0.5f, 0.5f, -0.5f];
    var stereoOutputs = Mix(stereo, impulses, expandStereo: true);
    var unexpanded = Mix(stereo, impulses, expandStereo: false);
    foreach (float[] output in stereoOutputs)
    {
        Require(output[0] > 0, "Left input reaches every endpoint");
        Near(output[1], 0, "Left input stays out of the right channel");
        Near(output[2], 0, "Right input stays out of the left channel");
        Require(output[3] > 0, "Right input reaches every endpoint");
        Near(output[4], output[0], "Anti-phase left input preserves its level");
        Near(output[5], -output[3], "Anti-phase right input preserves its level");
    }
    for (int sample = 0; sample < impulses.Length; sample++)
    {
        Near(stereoOutputs[1][sample], stereoOutputs[0][sample], "Position and width do not change stereo routing");
        Near(stereoOutputs[2][sample], stereoOutputs[0][sample] * quietLevel, "Endpoint gain scales stereo routing");
        for (int speaker = 0; speaker < speakers.Length; speaker++)
            Near(stereoOutputs[speaker][sample], unexpanded[speaker][sample], "Stereo expansion has no effect");
    }

    const uint surroundMask = 0x60f; // Front left, front right, center, LFE, side left, side right.
    var surround = new SourceFormat(ExtensibleFormat(6, 32, surroundMask, floatingPoint: true));
    float[] surroundImpulses = new float[36];
    for (int channel = 0; channel < 6; channel++)
        surroundImpulses[channel * 6 + channel] = 0.5f;

    foreach (float[] output in Mix(surround, surroundImpulses, expandStereo: false))
    {
        Require(output[0] > 0 && output[2] == 0, "Front left input reaches only the left channel");
        Require(output[3] > 0 && output[1] == 0, "Front right input reaches only the right channel");
        Require(output[4] > 0 && output[6] > 0, "Center and LFE are audible");
        Near(output[5], output[4], "Center feeds both channels equally");
        Near(output[7], output[6], "LFE feeds both channels equally");
        Require(output[8] > 0 && output[10] == 0, "Side left input reaches only the left channel");
        Require(output[11] > 0 && output[9] == 0, "Side right input reaches only the right channel");
    }

    float[] chirp = new float[128];
    for (int frame = 0; frame < chirp.Length / 2; frame++)
        chirp[frame * 2] = chirp[frame * 2 + 1] = MathF.Sin(frame * (0.08f + frame * 0.002f)) * 0.5f;
    foreach (float[] output in Mix(stereo, chirp, expandStereo: false))
    {
        Require(output.Any(sample => sample > 0), "The stereo chirp reaches every endpoint");
        for (int frame = 0; frame < output.Length / 2; frame++)
            Near(output[frame * 2], output[frame * 2 + 1], "The stereo chirp reaches both channels");
    }

    float[][] Mix(SourceFormat source, float[] input, bool expandStereo)
    {
        var output = speakers.Select(_ => new float[input.Length / source.Channels.Length * 2]).ToArray();
        new SpatialMixer(source, speakers, expandStereo, OutputMode.Simultaneous)
            .Mix(MemoryMarshal.AsBytes(input.AsSpan()), output);
        return output;
    }
}

static void CheckLivePosition()
{
    const int frames = 4800;
    var source = new SourceFormat(WaveFormat.CreateIeeeFloatWaveFormat(48000, 2));
    SpeakerSetup[] speakers =
    [
        Speaker("upper left", -2, 2, 2),
        Speaker("upper right", 2, 2, 2),
        Speaker("lower left", -2, 2, -2),
        Speaker("lower right", 2, 2, -2)
    ];
    var mixer = new SpatialMixer(source, speakers, expandStereo: false, OutputMode.Simultaneous);
    float[][] outputs = speakers.Select(_ => new float[frames * 2]).ToArray();
    float[] input = new float[frames * 2];
    float[] unchanged = Render(0.4f, -0.2f);

    mixer.UpdateLayout(speakers, new SoundPosition(-2, 1, 2));
    float[] left = Render(0.4f, -0.2f);
    CheckRamp(unchanged[1], outputs[1], "Enabling 3D audio");
    Require(left[0] > left[1], "A source on the left favors the left endpoint");
    Require(left[0] > left[2], "A high source favors the upper endpoint");

    mixer.UpdateLayout(speakers, new SoundPosition(2, 1, -2));
    float[] right = Render(0.4f, -0.2f);
    CheckRamp(left[0], outputs[0], "Moving the source while audio continues");
    Require(right[3] > right[2], "Moving right shifts emphasis to the right endpoint");
    Require(right[3] > right[1], "Lowering the source shifts emphasis to the lower endpoint");

    mixer.UpdateLayout(speakers, new SoundPosition(0, 1, 0));
    float[] near = Render(0.4f, -0.2f);
    mixer.UpdateLayout(speakers, new SoundPosition(0, 15, 0));
    float[] far = Render(0.4f, -0.2f);
    for (int speaker = 0; speaker < speakers.Length; speaker++)
        Require(near[speaker] > far[speaker], "Moving further on the same axis reduces level");

    _ = Render(0.4f, 0);
    Require(outputs.All(output => output[^2] > 0 && output[^1] == 0), "A spatialized left sample stays on the left");
    _ = Render(0, -0.2f);
    Require(outputs.All(output => output[^2] == 0 && output[^1] < 0), "A spatialized right sample stays on the right");

    mixer.UpdateLayout(speakers, position: null);
    float[] restored = Render(0.4f, -0.2f);
    CheckRamp(far[0], outputs[0], "Disabling 3D audio");
    for (int speaker = 0; speaker < speakers.Length; speaker++)
        Near(restored[speaker], unchanged[speaker], "Disabling 3D restores the original mirror level");

    speakers[0] = speakers[0] with { X = 8, Y = -2, Z = 5, Gain = -6 };
    speakers[1] = speakers[1] with { X = -8, Y = -4, Z = -6 };
    mixer.UpdateLayout(speakers, position: null);
    float[] adjusted = Render(0.4f, -0.2f);
    CheckRamp(restored[0], outputs[0], "Changing endpoint gain with 3D audio off");
    Near(adjusted[0], unchanged[0] * MathF.Pow(10, -6 / 20f), "A changed endpoint gain still applies with 3D audio off");
    Near(adjusted[1], unchanged[1], "Geometry edits leave ordinary mirror level unchanged");

    float[] Render(float left, float right)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            input[frame * 2] = left;
            input[frame * 2 + 1] = right;
        }
        mixer.Mix(MemoryMarshal.AsBytes(input.AsSpan()), outputs);
        return outputs.Select(output => output[^2]).ToArray();
    }

    static void CheckRamp(float previous, float[] output, string action)
    {
        float change = Math.Abs(output[^2] - previous);
        Require(change > 0.005f, $"{action} changes the level");
        for (int index = 0; index < output.Length; index += 2)
        {
            Require(output[index] > 0 && output[index + 1] < 0, $"{action} preserves both channels");
            Require(Math.Abs(output[index] - previous) < change / 10, $"{action} does not step the gain");
            previous = output[index];
        }
    }
}

static void CheckLivePanelRotation()
{
    const int frames = 4800;
    var source = new SourceFormat(WaveFormat.CreateIeeeFloatWaveFormat(48000, 2));
    var panel = new DisplayPanel(1.20m, 0.70m, 0);
    var speaker = Speaker("display", 0, 1, 0) with { Panel = panel };
    var sound = new SoundPosition(0, 0, 2);
    var mixer = new SpatialMixer(source, [speaker], expandStereo: false, OutputMode.Simultaneous, sound);
    float[] input = Enumerable.Repeat(0.4f, frames * 2).ToArray();
    float[][] outputs = [new float[input.Length]];
    var output = outputs[0];

    Render();
    Near(output[^2], output[^1], "A horizontal mount gives both channels equal level for a source above");
    float landscapeLeft = output[^2], landscapeRight = output[^1];

    mixer.UpdateLayout([speaker with { Panel = panel with { Rotation = 90 } }], sound);
    Render();
    Require(output[^2] > output[^1], "Clockwise portrait puts the left channel above the right channel");
    Require(Math.Abs(output[0] - landscapeLeft) < Math.Abs(output[^2] - landscapeLeft) / 10 &&
        Math.Abs(output[1] - landscapeRight) < Math.Abs(output[^1] - landscapeRight) / 10,
        "The live rotation starts from the landscape gain in both channels");

    mixer.UpdateLayout([speaker with { Panel = panel with { Rotation = 270 } }], sound);
    Render();
    Require(output[^1] > output[^2], "Counterclockwise portrait puts the right channel above the left channel");

    void Render()
    {
        mixer.Mix(MemoryMarshal.AsBytes(input.AsSpan()), outputs);
        Require(output.All(sample => sample > 0), "Both channels stay audible throughout a live rotation");
    }
}

static void CheckSourceVolume()
{
    const float endpointDecibels = -27.7f;
    float attenuation = MathF.Pow(10, endpointDecibels / 20);
    var source = new SourceFormat(WaveFormat.CreateIeeeFloatWaveFormat(48000, 2));
    SpeakerSetup[] speakers = [Speaker("front", 0, 1, 0), Speaker("quiet", 0, 1, 0) with { Gain = -6 }];
    var mixer = new SpatialMixer(source, speakers, expandStereo: false, OutputMode.Simultaneous);
    float[] capture = [0.5f * attenuation, 0, 0, -0.25f * attenuation];
    float[][] outputs = [new float[capture.Length], new float[capture.Length]];
    float compensation = SpatialMixer.SourceVolumeGain(endpointDecibels, hardwareVolume: false, muted: false);
    float hardwareGain = SpatialMixer.SourceVolumeGain(endpointDecibels, hardwareVolume: true, muted: false);

    mixer.Mix(MemoryMarshal.AsBytes(capture.AsSpan()), outputs, compensation);
    Near(outputs[0][0], 0.45f, "Software endpoint attenuation is recovered on the left");
    Near(outputs[0][1], 0, "The left sample stays out of the right channel");
    Near(outputs[0][2], 0, "The right sample stays out of the left channel");
    Near(outputs[0][3], -0.225f, "Software endpoint attenuation is recovered on the right");
    Near(outputs[1][0], 0.45f * MathF.Pow(10, -6 / 20f), "The target's configured gain still applies");

    mixer.Mix(MemoryMarshal.AsBytes(capture.AsSpan()), outputs, hardwareGain);
    Near(outputs[0][0], 0.45f * attenuation, "Hardware volume leaves captured samples unchanged");
    float mutedGain = SpatialMixer.SourceVolumeGain(endpointDecibels, hardwareVolume: false, muted: true);
    mixer.Mix(MemoryMarshal.AsBytes(capture.AsSpan()), outputs, mutedGain);
    Require(outputs.All(output => output.All(sample => sample == 0)), "A muted source produces silence");
    Near(SpatialMixer.SourceVolumeGain(endpointDecibels, hardwareVolume: true, muted: true), 0,
        "Mute also takes precedence over hardware volume");

    float maximumGain = SpatialMixer.SourceVolumeGain(-100f, hardwareVolume: false, muted: false);
    Near(maximumGain, MathF.Pow(10, 30 / 20f), "Source compensation is capped at 30 dB");
    foreach (float value in new[] { 3f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        Near(SpatialMixer.SourceVolumeGain(value, hardwareVolume: false, muted: false), 1,
            "Positive and invalid endpoint levels leave source gain at unity");

    float[] peaks = [0.5f, -0.5f];
    mixer.Mix(MemoryMarshal.AsBytes(peaks.AsSpan()), outputs, maximumGain);
    Near(outputs[0][0], 0.95f, "Compensated positive peaks are limited");
    Near(outputs[0][1], -0.95f, "Compensated negative peaks are limited");
}

static void CheckChannelMask()
{
    const uint lowFrequency = 1u << 3;
    const uint topBackRight = 1u << 17;
    foreach (bool fromFile in new[] { false, true })
    {
        var source = new SourceFormat(ExtensibleFormat(2, 32, lowFrequency | topBackRight, floatingPoint: true, fromFile));
        Require(source.Channels[0] == Vector3.Zero, "Channel zero is LFE, the lower set bit");
        var upperRear = source.Channels[1];
        Require(upperRear.X > 0 && upperRear.Y < 0 && upperRear.Z > 0, "Top back right follows the higher set bit");
        Near(source.ReadSample([0x00, 0x00, 0x80, 0x3e, 0x00, 0x00, 0x00, 0xbf], 1), -0.5f,
            "Extensible float retains the second interleaved sample");
    }
}

static WaveFormat ExtensibleFormat(int channels, int bits, uint mask, bool floatingPoint, bool fromFile = false,
    int? validBits = null)
{
    const int rate = 48000;
    int blockAlign = channels * bits / 8;
    var bytes = new byte[40];
    BinaryPrimitives.WriteUInt16LittleEndian(bytes, (ushort)WaveFormatEncoding.Extensible);
    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2), (ushort)channels);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), rate);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), rate * blockAlign);
    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(12), (ushort)blockAlign);
    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(14), (ushort)bits);
    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(16), 22);
    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(18), (ushort)(validBits ?? bits));
    BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(20), mask);
    var subformat = new Guid(floatingPoint ? "00000003-0000-0010-8000-00aa00389b71" : "00000001-0000-0010-8000-00aa00389b71");
    subformat.TryWriteBytes(bytes.AsSpan(24));

    if (fromFile)
    {
        using var chunk = new BinaryReader(new MemoryStream(bytes));
        return WaveFormat.FromFormatChunk(chunk, bytes.Length);
    }

    var formatPointer = GCHandle.Alloc(bytes, GCHandleType.Pinned);
    try
    {
        return WaveFormat.MarshalFromPtr(formatPointer.AddrOfPinnedObject());
    }
    finally
    {
        formatPointer.Free();
    }
}

static void CheckSampleDecoding()
{
    Near(new SourceFormat(new WaveFormat(48000, 8, 1)).ReadSample([0x00], 0), -1, "PCM 8-bit bias");
    Near(new SourceFormat(new WaveFormat(48000, 16, 1)).ReadSample([0x00, 0xc0], 0), -0.5f, "PCM 16-bit sign");
    var pcm24 = new SourceFormat(ExtensibleFormat(2, 24, 3, floatingPoint: false));
    byte[] stereo24 = [0x00, 0x00, 0xc0, 0x00, 0x00, 0x20];
    Near(pcm24.ReadSample(stereo24, 0), -0.5f, "PCM 24-bit sign extension");
    Near(pcm24.ReadSample(stereo24, 1), 0.25f, "PCM 24-bit interleaving");
    Near(new SourceFormat(new WaveFormat(48000, 32, 1)).ReadSample([0x00, 0x00, 0x00, 0x80], 0),
        -1, "PCM 32-bit signed minimum");
    var floating = new SourceFormat(WaveFormat.CreateIeeeFloatWaveFormat(48000, 1));
    Near(floating.ReadSample([0x00, 0x00, 0xc0, 0x7f], 0), 0, "Float NaN is muted");
    Near(floating.ReadSample([0x00, 0x00, 0x00, 0x40], 0), 1, "Float overrange is clamped");
}

static void CheckEndpointFloatEncoding()
{
    var stereo = new DeviceMixOutput.MixFormatWriter(WaveFormat.CreateIeeeFloatWaveFormat(48000, 2));
    var stereoBytes = new byte[stereo.BlockAlign];
    Require(stereo.Write([0.75f, -0.5f], stereoBytes, gain: 0.5f), "Stereo output contains a signal");
    Near(BinaryPrimitives.ReadSingleLittleEndian(stereoBytes), 0.375f, "Stereo left uses float32 and gain");
    Near(BinaryPrimitives.ReadSingleLittleEndian(stereoBytes.AsSpan(4)), -0.25f, "Stereo right uses float32 and gain");

    const uint surround71Mask = 0x63f;
    var surround = new DeviceMixOutput.MixFormatWriter(ExtensibleFormat(8, 32, surround71Mask, floatingPoint: true));
    var surroundBytes = new byte[surround.BlockAlign * 2];
    surroundBytes.AsSpan().Fill(0xff);
    Require(surround.Write([0.25f, -0.5f, -0.75f, 0.125f], surroundBytes, gain: 1), "7.1 output contains a signal");
    for (int frame = 0; frame < 2; frame++)
    {
        var output = surroundBytes.AsSpan(frame * surround.BlockAlign, surround.BlockAlign);
        Near(BinaryPrimitives.ReadSingleLittleEndian(output), frame == 0 ? 0.25f : -0.75f, "Only front left receives left input");
        Near(BinaryPrimitives.ReadSingleLittleEndian(output[4..]), frame == 0 ? -0.5f : 0.125f, "Only front right receives right input");
        Require(output[8..].IndexOfAnyExcept((byte)0) == -1, "All six remaining channels are silent in each frame");
    }
}

static void CheckEndpointPcm24Encoding()
{
    var packed = new DeviceMixOutput.MixFormatWriter(ExtensibleFormat(2, 24, 3, floatingPoint: false));
    var packedBytes = new byte[packed.BlockAlign];
    Require(packed.Write([-0.5f, 1f], packedBytes, gain: 1), "Packed PCM24 contains a signal");
    Require(packedBytes.AsSpan().SequenceEqual(new byte[] { 0x00, 0x00, 0xc0, 0xff, 0xff, 0x7f }),
        "Packed PCM24 is interleaved, signed, and clips to the positive maximum");

    var padded = new DeviceMixOutput.MixFormatWriter(ExtensibleFormat(2, 32, 3, floatingPoint: false, validBits: 24));
    var paddedBytes = new byte[padded.BlockAlign];
    Require(padded.Write([-0.5f, 1f], paddedBytes, gain: 1), "PCM24 in a 32-bit container contains a signal");
    Require(paddedBytes.AsSpan().SequenceEqual(new byte[] { 0x00, 0x00, 0x00, 0xc0, 0x00, 0xff, 0xff, 0x7f }),
        "Valid PCM24 bits are left-aligned in each 32-bit sample");
}

static void CheckEndpointSilence()
{
    var mono = new DeviceMixOutput.MixFormatWriter(new WaveFormat(48000, 8, 1));
    byte[] data = [0xff, 0xff];
    Require(!mono.Write([0f, 0f, float.NaN, float.PositiveInfinity], data, gain: 1),
        "Zero and non-finite inputs are reported as silent");
    Require(data.AsSpan().SequenceEqual(new byte[] { 128, 128 }), "Unsigned PCM silence uses the midpoint byte");
}

static void CheckLiveIdle()
{
    const int idleMilliseconds = 100;
    var source = new SourceFormat(new WaveFormat(48000, 16, 2));
    var input = new LiveInputBuffer(source, idleMilliseconds);
    byte[] silent = [0, 0, 0, 0];
    byte[] audible = [0, 0, 0, 32];
    long start = Stopwatch.Frequency;
    long idle = (long)(Stopwatch.Frequency * (idleMilliseconds / 1000.0));

    Require(!input.IsSignalRecent(start), "An empty source leaves live outputs idle");
    input.Accept(silent, start, bufferForStart: true);
    Require(!input.IsSignalRecent(start), "Silent input cannot start live outputs");

    input.Accept(audible, start, bufferForStart: true);
    Require(input.IsSignalRecent(start), "An audible frame requests live output");
    Require(input.Drain().SelectMany(packet => packet).SequenceEqual(audible),
        "The first audible frame is available when live output starts");
    input.Accept(silent, start + idle / 2, bufferForStart: false);
    Require(input.IsSignalRecent(start + idle / 2), "A short gap keeps live outputs active");
    Require(!input.IsSignalRecent(start + idle * 2), "The idle window expires when capture callbacks stop");

    input.Accept(silent, start + idle * 2, bufferForStart: true);
    Require(!input.IsSignalRecent(start + idle * 2), "Silent input cannot restart live outputs");
    input.Accept(audible, start + idle * 3, bufferForStart: true);
    Require(input.IsSignalRecent(start + idle * 3), "A fresh signal can restart live outputs");
}

static void CheckLivePreRoll()
{
    var source = new SourceFormat(new WaveFormat(48000, 16, 2));
    var input = new LiveInputBuffer(source);
    int frameBytes = source.Format.BlockAlign;
    int bytesPerSecond = source.Format.AverageBytesPerSecond;
    long now = Stopwatch.Frequency;

    byte[] onset = [0, 24, 0, 0];
    byte[] following = [0, 0, 0, 16];
    byte[] largePacket = new byte[bytesPerSecond * 2];
    onset.CopyTo(largePacket.AsSpan(largePacket.Length - frameBytes));
    input.Accept(largePacket, now, bufferForStart: true);
    Require(input.BufferedBytes >= frameBytes && input.BufferedBytes < bytesPerSecond,
        "Startup history is bounded after a large audible capture block");
    byte[] recent = input.Drain().SelectMany(packet => packet).ToArray();
    Require(recent.AsSpan(recent.Length - frameBytes).SequenceEqual(onset),
        "Trimming keeps the newest complete frame");

    input.Accept(onset, now, bufferForStart: true);
    input.Accept(following, now, bufferForStart: true);
    byte[] preroll = input.Drain().SelectMany(packet => packet).ToArray();

    Require(preroll.Length % frameBytes == 0, "Buffered packets retain frame alignment");
    Require(preroll.Length >= 2 * frameBytes, "Short startup samples are still buffered");
    Require(preroll.AsSpan(preroll.Length - 2 * frameBytes, frameBytes).SequenceEqual(onset),
        "The first audible frame survives startup buffering");
    Require(preroll.AsSpan(preroll.Length - frameBytes).SequenceEqual(following),
        "Startup frames drain in source order");
    Require(input.BufferedBytes == 0, "Draining consumes startup history");

    input.Accept(following, now, bufferForStart: false);
    Require(input.BufferedBytes == 0, "Active playback does not queue a second copy of frames");
}

static void CheckLiveSignalFormats()
{
    const uint surroundMask = 0x63f;
    var pcm = new SourceFormat(ExtensibleFormat(8, 16, surroundMask, floatingPoint: false));
    var floating = new SourceFormat(ExtensibleFormat(8, 32, surroundMask, floatingPoint: true));
    byte[] pcmFrame = new byte[pcm.Format.BlockAlign];
    byte[] floatFrame = new byte[floating.Format.BlockAlign];

    Require(!pcm.HasSignal(pcmFrame) && !floating.HasSignal(floatFrame), "Silent 7.1 frames leave live outputs idle");
    BinaryPrimitives.WriteInt16LittleEndian(pcmFrame.AsSpan(14), 1);
    BinaryPrimitives.WriteSingleLittleEndian(floatFrame.AsSpan(28), float.NaN);
    Require(!pcm.HasSignal(pcmFrame), "PCM noise under the signal threshold stays silent");
    Require(!floating.HasSignal(floatFrame), "An invalid float sample stays silent");

    BinaryPrimitives.WriteInt16LittleEndian(pcmFrame.AsSpan(14), -8192);
    BinaryPrimitives.WriteSingleLittleEndian(floatFrame.AsSpan(28), -0.25f);
    Require(pcm.HasSignal(pcmFrame), "Signal detection reads the final channel of interleaved 7.1 PCM");
    Require(floating.HasSignal(floatFrame), "Signal detection reads the final channel of interleaved 7.1 float");
}

static void CheckDelay()
{
    var ring = new SpeakerBuffer(8000, 40, leftMs: 0.25, rightMs: 0.5);
    ring.Add([0.7f, -0.4f]);
    ring.Complete();

    var bytes = new byte[8 * ring.WaveFormat.BlockAlign];
    int count = ring.Read(bytes, 0, bytes.Length);
    Require(count == 5 * ring.WaveFormat.BlockAlign, "Read includes the final right-channel delay frame");
    float[] expected = [0, 0, 0, 0, 0.7f, 0, 0, 0, 0, -0.4f];
    var samples = MemoryMarshal.Cast<byte, float>(bytes.AsSpan(0, count));
    for (int sample = 0; sample < samples.Length; sample++)
        Near(samples[sample], expected[sample], $"Delayed sample {sample}");
    Require(ring.Read(bytes, 0, bytes.Length) == 0, "Completed stream returns EOF after the delay tail");
}

static void CheckLiveDelay()
{
    const int rate = 8000;
    const int bufferMs = 40;
    const int framesPerBlock = 80;
    var ring = new SpeakerBuffer(rate, bufferMs, 0, 0);
    int blockAlign = ring.WaveFormat.BlockAlign;
    float[] steady = Enumerable.Repeat(0.25f, framesPerBlock * 2).ToArray();
    var bytes = new byte[framesPerBlock * blockAlign];
    ring.Add(Enumerable.Repeat(0.25f, (rate * bufferMs / 1000 + 1) * 2).ToArray());
    ring.Add(steady);
    ReadSteady(ring, bytes, framesPerBlock);

    ring.UpdateDelay(leftMs: 2, rightMs: 12);
    for (int block = 0; block < 100; block++)
    {
        ring.Add(steady);
        Require(ring.Read(bytes, 0, bytes.Length) == bytes.Length, "Changing delay keeps the provider open");
        foreach (float sample in MemoryMarshal.Cast<byte, float>(bytes))
            Require(sample is > 0.15f and < 0.4f, $"Changing delay keeps the steady signal continuous ({sample})");
    }

    ring.Add([0.75f, 0.75f]);
    int pending = ring.Pending;
    ring.Complete();
    var tail = new byte[(pending + rate / 2) * blockAlign];
    int count = ring.Read(tail, 0, tail.Length);
    var output = MemoryMarshal.Cast<byte, Vector2>(tail.AsSpan(0, count));
    int leftPeak = -1, rightPeak = -1;
    for (int frame = 0; frame < output.Length; frame++)
    {
        if (output[frame].X > 0.5f) leftPeak = frame;
        if (output[frame].Y > 0.5f) rightPeak = frame;
    }
    Require(leftPeak >= 0 && Math.Abs(rightPeak - leftPeak - 80) <= 1,
        $"The updated 10 ms delay difference is applied, got peaks at {leftPeak} and {rightPeak}");
    Require(Math.Abs(output.Length - pending - 96) <= 1,
        $"Completion drains the configured 12 ms tail, got {output.Length - pending} frames");
    Require(ring.Read(tail, 0, tail.Length) == 0, "The live delay buffer reaches EOF after the tail");
}

static void CheckShortLiveAudio()
{
    var source = new SourceFormat(WaveFormat.CreateIeeeFloatWaveFormat(8000, 2));
    var gate = new LiveInputBuffer(source);
    var ring = new SpeakerBuffer(8000, 65, leftMs: 0, rightMs: 0.5);
    float[] notification = [0.5f, 0.5f];
    long started = Stopwatch.GetTimestamp();
    gate.Accept(MemoryMarshal.AsBytes(notification.AsSpan()), started, bufferForStart: true);
    foreach (var packet in gate.Drain()) ring.Add(MemoryMarshal.Cast<byte, float>(packet));
    var bytes = new byte[16 * ring.WaveFormat.BlockAlign];
    ring.Read(bytes, 0, bytes.Length);
    Near(ring.Peak, 0, "Short input waits for the startup buffer");

    long paused = started + Stopwatch.Frequency / 8;
    Require(gate.CapturePaused(paused), "A packet gap is detected while the signal is recent");
    Require(!gate.CapturePaused(paused), "The same gap is reported only once");
    ring.FlushLiveTail();
    Require(ring.Read(bytes, 0, bytes.Length) == bytes.Length, "The live provider remains open");
    var samples = MemoryMarshal.Cast<byte, float>(bytes);
    Near(samples[0], 0.5f, "Short onset reaches the left speaker");
    Require(samples[9] > 0.49f, "Delay tail reaches the right speaker within clock correction tolerance");
}

static void CheckDrift()
{
    const int rate = 8000;
    const int framesPerTick = 80;
    const int bufferMs = 40;
    const int target = rate * bufferMs / 1000;
    const int ticks = 12000;
    var fast = new SpeakerBuffer(rate, bufferMs, 0, 0);
    var slow = new SpeakerBuffer(rate, bufferMs, 0, 0);
    float[] source = Enumerable.Repeat(0.25f, (target + framesPerTick) * 2).ToArray();
    var fastOutput = new byte[(framesPerTick + 1) * fast.WaveFormat.BlockAlign];
    var slowOutput = new byte[(framesPerTick + 1) * slow.WaveFormat.BlockAlign];
    fast.Add(source.AsSpan(0, (target + 1) * 2));
    slow.Add(source.AsSpan(0, (target + 1) * 2));

    for (int tick = 0; tick < ticks; tick++)
    {
        fast.Add(source.AsSpan(0, framesPerTick * 2));
        slow.Add(source.AsSpan(0, framesPerTick * 2));
        // Advance each endpoint at its own rate, 1000 ppm above and below capture.
        int skewFrames = (tick + 1) * framesPerTick / 1000 - tick * framesPerTick / 1000;
        ReadSteady(fast, fastOutput, framesPerTick + skewFrames);
        ReadSteady(slow, slowOutput, framesPerTick - skewFrames);
    }

    Require(Math.Abs(fast.Pending - target) < 45, $"Fast endpoint queue stays bounded ({fast.Pending} frames)");
    Require(Math.Abs(slow.Pending - target) < 45, $"Slow endpoint queue stays bounded ({slow.Pending} frames)");
    fast.Abandon();
    Require(fast.Read(fastOutput, 0, fastOutput.Length) == 0, "Abandoned endpoint stops");
    slow.Add(source.AsSpan(0, framesPerTick * 2));
    ReadSteady(slow, slowOutput, framesPerTick);
}

static void ReadSteady(SpeakerBuffer ring, byte[] output, int frames)
{
    int count = frames * ring.WaveFormat.BlockAlign;
    Require(ring.Read(output, 0, count) == count, "Active endpoint fills the request");
    var samples = MemoryMarshal.Cast<byte, float>(output.AsSpan(0, count));
    foreach (float sample in samples)
    {
        if (sample != 0.25f)
            throw new InvalidOperationException($"Clock correction produced a dropout ({sample})");
    }
}

static void CheckScreenOrientedSpatial()
{
    var format = new SourceFormat(WaveFormat.CreateIeeeFloatWaveFormat(48000, 2));
    var left = Speaker("left", -0.76m, 1.35m, 0, 0.48m);
    var center = Speaker("center", 0, 1.35m, 0, 0.48m);
    var right = Speaker("right", 0.76m, 1.35m, 0, 0.48m);
    SpeakerSetup[] outputs = [left, center, right];

    var mixer = new SpatialMixer(format, outputs, true, OutputMode.Spatial,
        new SourcePlacement(new SoundPosition(left.X, left.Y, left.Z), OrientToPosition: true, AnchorDisplay: left));
    float[] input = Enumerable.Repeat(0.5f, 2000 * 2).ToArray();
    float[][] buffers = [new float[2000 * 2], new float[2000 * 2], new float[2000 * 2]];
    mixer.Mix(MemoryMarshal.AsBytes(input.AsSpan()), buffers);

    float leftAmp = MathF.Abs(buffers[0][^2]) + MathF.Abs(buffers[0][^1]);
    float centerAmp = MathF.Abs(buffers[1][^2]) + MathF.Abs(buffers[1][^1]);
    float rightAmp = MathF.Abs(buffers[2][^2]) + MathF.Abs(buffers[2][^1]);
    Require(leftAmp > centerAmp * 2f && leftAmp > rightAmp * 5.6f,
        $"Left anchor must focus strongly on left monitor (L={leftAmp:F4}, C={centerAmp:F4}, R={rightAmp:F4})");

    mixer.UpdateLayout(outputs, new SourcePlacement(new SoundPosition(right.X, right.Y, right.Z), OrientToPosition: true, AnchorDisplay: right));
    mixer.Mix(MemoryMarshal.AsBytes(input.AsSpan()), buffers);
    float leftAfter = MathF.Abs(buffers[0][^2]) + MathF.Abs(buffers[0][^1]);
    float rightAfter = MathF.Abs(buffers[2][^2]) + MathF.Abs(buffers[2][^1]);
    Require(rightAfter > leftAfter * 5.6f && MathF.Abs(rightAfter - leftAmp) < 0.002f,
        $"Right anchor should mirror left anchor (L={leftAfter:F4}, R={rightAfter:F4})");

    var low = Speaker("low", 0, 1.35m, 0, 0.48m);
    var high = Speaker("high", 0, 1.35m, 0.80m, 0.48m);
    var vertMixer = new SpatialMixer(format, [low, high], false, OutputMode.Spatial,
        new SourcePlacement(new SoundPosition(high.X, high.Y, high.Z), OrientToPosition: true, AnchorDisplay: high));
    float[][] vertBuffers = [new float[2000 * 2], new float[2000 * 2]];
    vertMixer.Mix(MemoryMarshal.AsBytes(input.AsSpan()), vertBuffers);
    float lowAmp = MathF.Abs(vertBuffers[0][^2]) + MathF.Abs(vertBuffers[0][^1]);
    float highAmp = MathF.Abs(vertBuffers[1][^2]) + MathF.Abs(vertBuffers[1][^1]);
    Require(highAmp > lowAmp * 1.5f, $"Upper display anchor should favor upper monitor (low={lowAmp:F4}, high={highAmp:F4})");
}

static void CheckMultiSourceSeparation()
{
    const int rate = 48000;
    const int blockFrames = 480;
    const int blocks = 10;
    var left = Speaker("left", -0.76m, 1.35m, 0, 0.48m);
    var right = Speaker("right", 0.76m, 1.35m, 0, 0.48m);
    var bus = new MultiSourceBus(rate, [left, right], true, OutputMode.Spatial);
    bus.UpsertSource("app:a", new SourcePlacement(new SoundPosition(left.X, left.Y, left.Z), true, left));
    bus.UpsertSource("app:b", new SourcePlacement(new SoundPosition(right.X, right.Y, right.Z), true, right));

    var leftOut = new float[blocks * blockFrames];
    var rightOut = new float[blocks * blockFrames];
    var blockA = new float[blockFrames * 2];
    var blockB = new float[blockFrames * 2];
    float[][] mixed = [new float[blockFrames * 2], new float[blockFrames * 2]];
    long now = Stopwatch.GetTimestamp();

    for (int b = 0; b < blocks; b++)
    {
        for (int i = 0; i < blockFrames; i++)
        {
            int sampleIdx = b * blockFrames + i;
            float sA = 0.4f * MathF.Sin(2f * MathF.PI * 500f * sampleIdx / rate);
            float sB = 0.4f * MathF.Sin(2f * MathF.PI * 1500f * sampleIdx / rate);
            blockA[i * 2] = blockA[i * 2 + 1] = sA;
            blockB[i * 2] = blockB[i * 2 + 1] = sB;
        }
        bus.PushSamples("app:a", blockA, now);
        bus.PushSamples("app:b", blockB, now);
        bus.MixBlock(blockFrames, mixed, now);
        for (int i = 0; i < blockFrames; i++)
        {
            float lSample = (mixed[0][i * 2] + mixed[0][i * 2 + 1]) * 0.5f;
            float rSample = (mixed[1][i * 2] + mixed[1][i * 2 + 1]) * 0.5f;
            Require(float.IsFinite(lSample) && MathF.Abs(lSample) <= 0.95f, "Left output stayed finite and bounded");
            Require(float.IsFinite(rSample) && MathF.Abs(rSample) <= 0.95f, "Right output stayed finite and bounded");
            leftOut[b * blockFrames + i] = lSample;
            rightOut[b * blockFrames + i] = rSample;
        }
    }

    static float ToneMagnitude(ReadOnlySpan<float> signal, float freq, int rate)
    {
        double cosSum = 0, sinSum = 0;
        for (int i = 0; i < signal.Length; i++)
        {
            double phase = 2 * Math.PI * freq * i / rate;
            cosSum += signal[i] * Math.Cos(phase);
            sinSum += signal[i] * Math.Sin(phase);
        }
        return (float)Math.Sqrt(cosSum * cosSum + sinSum * sinSum) / signal.Length;
    }

    var leftTail = leftOut.AsSpan(5 * blockFrames);
    var rightTail = rightOut.AsSpan(5 * blockFrames);
    float l500 = ToneMagnitude(leftTail, 500f, rate);
    float l1500 = ToneMagnitude(leftTail, 1500f, rate);
    float r500 = ToneMagnitude(rightTail, 500f, rate);
    float r1500 = ToneMagnitude(rightTail, 1500f, rate);
    Require(l500 > l1500 * 6f, $"Left monitor must carry predominantly source A (500Hz={l500:F4}, 1500Hz={l1500:F4})");
    Require(r1500 > r500 * 6f, $"Right monitor must carry predominantly source B (1500Hz={r1500:F4}, 500Hz={r500:F4})");
}

static void CheckMultiSourceSoftLimit()
{
    Near(SpatialMixer.SoftLimit(0f), 0f, "Soft limiter preserves zero");
    Near(SpatialMixer.SoftLimit(0.85f), 0.85f, "Soft limiter is linear up to +0.85");
    Near(SpatialMixer.SoftLimit(-0.85f), -0.85f, "Soft limiter is linear down to -0.85");
    float mild = SpatialMixer.SoftLimit(0.90f);
    float strong = SpatialMixer.SoftLimit(1.05f);
    float extreme = SpatialMixer.SoftLimit(3.0f);
    float negative = SpatialMixer.SoftLimit(-5.0f);
    Require(mild > 0.85f && mild < strong && strong < 0.95f && extreme <= 0.95f,
        $"Positive peaks saturate monotonically below 0.95 ({mild:F4}, {strong:F4}, {extreme:F4})");
    Require(negative < -0.85f && negative >= -0.95f, $"Negative peaks saturate above -0.95 ({negative:F4})");
    Near(SpatialMixer.SoftLimit(float.NaN), 0f, "Soft limiter zeroes NaN");
    Near(SpatialMixer.SoftLimit(float.PositiveInfinity), 0f, "Soft limiter zeroes Infinity");
}

static void CheckMultiSourceLifecycle()
{
    const int rate = 48000;
    const int frames = 960;
    var left = Speaker("left", -0.76m, 1.35m, 0, 0.48m);
    var right = Speaker("right", 0.76m, 1.35m, 0, 0.48m);
    var bus = new MultiSourceBus(rate, [left, right], false, OutputMode.Spatial);
    long t0 = Stopwatch.GetTimestamp();
    bus.UpsertSource("a", new SourcePlacement(new SoundPosition(left.X, left.Y, left.Z), true, left));
    float[] tone = Enumerable.Repeat(0.3f, frames * 2).ToArray();
    bus.PushSamples("a", tone, t0);
    Require(bus.HasRecentSignal(t0), "Active channel signals bus");
    Require(bus.GetPeak("a") >= 0.29f, "Channel peak tracks pushed level");

    float[][] mixed = [new float[frames * 2], new float[frames * 2]];
    Require(bus.MixBlock(frames, mixed, t0), "Primed block mixes audio");
    Require(mixed[0][^1] > mixed[1][^1] * 2f, "Source A starts anchored to left");

    bus.UpdateLayout([left, right], new Dictionary<string, SourcePlacement?>
    {
        ["a"] = new SourcePlacement(new SoundPosition(right.X, right.Y, right.Z), true, right)
    }, positionEffect: true);
    for (int i = 0; i < 4; i++)
    {
        bus.PushSamples("a", tone, t0);
        bus.MixBlock(frames, mixed, t0);
    }
    Require(mixed[1][^1] > mixed[0][^1] * 2f, "Live layout move shifts source A to right");

    bus.UpsertSource("b", new SourcePlacement(new SoundPosition(left.X, left.Y, left.Z), true, left));
    bus.PushSamples("b", tone, t0);
    bus.RemoveSource("a");
    Require(bus.ActiveSourceCount == 1 && bus.MixBlock(frames, mixed, t0), "Remaining source continues after removal");
    Require(!bus.HasRecentSignal(t0 + Stopwatch.Frequency * 2, idleMilliseconds: 750), "Bus enters idle after timeout");
}

static void CheckAppDisplaySelection()
{
    var table = new Dictionary<uint, (uint ParentPid, string Name)>
    {
        [1] = (0, "explorer.exe"),
        [100] = (1, "chrome.exe"),
        [101] = (100, "chrome.exe"),
        [102] = (101, "chrome.exe"),
        [200] = (1, "vlc.exe"),
        [300] = (301, "loopA.exe"),
        [301] = (300, "loopB.exe")
    };
    Require(AppDisplayResolver.ResolveRootPid(102, table) == 100, "Browser child resolves to root process");
    Require(AppDisplayResolver.ResolveRootPid(200, table) == 200, "Standalone player is its own root");
    Require(AppDisplayResolver.ResolveRootPid(300, table) == 300, "Differently named parent stops walk cleanly");

    var tree = AppDisplayResolver.CollectTreePids(100, table);
    Require(tree.SetEquals([100u, 101u, 102u]), "CollectTreePids collects entire browser process tree");

    var pick = AppDisplayResolver.PickBestDisplay([
        new WindowCandidate(1, 100, 0, 0, 80, 40, @"\\.\DISPLAY2", 1920, 1080, true, true, 0),
        new WindowCandidate(2, 100, 0, 0, 800, 600, @"\\.\DISPLAY2", 1920, 1080, false, false, 1),
        new WindowCandidate(3, 100, 0, 0, 1280, 720, @"\\.\DISPLAY1", 1920, 1080, true, true, 2)
    ]);
    Require(pick == @"\\.\DISPLAY1", $"Foreground window beats background window ({pick})");

    var fullscreenPick = AppDisplayResolver.PickBestDisplay([
        new WindowCandidate(2, 100, 0, 0, 1920, 1080, @"\\.\DISPLAY2", 1920, 1080, false, false, 3),
        new WindowCandidate(3, 100, 0, 0, 1280, 720, @"\\.\DISPLAY1", 1920, 1080, true, true, 1)
    ]);
    Require(fullscreenPick == @"\\.\DISPLAY2", $"Fullscreen video beats smaller foreground window ({fullscreenPick})");

    var disp1 = new DisplayInfo("k1", "DELL U27", 0.60m, 0.34m, 0) { GdiName = @"\\.\DISPLAY1" };
    var disp2 = new DisplayInfo("k2", "LG ULTRAGEAR", 0.60m, 0.34m, 0) { GdiName = @"\\.\DISPLAY2" };
    DisplayMatchCandidate[] candidates = [
        new("id1", "DELL U27 (NVIDIA)", true, false, disp1),
        new("id2", "DELL U27 (Active)", true, true, disp1),
        new("id3", "LG ULTRAGEAR (DisplayPort)", true, true, null)
    ];
    Require(DisplayDiscovery.MatchGdiDisplay(@"\\.\DISPLAY1", candidates, [disp1, disp2]) == 1,
        "Exact GDI match prefers enabled candidate");
    Require(DisplayDiscovery.MatchGdiDisplay(@"\\.\DISPLAY2", candidates, [disp1, disp2]) == 2,
        "Fallback matches monitor friendly name when physical match is unavailable");
    Require(DisplayDiscovery.MatchGdiDisplay(@"\\.\DISPLAY9", candidates, [disp1, disp2]) == -1,
        "Unknown display returns -1");
}

static void CheckProcessLoopbackSmoke()
{
    if (!ProcessLoopbackCapture.IsSupported) return;
    using var capture = new ProcessLoopbackCapture((uint)Environment.ProcessId, 48000, _ => { });
    capture.Start();
    Thread.Sleep(60);
    capture.Dispose();
}

static void CheckAppUpdater()
{
    Require(AppUpdater.TryParseTagVersion("v1.2.0", out var v120) && v120 == new Version(1, 2, 0), "Parses v1.2.0");
    Require(AppUpdater.TryParseTagVersion(" 1.2 ", out var v12) && v12 == new Version(1, 2, 0), "Normalizes 2-part version");
    Require(AppUpdater.TryParseTagVersion("v1.2.0-rc1", out var vRc) && vRc == new Version(1, 2, 0), "Strips prerelease suffix");
    Require(!AppUpdater.TryParseTagVersion("release-next", out _), "Rejects non-numeric tag");
    Require(v120 > new Version(1, 1, 0), "Version comparison orders 1.2.0 > 1.1.0");

    string sha = new string('a', 64);
    string releaseJson = $$"""
    {
      "tag_name": "v1.2.0",
      "html_url": "https://github.com/Gameyang/MonitorSurround-web/releases/tag/v1.2.0",
      "draft": false,
      "prerelease": false,
      "assets": [
        {
          "name": "MonitorSurround-Setup-x64.exe",
          "browser_download_url": "https://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.0/MonitorSurround-Setup-x64.exe",
          "size": 47000000,
          "digest": "sha256:{{sha}}"
        },
        {
          "name": "SHA256SUMS.txt",
          "browser_download_url": "https://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.0/SHA256SUMS.txt"
        }
      ]
    }
    """;
    var parsed = AppUpdater.ParseLatestReleaseJson(releaseJson);
    Require(parsed != null && parsed.Version == new Version(1, 2, 0) &&
        parsed.InstallerSha256 == sha && parsed.InstallerBytes == 47000000 &&
        parsed.ChecksumUrl != null, "Parses GitHub release JSON assets and digest");

    string draftJson = """{"tag_name":"v1.3.0","draft":true,"prerelease":false,"assets":[]}""";
    Require(AppUpdater.ParseLatestReleaseJson(draftJson) == null, "Ignores draft releases");
    string preJson = """{"tag_name":"v1.3.0","draft":false,"prerelease":true,"assets":[]}""";
    Require(AppUpdater.ParseLatestReleaseJson(preJson) == null, "Ignores prereleases");

    string sums = $"{sha.ToUpperInvariant()}  MonitorSurround-Setup-x64.exe\n{new string('b', 64)} *MonitorSurround-Portable-x64.zip\n";
    Require(AppUpdater.ParseSha256Sums(sums, "MonitorSurround-Setup-x64.exe") == sha, "Parses lowercase SHA-256 for installer");
    Require(AppUpdater.ParseSha256Sums(sums, "MonitorSurround-Portable-x64.zip") == new string('b', 64), "Handles asterisk binary flag");
    Require(AppUpdater.ParseSha256Sums(sums, "missing.exe") == null, "Returns null for missing checksum entry");

    Require(AppUpdater.IsAllowedDownloadUrl(parsed!.InstallerUrl), "Accepts official GitHub release download URL");
    Require(!AppUpdater.IsAllowedDownloadUrl("https://evil.example.com/MonitorSurround-Setup-x64.exe"), "Rejects third-party host");
    Require(!AppUpdater.IsAllowedDownloadUrl("http://github.com/Gameyang/MonitorSurround-web/releases/download/v1.2.0/MonitorSurround-Setup-x64.exe"), "Rejects unencrypted HTTP");

    string fakeLocal = Path.Combine(Path.GetTempPath(), "MSUpdaterTest");
    string installedExe = Path.Combine(fakeLocal, "Programs", "MonitorSurround", "MonitorSurround.exe");
    string portableExe = Path.Combine(fakeLocal, "Portable", "MonitorSurround.exe");
    Require(AppUpdater.IsInstalledCopy(installedExe, fakeLocal), "Detects installed executable path");
    Require(!AppUpdater.IsInstalledCopy(portableExe, fakeLocal), "Distinguishes portable executable path");
}

static void CheckLiveDiscardPending()
{
    var format = new SourceFormat(WaveFormat.CreateIeeeFloatWaveFormat(48000, 2));
    var buffer = new LiveInputBuffer(format);
    long now = Stopwatch.GetTimestamp();
    float[] tone = Enumerable.Repeat(0.4f, 960 * 2).ToArray();
    buffer.Accept(MemoryMarshal.AsBytes(tone.AsSpan()), now, bufferForStart: true);
    Require(buffer.BufferedBytes > 0 && buffer.IsSignalRecent(now), "Live buffer queues startup audio when signal arrives");
    buffer.DiscardPending();
    Require(buffer.BufferedBytes == 0 && buffer.Drain().Count == 0, "DiscardPending drops stale queued audio");
    Require(buffer.IsSignalRecent(now), "DiscardPending preserves active signal tracking");
}

static void CheckAncestorDescendantPruning()
{
    var table = new Dictionary<uint, (uint ParentPid, string Name)>
    {
        [500] = (1, "steam.exe"),
        [600] = (500, "steamwebhelper.exe"),
        [601] = (600, "helper.exe"),
        [700] = (1, "vlc.exe"),
        [800] = (801, "cycleA.exe"),
        [801] = (800, "cycleB.exe")
    };
    uint[] roots = [500, 600, 601, 700, 800];
    var covered = AppDisplayResolver.MapCoveredDescendants(roots, table);
    Require(covered.Count == 2 && covered[600] == 500 && covered[601] == 500,
        $"Descendants covered by tracked ancestor tree map to root ({covered.Count})");
    Require(!covered.ContainsKey(500) && !covered.ContainsKey(700),
        "Root processes and unrelated apps are preserved");
    Require(!covered.ContainsKey(800), "Cyclic parent chains terminate without self-covering");
}

static void Near(float actual, float expected, string message) =>
    Require(float.IsFinite(actual) && Math.Abs(actual - expected) < 0.0001f,
        $"{message}. Expected {expected}, got {actual}.");

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
