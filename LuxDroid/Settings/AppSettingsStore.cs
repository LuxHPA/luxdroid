// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using System.Globalization;

namespace LuxDroid.Settings;

/// <summary>
/// The settings of the app as the user saved them, one section per page of the settings, kept in the
/// preferences of the app. Each section is saved on its own; <see cref="Changed"/> follows every save.
/// </summary>
public sealed class AppSettingsStore
{
    #region Constants

    /// <summary>
    /// The driver of the USB DACs of LuxDroid; the others are drivers of Android
    /// </summary>
    public const string USB_DRIVER_ID = "usb";

    /// <summary>
    /// The web port that goes into <see cref="Keys.SERVER_URL"/> with a host in <see cref="Keys.SERVER_ADDRESS"/> and no
    /// port in <see cref="Keys.SERVER_WEB_PORT"/>
    /// </summary>
    private const int OLD_WEB_PORT = 8790;

    #endregion

    #region Class fields

    /// <summary>
    /// The preferences of the app, where the settings are kept
    /// </summary>
    private readonly IPreferences _preferences;

    #endregion

    #region Constructor

    /// <summary>
    /// Reads the saved settings; a value never saved takes its default. A host and a web port of LuxDSP kept apart
    /// become the address of LuxDSP, unless one is saved, and are deleted, as the player port and the password of LuxDSP
    /// </summary>
    /// <param name="preferences">The preferences of the app</param>
    public AppSettingsStore(IPreferences preferences)
    {
        string host = preferences.Get(Keys.SERVER_ADDRESS, string.Empty);

        this._preferences = preferences;
        if (!string.IsNullOrEmpty(host) && !preferences.ContainsKey(Keys.SERVER_URL))
        {
            // An IPv6 address goes in brackets in the URL
            host = host.Contains(':') ? $"[{host}]" : host;
            preferences.Set(Keys.SERVER_URL, $"http://{host}:{preferences.Get(Keys.SERVER_WEB_PORT, OLD_WEB_PORT)}/");
        }
        preferences.Remove(Keys.SERVER_ADDRESS);
        preferences.Remove(Keys.SERVER_WEB_PORT);
        preferences.Remove(Keys.SERVER_PLAYER_PORT);
        preferences.Remove(Keys.LUXDSP_PASSWORD);
        this.Source = ReadSource(preferences);
        this.Output = ReadOutput(preferences);
        this.Volume = ReadVolume(preferences);
        this.Usb = ReadUsb(preferences);
        this.Behavior = ReadBehavior(preferences);
        this.BuiltInDac = ReadBuiltInDac(preferences);
        this.Advanced = ReadAdvanced(preferences);
        this.Remote = ReadRemote(preferences);
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised after each save, on the thread that saved
    /// </summary>
    public event Action? Changed;

    #endregion

    #region Public methods

    /// <summary>
    /// Saves the source
    /// </summary>
    /// <param name="value">The source</param>
    public void Save(SourceSettings value)
    {
        this._preferences.Set(Keys.SERVER_URL, value.Server?.AbsoluteUri ?? string.Empty);
        this._preferences.Set(Keys.ANY_CERTIFICATE, value.AnyCertificate);
        this.Source = value;
        this.Changed?.Invoke();
    }

    /// <summary>
    /// Saves the output
    /// </summary>
    /// <param name="value">The output</param>
    public void Save(OutputSettings value)
    {
        this._preferences.Set(Keys.OUTPUT, value.OutputId);
        this._preferences.Set(Keys.DRIVER, value.DriverId);
        this._preferences.Set(Keys.DSD_MODE, value.DsdMode.ToString());
        this._preferences.Set(Keys.RATE_DELAY_MS, value.RateDelayMs);
        this._preferences.Set(Keys.DSD_DELAY_MS, value.DsdDelayMs);
        this._preferences.Set(Keys.MAX_RATE, value.MaxRate ?? 0);
        this._preferences.Set(Keys.WARM_UP_MS, value.WarmUpMs);
        this._preferences.Set(Keys.IDLE_SECONDS, value.IdleSeconds);
        this.Output = value;
        this.Changed?.Invoke();
    }

    /// <summary>
    /// Saves the volume
    /// </summary>
    /// <param name="value">The volume</param>
    public void Save(VolumeSettings value)
    {
        this._preferences.Set(Keys.ALIGN_VOLUME, value.AlignVolume);
        this._preferences.Set(Keys.VOLUME_STEPS, value.Steps);
        this._preferences.Set(Keys.VOLUME_MIN, value.MinVolume);
        this._preferences.Set(Keys.VOLUME_MAX, value.MaxVolume);
        this._preferences.Set(Keys.HARDWARE_VOLUME, value.HardwareVolume);
        this._preferences.Set(Keys.PLAY_SILENCE, value.PlaySilence);
        this._preferences.Set(Keys.VOLUME_FIX, value.VolumeFix);
        this.Volume = value;
        this.Changed?.Invoke();
    }

    /// <summary>
    /// Saves the USB driver
    /// </summary>
    /// <param name="value">The USB driver</param>
    public void Save(UsbSettings value)
    {
        this._preferences.Set(Keys.USB_BUFFER, BufferKey(value.Buffer));
        this._preferences.Set(Keys.USB_BUS_SPEED, value.BusSpeed.ToString());
        this._preferences.Set(Keys.USB_PACKETS, value.Packets.ToString());
        this._preferences.Set(Keys.USB_RELEASE_BANDWIDTH, value.ReleaseBandwidth);
        this.Usb = value;
        this.Changed?.Invoke();
    }

    /// <summary>
    /// Saves the behavior
    /// </summary>
    /// <param name="value">The behavior</param>
    public void Save(BehaviorSettings value)
    {
        this._preferences.Set(Keys.START_ON_ATTACH, value.StartOnAttach);
        this._preferences.Set(Keys.STOP_ON_TASK_REMOVAL, value.StopOnTaskRemoval);
        this._preferences.Set(Keys.ON_CALL, value.OnCall.ToString());
        this._preferences.Set(Keys.ON_OTHER_APP, value.OnOtherApp.ToString());
        this._preferences.Set(Keys.RELEASE_ON_CALL, value.ReleaseOnCall);
        this._preferences.Set(Keys.RELEASE_ON_OTHER_APP, value.ReleaseOnOtherApp);
        this._preferences.Set(Keys.RELEASE_ON_HOME, value.ReleaseOnHome);
        this.Behavior = value;
        this.Changed?.Invoke();
    }

    /// <summary>
    /// Saves the built-in DAC
    /// </summary>
    /// <param name="value">The built-in DAC</param>
    public void Save(BuiltInDacSettings value)
    {
        this._preferences.Set(Keys.DAC_FLAGS, (long)value.DriverFlags);
        this._preferences.Set(Keys.DAC_FORMAT, value.AudioFormat.ToString());
        this._preferences.Set(Keys.DAC_BUFFER, value.Buffer.ToString());
        this._preferences.Set(Keys.DAC_NATIVE_DSD, value.NativeDsd);
        this.BuiltInDac = value;
        this.Changed?.Invoke();
    }

    /// <summary>
    /// Saves name, buffer and theme
    /// </summary>
    /// <param name="value">The advanced settings</param>
    public void Save(AdvancedSettings value)
    {
        this._preferences.Set(Keys.PLAYER_NAME, value.PlayerName);
        this._preferences.Set(Keys.OUTPUT_BUFFER_KB, value.OutputBufferKb);
        this._preferences.Set(Keys.THEME, value.Theme.ToString());
        this.Advanced = value;
        this.Changed?.Invoke();
    }

    /// <summary>
    /// Saves the player the app controls
    /// </summary>
    /// <param name="value">The player the app controls</param>
    public void Save(RemoteSettings value)
    {
        this._preferences.Set(Keys.REMOTE_PLAYER, value.PlayerId);
        this._preferences.Set(Keys.REMOTE_PLAYER_NAME, value.PlayerName);
        this.Remote = value;
        this.Changed?.Invoke();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Reads the saved source
    /// </summary>
    /// <param name="preferences">The preferences of the app</param>
    /// <returns>The source</returns>
    private static SourceSettings ReadSource(IPreferences preferences)
    {
        string server = preferences.Get(Keys.SERVER_URL, string.Empty);
        return string.IsNullOrEmpty(server)
            ? SourceSettings.Default
            : new SourceSettings(new Uri(server), preferences.Get(Keys.ANY_CERTIFICATE, false));
    }

    /// <summary>
    /// Reads the saved output and driver
    /// </summary>
    /// <param name="preferences">The preferences of the app</param>
    /// <returns>The output</returns>
    private static OutputSettings ReadOutput(IPreferences preferences)
    {
        OutputSettings output = OutputSettings.Default;
        int maxRate = preferences.Get(Keys.MAX_RATE, 0);

        return new OutputSettings(
            preferences.Get<string?>(Keys.OUTPUT, output.OutputId),
            preferences.Get<string?>(Keys.DRIVER, output.DriverId),
            Enum.Parse<DsdMode>(preferences.Get(Keys.DSD_MODE, output.DsdMode.ToString())),
            preferences.Get(Keys.RATE_DELAY_MS, output.RateDelayMs),
            preferences.Get(Keys.DSD_DELAY_MS, output.DsdDelayMs),
            maxRate > 0 ? maxRate : null,
            preferences.Get(Keys.WARM_UP_MS, output.WarmUpMs),
            preferences.Get(Keys.IDLE_SECONDS, output.IdleSeconds));
    }

    /// <summary>
    /// Reads the saved volume
    /// </summary>
    /// <param name="preferences">The preferences of the app</param>
    /// <returns>The volume</returns>
    private static VolumeSettings ReadVolume(IPreferences preferences)
    {
        VolumeSettings volume = VolumeSettings.Default;

        return new VolumeSettings(
            preferences.Get(Keys.ALIGN_VOLUME, volume.AlignVolume),
            preferences.Get(Keys.VOLUME_STEPS, volume.Steps),
            preferences.Get(Keys.VOLUME_MIN, volume.MinVolume),
            preferences.Get(Keys.VOLUME_MAX, volume.MaxVolume),
            preferences.Get(Keys.HARDWARE_VOLUME, volume.HardwareVolume),
            preferences.Get(Keys.PLAY_SILENCE, volume.PlaySilence),
            preferences.Get(Keys.VOLUME_FIX, volume.VolumeFix));
    }

    /// <summary>
    /// Reads the saved USB driver
    /// </summary>
    /// <param name="preferences">The preferences of the app</param>
    /// <returns>The USB driver</returns>
    private static UsbSettings ReadUsb(IPreferences preferences)
    {
        UsbSettings usb = UsbSettings.Default;
        string? buffer = preferences.Get<string?>(Keys.USB_BUFFER, null);

        return new UsbSettings(
            UsbSettings.Buffers.FirstOrDefault(option => BufferKey(option) == buffer, usb.Buffer),
            Enum.Parse<UsbBusSpeed>(preferences.Get(Keys.USB_BUS_SPEED, usb.BusSpeed.ToString())),
            Enum.Parse<UsbPackets>(preferences.Get(Keys.USB_PACKETS, usb.Packets.ToString())),
            preferences.Get(Keys.USB_RELEASE_BANDWIDTH, usb.ReleaseBandwidth));
    }

    /// <summary>
    /// Reads the saved behavior
    /// </summary>
    /// <param name="preferences">The preferences of the app</param>
    /// <returns>The behavior</returns>
    private static BehaviorSettings ReadBehavior(IPreferences preferences)
    {
        BehaviorSettings behavior = BehaviorSettings.Default;

        return new BehaviorSettings(
            preferences.Get(Keys.START_ON_ATTACH, behavior.StartOnAttach),
            preferences.Get(Keys.STOP_ON_TASK_REMOVAL, behavior.StopOnTaskRemoval),
            Enum.Parse<OnCall>(preferences.Get(Keys.ON_CALL, behavior.OnCall.ToString())),
            Enum.Parse<OnOtherApp>(preferences.Get(Keys.ON_OTHER_APP, behavior.OnOtherApp.ToString())),
            preferences.Get(Keys.RELEASE_ON_CALL, behavior.ReleaseOnCall),
            preferences.Get(Keys.RELEASE_ON_OTHER_APP, behavior.ReleaseOnOtherApp),
            preferences.Get(Keys.RELEASE_ON_HOME, behavior.ReleaseOnHome));
    }

    /// <summary>
    /// Reads the saved built-in DAC
    /// </summary>
    /// <param name="preferences">The preferences of the app</param>
    /// <returns>The built-in DAC</returns>
    private static BuiltInDacSettings ReadBuiltInDac(IPreferences preferences)
    {
        BuiltInDacSettings dac = BuiltInDacSettings.Default;

        return new BuiltInDacSettings(
            (BuiltInDacFlags)preferences.Get(Keys.DAC_FLAGS, (long)dac.DriverFlags),
            Enum.Parse<BuiltInDacFormat>(preferences.Get(Keys.DAC_FORMAT, dac.AudioFormat.ToString())),
            Enum.Parse<BuiltInDacBuffer>(preferences.Get(Keys.DAC_BUFFER, dac.Buffer.ToString())),
            preferences.Get(Keys.DAC_NATIVE_DSD, dac.NativeDsd));
    }

    /// <summary>
    /// Reads the saved name, buffer and theme
    /// </summary>
    /// <param name="preferences">The preferences of the app</param>
    /// <returns>The advanced settings</returns>
    private static AdvancedSettings ReadAdvanced(IPreferences preferences)
    {
        AdvancedSettings advanced = AdvancedSettings.Default;

        return new AdvancedSettings(
            preferences.Get(Keys.PLAYER_NAME, advanced.PlayerName),
            preferences.Get(Keys.OUTPUT_BUFFER_KB, advanced.OutputBufferKb),
            Enum.Parse<ThemeSetting>(preferences.Get(Keys.THEME, advanced.Theme.ToString())));
    }

    /// <summary>
    /// Reads the saved player the app controls
    /// </summary>
    /// <param name="preferences">The preferences of the app</param>
    /// <returns>The player the app controls</returns>
    private static RemoteSettings ReadRemote(IPreferences preferences)
    {
        string? playerId = preferences.Get<string?>(Keys.REMOTE_PLAYER, null);
        return playerId is null ? RemoteSettings.Default : new RemoteSettings(playerId, preferences.Get(Keys.REMOTE_PLAYER_NAME, playerId));
    }

    /// <summary>
    /// How a USB buffer is kept in the preferences, as <c>200ms</c> or <c>1024frames</c>
    /// </summary>
    /// <param name="buffer">The buffer</param>
    /// <returns>Its key</returns>
    private static string BufferKey(UsbBuffer buffer)
    {
        return buffer.Value.ToString(CultureInfo.InvariantCulture) + (buffer.Unit == UsbBufferUnit.Ms ? "ms" : "frames");
    }

    #endregion

    #region Properties

    /// <summary>
    /// Where the player gets its audio from
    /// </summary>
    public SourceSettings Source { get; private set; }

    /// <summary>
    /// The output and the driver
    /// </summary>
    public OutputSettings Output { get; private set; }

    /// <summary>
    /// The volume
    /// </summary>
    public VolumeSettings Volume { get; private set; }

    /// <summary>
    /// The USB driver
    /// </summary>
    public UsbSettings Usb { get; private set; }

    /// <summary>
    /// The behavior with the DAC, the calls and the other apps
    /// </summary>
    public BehaviorSettings Behavior { get; private set; }

    /// <summary>
    /// The built-in DAC
    /// </summary>
    public BuiltInDacSettings BuiltInDac { get; private set; }

    /// <summary>
    /// Name, buffer, log and theme
    /// </summary>
    public AdvancedSettings Advanced { get; private set; }

    /// <summary>
    /// The LuxDSP player the app controls while the user stopped the player of the phone
    /// </summary>
    public RemoteSettings Remote { get; private set; }

    /// <summary>
    /// The options of the USB driver: the USB page with the warm-up of the output page
    /// </summary>
    public UsbOptions UsbOptions => new UsbOptions(this.Usb.Buffer, this.Usb.Packets, this.Usb.BusSpeed, this.Usb.ReleaseBandwidth, (uint)this.Output.WarmUpMs);

    #endregion

    #region Nested classes

    /// <summary>
    /// The names of the preferences
    /// </summary>
    private static class Keys
    {
        /// <summary>
        /// The address of LuxDSP
        /// </summary>
        public const string SERVER_URL = "serverUrl";

        /// <summary>
        /// Any certificate of LuxDSP is accepted over HTTPS
        /// </summary>
        public const string ANY_CERTIFICATE = "anyCertificate";

        /// <summary>
        /// The host of LuxDSP: read only to convert it into <see cref="SERVER_URL"/>, then deleted
        /// </summary>
        public const string SERVER_ADDRESS = "serverAddress";

        /// <summary>
        /// The web port of LuxDSP: read only to convert it into <see cref="SERVER_URL"/> with
        /// <see cref="SERVER_ADDRESS"/>, then deleted
        /// </summary>
        public const string SERVER_WEB_PORT = "serverWebPort";

        /// <summary>
        /// The player port of LuxDSP: never read, deleted at start
        /// </summary>
        public const string SERVER_PLAYER_PORT = "serverPlayerPort";

        /// <summary>
        /// The password of LuxDSP: never read, deleted at start
        /// </summary>
        public const string LUXDSP_PASSWORD = "luxdspPassword";

        /// <summary>
        /// The output chosen
        /// </summary>
        public const string OUTPUT = "output";

        /// <summary>
        /// The driver chosen
        /// </summary>
        public const string DRIVER = "driver";

        /// <summary>
        /// How DSD reaches a driver that carries it both ways
        /// </summary>
        public const string DSD_MODE = "dsdMode";

        /// <summary>
        /// The pause after a change of sample rate
        /// </summary>
        public const string RATE_DELAY_MS = "rateDelayMs";

        /// <summary>
        /// The pause after a switch between PCM and DSD
        /// </summary>
        public const string DSD_DELAY_MS = "dsdDelayMs";

        /// <summary>
        /// The highest PCM rate, 0 for no limit
        /// </summary>
        public const string MAX_RATE = "maxRate";

        /// <summary>
        /// The warm-up of a USB DAC
        /// </summary>
        public const string WARM_UP_MS = "warmUpMs";

        /// <summary>
        /// The idle seconds before the output closes
        /// </summary>
        public const string IDLE_SECONDS = "idleSeconds";

        /// <summary>
        /// Whether the steps align to the volume of the music server
        /// </summary>
        public const string ALIGN_VOLUME = "alignVolume";

        /// <summary>
        /// The steps of the volume keys
        /// </summary>
        public const string VOLUME_STEPS = "volumeSteps";

        /// <summary>
        /// The neutral volume of the lowest step
        /// </summary>
        public const string VOLUME_MIN = "volumeMin";

        /// <summary>
        /// The neutral volume of the top step
        /// </summary>
        public const string VOLUME_MAX = "volumeMax";

        /// <summary>
        /// Whether the DAC sets the volume
        /// </summary>
        public const string HARDWARE_VOLUME = "hardwareVolume";

        /// <summary>
        /// Whether the silent track plays
        /// </summary>
        public const string PLAY_SILENCE = "playSilence";

        /// <summary>
        /// Whether the volume fix runs
        /// </summary>
        public const string VOLUME_FIX = "volumeFix";

        /// <summary>
        /// The USB buffer, as <see cref="BufferKey"/> writes it
        /// </summary>
        public const string USB_BUFFER = "usbBuffer";

        /// <summary>
        /// The bus speed of a DAC that reports none
        /// </summary>
        public const string USB_BUS_SPEED = "usbBusSpeed";

        /// <summary>
        /// How the USB queue is cut into transfers
        /// </summary>
        public const string USB_PACKETS = "usbPackets";

        /// <summary>
        /// Whether the DAC frees the bus bandwidth when the stream stops
        /// </summary>
        public const string USB_RELEASE_BANDWIDTH = "usbReleaseBandwidth";

        /// <summary>
        /// Whether the app starts for a DAC plugged in
        /// </summary>
        public const string START_ON_ATTACH = "startOnAttach";

        /// <summary>
        /// Whether removing the app from the recent apps stops the player
        /// </summary>
        public const string STOP_ON_TASK_REMOVAL = "stopOnTaskRemoval";

        /// <summary>
        /// What a call does to the music server
        /// </summary>
        public const string ON_CALL = "onCall";

        /// <summary>
        /// What another app does to the music server
        /// </summary>
        public const string ON_OTHER_APP = "onOtherApp";

        /// <summary>
        /// Whether a call releases the USB DAC
        /// </summary>
        public const string RELEASE_ON_CALL = "releaseOnCall";

        /// <summary>
        /// Whether another app releases the USB DAC
        /// </summary>
        public const string RELEASE_ON_OTHER_APP = "releaseOnOtherApp";

        /// <summary>
        /// Whether Home releases the USB DAC
        /// </summary>
        public const string RELEASE_ON_HOME = "releaseOnHome";

        /// <summary>
        /// The output flags of the built-in DAC
        /// </summary>
        public const string DAC_FLAGS = "builtInDacFlags";

        /// <summary>
        /// The format of the built-in DAC
        /// </summary>
        public const string DAC_FORMAT = "builtInDacFormat";

        /// <summary>
        /// The buffer of the built-in DAC
        /// </summary>
        public const string DAC_BUFFER = "builtInDacBuffer";

        /// <summary>
        /// Whether the built-in DAC takes native DSD
        /// </summary>
        public const string DAC_NATIVE_DSD = "builtInDacNativeDsd";

        /// <summary>
        /// The name of the player
        /// </summary>
        public const string PLAYER_NAME = "playerName";

        /// <summary>
        /// The audio buffer of the player, in KB
        /// </summary>
        public const string OUTPUT_BUFFER_KB = "outputBufferKb";

        /// <summary>
        /// The theme of the app
        /// </summary>
        public const string THEME = "theme";

        /// <summary>
        /// The id of the LuxDSP player the app controls
        /// </summary>
        public const string REMOTE_PLAYER = "remotePlayer";

        /// <summary>
        /// The name of the LuxDSP player the app controls
        /// </summary>
        public const string REMOTE_PLAYER_NAME = "remotePlayerName";
    }

    #endregion
}
