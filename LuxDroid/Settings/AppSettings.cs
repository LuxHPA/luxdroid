using Microsoft.Extensions.Logging;
using LuxDroid.Core;

namespace LuxDroid.Settings;

/// <summary>
/// Where the player gets its audio from: the LuxDSP server, at its web UI and player ports
/// </summary>
/// <param name="Address">The host name or IP address of LuxDSP; empty until the first run sets it</param>
/// <param name="WebPort">The port of the web UI, the API and the live hub</param>
/// <param name="PlayerPort">The port LuxDSP listens on for its players</param>
/// <param name="Password">The administrator password of LuxDSP, with which the app opens its session; empty for a
/// LuxDSP without one</param>
public sealed record SourceSettings(string Address, int WebPort, int PlayerPort, string Password)
{
    /// <summary>
    /// The default port of the web UI of LuxDSP
    /// </summary>
    public const int DEFAULT_WEB_PORT = 8790;

    /// <summary>
    /// The default port of LuxDSP for its players
    /// </summary>
    public const int DEFAULT_PLAYER_PORT = 8791;

    /// <summary>
    /// The source of an app before its first run
    /// </summary>
    public static SourceSettings Default { get; } = new SourceSettings(string.Empty, DEFAULT_WEB_PORT, DEFAULT_PLAYER_PORT, string.Empty);

    /// <summary>
    /// The address is set: the first run is behind
    /// </summary>
    public bool Chosen => !string.IsNullOrEmpty(this.Address);

    /// <summary>
    /// The root of the web UI and of the API of LuxDSP, with an IPv6 address in brackets; null while
    /// no address is set
    /// </summary>
    public Uri? WebAddress
    {
        get
        {
            if (!this.Chosen)
                return null;

            string host = this.Address.Contains(':') ? $"[{this.Address}]" : this.Address;
            return new Uri($"http://{host}:{this.WebPort}/");
        }
    }
}

/// <summary>
/// How DSD reaches a driver that carries it both ways
/// </summary>
public enum DsdMode
{
    /// <summary>
    /// DSD over PCM samples
    /// </summary>
    Dop,

    /// <summary>
    /// DSD as such
    /// </summary>
    Native,
}

/// <summary>
/// The output and the driver the player plays on, with how it switches rates and DSD
/// </summary>
/// <param name="OutputId">The output chosen, also while it is not connected: a USB DAC, or
/// <see cref="ANDROID_OUTPUT"/>; null for the automatic mode, where the player takes the one of
/// <see cref="AutomaticOutput"/></param>
/// <param name="DriverId">The driver of the output chosen; null until one is chosen</param>
/// <param name="DsdMode">How DSD reaches a driver that carries both DoP and native DSD</param>
/// <param name="RateDelayMs">Pause, in milliseconds, before playing after a change of sample rate</param>
/// <param name="DsdDelayMs">Pause, in milliseconds, before playing after a switch between PCM and DSD</param>
/// <param name="MaxRate">The highest PCM rate the player declares, the server resampling above it; null for no
/// limit</param>
/// <param name="WarmUpMs">Milliseconds of silence a USB stream plays before the audio, while the DAC locks on
/// it</param>
public sealed record OutputSettings(
    string? OutputId, string? DriverId, DsdMode DsdMode, int RateDelayMs, int DsdDelayMs, int? MaxRate, int WarmUpMs)
{
    /// <summary>
    /// The output where Android plays media, whatever device that is: the drivers of Android play there
    /// and follow it
    /// </summary>
    public const string ANDROID_OUTPUT = PhoneOutputs.ANDROID_OUTPUT;

    /// <summary>
    /// Nothing chosen, no delays, no limit
    /// </summary>
    public static OutputSettings Default { get; } = new OutputSettings(null, null, DsdMode.Dop, 0, 0, null, 0);

    /// <summary>
    /// The limits of the sample rate the settings offer
    /// </summary>
    public static IReadOnlyList<int> MaxRates { get; } = [44_100, 48_000, 88_200, 96_000, 176_400, 192_000, 384_000];

    /// <summary>
    /// The warm-up times of a DAC the settings offer, in milliseconds
    /// </summary>
    public static IReadOnlyList<int> WarmUpsMs { get; } = [0, 100, 200, 300, 400, 500, 1000, 1500, 2500];

    /// <summary>
    /// The delays on a change of sample rate or between PCM and DSD the settings offer, in milliseconds
    /// </summary>
    public static IReadOnlyList<int> DelaysMs { get; } = [0, 50, 100, 200, 300, 500, 1000, 2000];
}

/// <summary>
/// The volume keys and who sets the volume
/// </summary>
/// <param name="AlignVolume">The volume steps align to the volume of the music server</param>
/// <param name="Steps">The steps of the volume keys above the minimum, when the player sets the volume: one of
/// <see cref="StepCounts"/></param>
/// <param name="MinVolume">The neutral volume of step 0, 0 to 100, on the scale of the output: the range of the DAC,
/// or -60 dB to 0 dB in software</param>
/// <param name="MaxVolume">The neutral volume of the top step, 0 to 100</param>
/// <param name="HardwareVolume">The player sets the volume with the control of the DAC, where it has one, rather
/// than on the samples</param>
/// <param name="PlaySilence">While a USB DAC plays, a silent track on the speaker keeps the volume keys on the
/// player, also with the screen off</param>
/// <param name="VolumeFix">While a USB DAC plays, each change of the music volume of Android moves the player one
/// step, for the phones that keep the volume keys from the player with the screen off</param>
public sealed record VolumeSettings(
    bool AlignVolume, int Steps, int MinVolume, int MaxVolume, bool HardwareVolume, bool PlaySilence, bool VolumeFix)
{
    /// <summary>
    /// 15 steps over the whole scale on the control of the DAC, silence on Android audio; the volume fix from
    /// Android 12 on Xiaomi and Poco phones, whose volume keys skip the player
    /// </summary>
    public static VolumeSettings Default { get; } = new VolumeSettings(false, 15, 0, 100, true, true,
        OperatingSystem.IsAndroidVersionAtLeast(31) && (Android.OS.Build.Brand?.ToLowerInvariant() == "xiaomi" || Android.OS.Build.Brand?.ToLowerInvariant() == "poco"));

    /// <summary>
    /// The steps the settings offer
    /// </summary>
    public static IReadOnlyList<int> StepCounts { get; } = [15, 30, 60, 100];
}

/// <summary>
/// How the USB driver of LuxDroid streams
/// </summary>
/// <param name="Buffer">Audio queued ahead of the DAC</param>
/// <param name="BusSpeed">The bus speed of a DAC whose speed Android does not report</param>
/// <param name="Packets">How the queue is cut into transfers</param>
/// <param name="ReleaseBandwidth">The DAC frees the bus bandwidth when the stream stops</param>
public sealed record UsbSettings(UsbBuffer Buffer, UsbBusSpeed BusSpeed, UsbPackets Packets, bool ReleaseBandwidth)
{
    /// <summary>
    /// 200 ms in transfers of 4 ms, the bus speed of the descriptors, the bandwidth released
    /// </summary>
    public static UsbSettings Default { get; } = new UsbSettings(new UsbBuffer(UsbBufferUnit.Ms, 200), UsbBusSpeed.Automatic, UsbPackets.Default, true);

    /// <summary>
    /// The USB buffers the settings offer
    /// </summary>
    public static IReadOnlyList<UsbBuffer> Buffers { get; } =
    [
        new UsbBuffer(UsbBufferUnit.Ms, 100), new UsbBuffer(UsbBufferUnit.Ms, 200), new UsbBuffer(UsbBufferUnit.Ms, 400),
        new UsbBuffer(UsbBufferUnit.Ms, 600), new UsbBuffer(UsbBufferUnit.Frames, 1024), new UsbBuffer(UsbBufferUnit.Frames, 2048),
        new UsbBuffer(UsbBufferUnit.Frames, 4096), new UsbBuffer(UsbBufferUnit.Frames, 8192), new UsbBuffer(UsbBufferUnit.Frames, 16384),
        new UsbBuffer(UsbBufferUnit.Frames, 32768),
    ];
}

/// <summary>
/// What a call, or another transient loss of the audio focus, does to the music server
/// </summary>
public enum OnCall
{
    /// <summary>
    /// The music server pauses and resumes when the call ends
    /// </summary>
    PauseAndResume,

    /// <summary>
    /// The music server pauses and stays paused
    /// </summary>
    Pause,

    /// <summary>
    /// The music server keeps playing
    /// </summary>
    KeepPlaying,
}

/// <summary>
/// What another app that takes the audio focus does to the music server
/// </summary>
public enum OnOtherApp
{
    /// <summary>
    /// The music server pauses
    /// </summary>
    Pause,

    /// <summary>
    /// The music server keeps playing
    /// </summary>
    KeepPlaying,
}

/// <summary>
/// How the player lives with the DAC, the recent apps, the calls and the other apps
/// </summary>
/// <param name="StartOnAttach">The app starts when Android starts it for a DAC just plugged in</param>
/// <param name="StopOnTaskRemoval">Removing the app from the recent apps stops the player</param>
/// <param name="OnCall">What a call does to the music server</param>
/// <param name="OnOtherApp">What another app playing does to the music server</param>
/// <param name="ReleaseOnCall">A call, or another transient loss of the audio focus, releases the USB DAC until
/// it ends</param>
/// <param name="ReleaseOnOtherApp">Another app that takes the audio focus releases the USB DAC until the app is
/// visible again</param>
/// <param name="ReleaseOnHome">The player gives its USB DAC to Android while the app is off the screen</param>
public sealed record BehaviorSettings(
    bool StartOnAttach, bool StopOnTaskRemoval, OnCall OnCall, OnOtherApp OnOtherApp,
    bool ReleaseOnCall, bool ReleaseOnOtherApp, bool ReleaseOnHome)
{
    /// <summary>
    /// Start on attach and stop on removal from the recents, pause on calls and other apps, no
    /// release
    /// </summary>
    public static BehaviorSettings Default { get; } = new BehaviorSettings(true, true, OnCall.PauseAndResume, OnOtherApp.Pause, false, false, false);
}

/// <summary>
/// The output flags the native track of the built-in DAC asks for, by their
/// <c>audio_output_flags_t</c> values
/// </summary>
[Flags]
public enum BuiltInDacFlags : uint
{
    /// <summary>
    /// The flags of the model
    /// </summary>
    None = 0,

    /// <summary>
    /// Direct
    /// </summary>
    Direct = 0x1,

    /// <summary>
    /// Direct PCM
    /// </summary>
    DirectPcm = 0x2000,

    /// <summary>
    /// MQA, on selected LG models
    /// </summary>
    Mqa = 0x400000,
}

/// <summary>
/// The format of the native track of the built-in DAC, by its <c>audio_format_t</c> value; automatic
/// takes the one of the model
/// </summary>
public enum BuiltInDacFormat : uint
{
    /// <summary>
    /// The format of the model
    /// </summary>
    Auto = 0x0,

    /// <summary>
    /// 24-bit packed
    /// </summary>
    Pcm24BitPacked = 0x6,

    /// <summary>
    /// 8.24 fixed point
    /// </summary>
    Pcm8_24Bit = 0x4,

    /// <summary>
    /// 16-bit
    /// </summary>
    Pcm16Bit = 0x1,

    /// <summary>
    /// 32-bit
    /// </summary>
    Pcm32Bit = 0x3,

    /// <summary>
    /// 32-bit float
    /// </summary>
    PcmFloat = 0x5,
}

/// <summary>
/// The buffer of the native track of the built-in DAC: milliseconds when the value is negative,
/// frames otherwise
/// </summary>
public enum BuiltInDacBuffer
{
    /// <summary>
    /// 200 milliseconds
    /// </summary>
    Ms200 = -200,

    /// <summary>
    /// 400 milliseconds
    /// </summary>
    Ms400 = -400,

    /// <summary>
    /// 600 milliseconds
    /// </summary>
    Ms600 = -600,

    /// <summary>
    /// 32768 frames
    /// </summary>
    Frames32768 = 32768,

    /// <summary>
    /// 65536 frames
    /// </summary>
    Frames65536 = 65536,

    /// <summary>
    /// 131072 frames
    /// </summary>
    Frames131072 = 131072,
}

/// <summary>
/// How the built-in DAC of the phone plays
/// </summary>
/// <param name="DriverFlags">The output flags the track asks for; none leaves those of the model</param>
/// <param name="AudioFormat">The format of the track</param>
/// <param name="Buffer">The buffer of the track</param>
/// <param name="NativeDsd">Native DSD on the HiBy and Cayin players that take it</param>
public sealed record BuiltInDacSettings(BuiltInDacFlags DriverFlags, BuiltInDacFormat AudioFormat, BuiltInDacBuffer Buffer, bool NativeDsd)
{
    /// <summary>
    /// The flags and the format of the model, 400 ms, native DSD
    /// </summary>
    public static BuiltInDacSettings Default { get; } = new BuiltInDacSettings(BuiltInDacFlags.None, BuiltInDacFormat.Auto, BuiltInDacBuffer.Ms400, true);

    /// <summary>
    /// The options as the Android drivers of the output library take them
    /// </summary>
    public BuiltInDacOptions Options => new BuiltInDacOptions((uint)this.DriverFlags, (uint)this.AudioFormat, (int)this.Buffer, this.NativeDsd);
}

/// <summary>
/// The theme of the app
/// </summary>
public enum ThemeSetting
{
    /// <summary>
    /// The theme of Android
    /// </summary>
    System,

    /// <summary>
    /// Light
    /// </summary>
    Light,

    /// <summary>
    /// Dark
    /// </summary>
    Dark,
}

/// <summary>
/// The name of the player, its audio buffer, its log and the theme of the app
/// </summary>
/// <param name="PlayerName">The name LuxDSP and the music server show</param>
/// <param name="OutputBufferKb">The decoded audio the player holds before the output, in KB of 1024 bytes</param>
/// <param name="LogLevel">The log level of the player: <see cref="LogLevel.Warning"/>,
/// <see cref="LogLevel.Information"/> or <see cref="LogLevel.Debug"/></param>
/// <param name="Theme">The theme of the app</param>
public sealed record AdvancedSettings(string PlayerName, long OutputBufferKb, LogLevel LogLevel, ThemeSetting Theme)
{
    /// <summary>
    /// The buffers are in KB of 1024 bytes, as the <c>-b</c> option of LuxPlayer
    /// </summary>
    public const long KB = 1024;

    /// <summary>
    /// The longest name the player takes, in bytes of UTF-8
    /// </summary>
    public const int MAX_NAME_BYTES = 64;

    /// <summary>
    /// The audio buffer of the player when the settings set none: 4 MB
    /// </summary>
    public const long DEFAULT_OUTPUT_BUFFER_KB = 4 * KB;

    /// <summary>
    /// The audio buffers the settings offer, in MB of 1024 KB
    /// </summary>
    public static IReadOnlyList<long> OutputBuffersMb { get; } = [1, 2, 4, 8, 16, 32, 64];

    /// <summary>
    /// The log levels the settings offer
    /// </summary>
    public static IReadOnlyList<LogLevel> LogLevels { get; } = [LogLevel.Warning, LogLevel.Information, LogLevel.Debug];

    /// <summary>
    /// The phone model as the name, the default buffer, the info log, the theme of Android
    /// </summary>
    public static AdvancedSettings Default { get; } = new AdvancedSettings(DeviceInfo.Current.Model, DEFAULT_OUTPUT_BUFFER_KB, LogLevel.Information, ThemeSetting.System);
}
