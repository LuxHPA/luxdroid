// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.App;
using Android.Content;
using Android.Hardware.Usb;
using Android.Media;
using Android.OS;
using Android.Runtime;
using Java.Interop;
using Microsoft.Extensions.Logging;
using LuxHPA.Output;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AndroidSettings = Android.Provider.Settings;
using Encoding = Android.Media.Encoding;

namespace LuxDroid.Platform;

/// <summary>
/// The Android APIs of the output library: the <see cref="AndroidCallbacks"/> table on the classes of the .NET for
/// Android bindings, registered once with <see cref="AndroidNative.Init"/>. The library calls them from its service
/// threads; each one answers with values or JSON in the shapes of <c>src/android/platform.rs</c> of luxoutput.
/// </summary>
public sealed unsafe class OutputCallbacks
{
    #region Constants

    /// <summary>
    /// The broadcast that carries the answer of the user to a USB permission request
    /// </summary>
    private const string ACTION_USB_PERMISSION = "io.github.luxhpa.luxdroid.core.USB_PERMISSION";

    #endregion

    #region Static fields

    /// <summary>
    /// The attributes of every stream of the library, and of the media session of the player
    /// </summary>
    internal static readonly AudioAttributes Media = new AudioAttributes.Builder()
        .SetUsage(AudioUsageKind.Media)!
        .SetContentType(AudioContentType.Music)!
        .Build()!;

    #endregion

    #region Class fields

    /// <summary>
    /// The context of the application
    /// </summary>
    private readonly Context _context;

    /// <summary>
    /// The audio manager
    /// </summary>
    private readonly AudioManager _audioManager;

    /// <summary>
    /// The USB manager; null when Android gives none
    /// </summary>
    private readonly UsbManager? _usbManager;

    /// <summary>
    /// Whether the app shows on screen
    /// </summary>
    private readonly AppVisibility _visibility;

    /// <summary>
    /// Where the callbacks log
    /// </summary>
    private readonly ILogger<OutputCallbacks> _logger;

    /// <summary>
    /// Open USB connections by usbfs descriptor; the library owns each until it closes it
    /// </summary>
    private readonly Dictionary<int, UsbDeviceConnection> _connections = new Dictionary<int, UsbDeviceConnection>();

    /// <summary>
    /// The callback table, once the library has it
    /// </summary>
    private AndroidCallbacks* _table;

    /// <summary>
    /// The permission of each USB audio device attached, as the last reading found it
    /// </summary>
    private Dictionary<string, bool> _permissions = new Dictionary<string, bool>();

    /// <summary>
    /// The permission of each device as the reading under way finds it; it becomes <see cref="_permissions"/>
    /// </summary>
    private Dictionary<string, bool> _reading = new Dictionary<string, bool>();

    /// <summary>
    /// The handler of the main thread, once started
    /// </summary>
    private Handler? _main;

    /// <summary>
    /// Reads the USB permissions on the main thread, posted as an activity comes to the front
    /// </summary>
    private Java.Lang.Runnable? _permissionCheck;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the callbacks on the context of the application
    /// </summary>
    /// <param name="visibility">Tells when an activity comes to the front, when the USB permissions are read
    /// again</param>
    /// <param name="logger">Receives what the callbacks do with USB devices and their failures</param>
    public OutputCallbacks(AppVisibility visibility, ILogger<OutputCallbacks> logger)
    {
        this._context = Android.App.Application.Context;
        this._audioManager = (AudioManager)this._context.GetSystemService(Context.AudioService)!;
        this._usbManager = (UsbManager?)this._context.GetSystemService(Context.UsbService);
        this._visibility = visibility;
        this._logger = logger;
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised on the main thread when the outputs, their specifications or the output where Android plays media may
    /// have changed outside a call of the application
    /// </summary>
    public event Action? OutputsChanged;

    #endregion

    #region Public methods

    /// <summary>
    /// Starts the Android drivers of the library on these callbacks, with the <c>JavaVM</c> of the process, and follows
    /// the audio and USB devices as they come and go, and the USB permissions as they are answered or an activity comes
    /// to the front. The table and the callbacks stay valid for the life of the process, as the library requires; calls
    /// after the first one have no effect. Main thread.
    /// </summary>
    /// <exception cref="OutputException">The library refused the table</exception>
    public void Start()
    {
        IntentFilter usbEvents;

        if (this._table is not null)
            return;
        this._table = (AndroidCallbacks*)NativeMemory.AllocZeroed((nuint)sizeof(AndroidCallbacks));
        this._table->Context = (void*)GCHandle.ToIntPtr(GCHandle.Alloc(this));
        this._table->JavaVm = (void*)JniEnvironment.Runtime.InvocationPointer;
        this._table->DescribeSystem = &DescribeSystem;
        this._table->DescribeDevices = &DescribeDevices;
        this._table->MinBufferSize = &MinBufferSize;
        this._table->OpenTrack = &OpenTrack;
        this._table->ProbeDirect = &ProbeDirect;
        this._table->SetBitPerfectMixer = &SetBitPerfectMixer;
        this._table->PreferredMixer = &PreferredMixer;
        this._table->ClearMixer = &ClearMixer;
        this._table->RouteProxy = &RouteProxy;
        this._table->AudioRoutes = &AudioRoutes;
        this._table->SystemProperties = &SystemProperties;
        this._table->FrameworkMembers = &FrameworkMembers;
        this._table->Settings = &Settings;
        this._table->RequestUsbPermission = &RequestUsbPermission;
        this._table->OpenUsbDevice = &OpenUsbDevice;
        this._table->CloseUsbDevice = &CloseUsbDevice;
        this._table->OutputsChanged = &OnOutputsChanged;
        AndroidNative.Init(this._table);
        this._main = new Handler(Looper.MainLooper!);
        this._audioManager.RegisterAudioDeviceCallback(new DeviceCallback(this), this._main);
        usbEvents = new IntentFilter();
        usbEvents.AddAction(UsbManager.ActionUsbDeviceAttached);
        usbEvents.AddAction(UsbManager.ActionUsbDeviceDetached);
        usbEvents.AddAction(ACTION_USB_PERMISSION);
        // The receiver takes the USB broadcasts of the system and the permission answer, which the system sends
        // through a PendingIntent of the app: no other app sends to it. The flag exists from Android 13
        this._context.RegisterReceiver(new UsbReceiver(this), usbEvents, OperatingSystem.IsAndroidVersionAtLeast(33) ? ReceiverFlags.NotExported : 0);
        // Before Android 13 the selected route of MediaRouter tells where Android plays media, which changes also with
        // no device coming or going
        if (!OperatingSystem.IsAndroidVersionAtLeast(33))
            ((MediaRouter)this._context.GetSystemService(Context.MediaRouterService)!).AddCallback(MediaRouteType.LiveAudio, new RouteCallback(this));
        this._permissionCheck = new Java.Lang.Runnable(this.CheckPermissions);
        this._visibility.Entered += this.QueuePermissionCheck;
        this.QueuePermissionCheck();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The library reads the devices again, and the outputs may have changed. Main thread
    /// </summary>
    private void DevicesChanged()
    {
        AndroidNative.Init(this._table);
        this.OutputsChanged?.Invoke();
    }

    /// <summary>
    /// Has the USB permissions read once the callbacks of the activity are over. Main thread
    /// </summary>
    private void QueuePermissionCheck()
    {
        this._main!.RemoveCallbacks(this._permissionCheck!);
        this._main.Post(this._permissionCheck!);
    }

    /// <summary>
    /// Reads the USB permissions; the library reads the devices again when one changed. Main thread
    /// </summary>
    private void CheckPermissions()
    {
        if (this.ReadPermissions())
            this.DevicesChanged();
    }

    /// <summary>
    /// Reads the permission of each USB audio device attached. Android tells the answer to a request of the app, but
    /// not the permission it grants from the dialog it shows for a device just attached, which then starts the activity
    /// of the app or brings it to the front: the permissions are read again at each broadcast of USB and each time an
    /// activity is created or comes to the front. A device first seen with the permission counts as changed, since the
    /// library may have read it before the grant. Main thread
    /// </summary>
    /// <returns>True when the permission of a device changed since the last reading</returns>
    private bool ReadPermissions()
    {
        Dictionary<string, bool> previous = this._permissions;
        bool changed = false;

        if (this._usbManager is null)
            return false;
        this._reading.Clear();
        foreach (UsbDevice device in this._usbManager.DeviceList?.Values ?? [])
        {
            if (AudioInterfaces(device) == 0)
                continue;
            bool granted = this._usbManager.HasPermission(device);
            this._reading[device.DeviceName] = granted;
            if (previous.TryGetValue(device.DeviceName, out bool was) ? was == granted : !granted)
                continue;
            changed = true;
            this._logger.LogInformation("USB permission {Change} for {Name}", granted ? "granted" : "revoked", device.DeviceName);
        }
        this._permissions = this._reading;
        this._reading = previous;
        return changed;
    }

    /// <summary>
    /// The audio interfaces of <paramref name="device"/>: the library lists the USB devices that have any
    /// </summary>
    /// <param name="device">The USB device</param>
    /// <returns>The number of its audio interfaces</returns>
    private static int AudioInterfaces(UsbDevice device)
    {
        int interfaces = 0;

        for (int index = 0; index < device.InterfaceCount; index++)
        {
            if (device.GetInterface(index).InterfaceClass == UsbClass.Audio)
                interfaces++;
        }
        return interfaces;
    }

    /// <summary>
    /// The callbacks of the context of the table
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <returns>The callbacks</returns>
    private static OutputCallbacks Of(void* context)
    {
        return (OutputCallbacks)GCHandle.FromIntPtr((nint)context).Target!;
    }

    /// <summary>
    /// Runs the body of a callback with a reply: 0 with the text of <paramref name="body"/>, when it has one, in the
    /// reply; 1 with why it failed, which also goes to the log at debug, since a probe that fails is an answer too.
    /// Every exception ends here, since the library calls the callback from native code
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="reply">Receives the text</param>
    /// <param name="replyContext">The context of <paramref name="reply"/></param>
    /// <param name="body">The body of the callback, with the text of the reply or null for none</param>
    /// <returns>0 on success, 1 on failure</returns>
    private static int Run(void* context, delegate* unmanaged[Cdecl]<void*, byte*, void> reply, void* replyContext, Func<OutputCallbacks, string?> body)
    {
        OutputCallbacks? self = null;
        int status;
        string? text;

        try
        {
            self = Of(context);
            text = body(self);
            status = 0;
        }
        catch (Java.Lang.Throwable exception)
        {
            text = $"{exception.Class?.Name}: {exception.Message}";
            status = 1;
            self?._logger.LogDebug("callback of the output library failed: {Error}", text);
        }
        catch (Exception exception)
        {
            text = exception.Message;
            status = 1;
            self?._logger.LogDebug("callback of the output library failed: {Type}: {Error}", exception.GetType().Name, text);
        }
        if (text is not null)
        {
            byte[] bytes = new byte[System.Text.Encoding.UTF8.GetByteCount(text) + 1];
            System.Text.Encoding.UTF8.GetBytes(text, bytes);
            fixed (byte* pointer = bytes)
                reply(replyContext, pointer);
        }
        return status;
    }

    /// <summary>
    /// The value of <paramref name="read"/>, or null when the member is missing on this framework; the reason goes to
    /// the log
    /// </summary>
    /// <param name="read">Reads the value by reflection</param>
    /// <returns>The value, or null</returns>
    private int? OrNull(Func<int> read)
    {
        try
        {
            return read();
        }
        catch (Java.Lang.ReflectiveOperationException exception)
        {
            this._logger.LogWarning("reflection failed: {Exception}", exception.Message);
            return null;
        }
    }

    /// <summary>
    /// The output device <paramref name="id"/>, while it is present
    /// </summary>
    /// <param name="id">The id of the device</param>
    /// <returns>The device, or null</returns>
    private AudioDeviceInfo? OutputDevice(int id)
    {
        foreach (AudioDeviceInfo device in this._audioManager.GetDevices(GetDevicesTargets.Outputs)!)
        {
            if (device.Id == id)
                return device;
        }
        return null;
    }

    /// <summary>
    /// Vendor and product id of a USB device, as <c>vvvv:pppp</c>
    /// </summary>
    /// <param name="device">The device</param>
    /// <returns>The ids</returns>
    private static string UsbId(UsbDevice device)
    {
        return $"{device.VendorId:x4}:{device.ProductId:x4}";
    }

    /// <summary>
    /// The USB device <paramref name="name"/>
    /// </summary>
    /// <param name="name">The name of the device</param>
    /// <returns>The device</returns>
    /// <exception cref="InvalidOperationException">The phone has no USB host support</exception>
    /// <exception cref="ArgumentException">No USB device has the name</exception>
    private UsbDevice UsbDeviceOf(string name)
    {
        UsbManager manager = this._usbManager ?? throw new InvalidOperationException("no USB host support");
        IDictionary<string, UsbDevice>? devices = manager.DeviceList;
        if (devices is not null && devices.TryGetValue(name, out UsbDevice? device))
            return device;
        throw new ArgumentException($"no USB device {name}");
    }

    /// <summary>
    /// The Android version, the device and the audio properties of the system, as JSON
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="reply">Receives the text of the answer</param>
    /// <param name="replyContext">The context of <paramref name="reply"/></param>
    /// <returns>0 on success, 1 on failure</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int DescribeSystem(void* context, delegate* unmanaged[Cdecl]<void*, byte*, void> reply, void* replyContext)
    {
        return Run(context, reply, replyContext, static self => AudioJson.Json(writer =>
        {
            writer.WriteStartObject();
            writer.WriteNumber("sdkInt", (int)Build.VERSION.SdkInt);
            writer.WriteString("release", Build.VERSION.Release);
            writer.WriteString("manufacturer", Build.Manufacturer);
            writer.WriteString("brand", Build.Brand);
            writer.WriteString("model", Build.Model);
            writer.WriteString("device", Build.Device);
            writer.WriteString("fingerprint", Build.Fingerprint);
            writer.WriteString("outputSampleRate", self._audioManager.GetProperty(AudioManager.PropertyOutputSampleRate));
            writer.WriteString("outputFramesPerBuffer", self._audioManager.GetProperty(AudioManager.PropertyOutputFramesPerBuffer));
            writer.WriteNumber("nativeOutputSampleRate", AudioTrack.GetNativeOutputSampleRate(Android.Media.Stream.Music));
            writer.WriteNumber("musicVolume", self._audioManager.GetStreamVolume(Android.Media.Stream.Music));
            writer.WriteNumber("musicVolumeMax", self._audioManager.GetStreamMaxVolume(Android.Media.Stream.Music));
            if (OperatingSystem.IsAndroidVersionAtLeast(33))
            {
                writer.WriteStartArray("directProfiles");
                foreach (AudioProfile profile in self._audioManager.GetDirectProfilesForAttributes(Media))
                    AudioJson.WriteProfile(writer, profile);
                writer.WriteEndArray();
            }
            else
            {
                writer.WriteNull("directProfiles");
            }
            writer.WriteEndObject();
        }));
    }

    /// <summary>
    /// The audio outputs of Android and the USB audio devices, with their specifications, as JSON
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="reply">Receives the text of the answer</param>
    /// <param name="replyContext">The context of <paramref name="reply"/></param>
    /// <returns>0 on success, 1 on failure</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int DescribeDevices(void* context, delegate* unmanaged[Cdecl]<void*, byte*, void> reply, void* replyContext)
    {
        return Run(context, reply, replyContext, static self => AudioJson.Json(writer =>
        {
            writer.WriteStartObject();
            writer.WriteStartArray("android");
            foreach (AudioDeviceInfo device in self._audioManager.GetDevices(GetDevicesTargets.Outputs)!)
                AudioJson.WriteAndroidDevice(writer, device, self._audioManager);
            writer.WriteEndArray();
            writer.WriteStartArray("usb");
            foreach (UsbDevice device in self._usbManager?.DeviceList?.Values ?? [])
            {
                int interfaces = AudioInterfaces(device);
                if (interfaces > 0)
                    AudioJson.WriteUsbDevice(writer, device, interfaces, self._usbManager!);
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }));
    }

    /// <summary>
    /// The minimum buffer size of a track, as <c>AudioTrack.getMinBufferSize</c> gives it
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="rate">The sample rate</param>
    /// <param name="channelMask">The channel mask</param>
    /// <param name="encoding">The encoding</param>
    /// <returns>The size in bytes, or -1 on failure</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int MinBufferSize(void* context, uint rate, int channelMask, int encoding)
    {
        try
        {
            return AudioTrack.GetMinBufferSize((int)rate, (ChannelOut)channelMask, (Encoding)encoding);
        }
        catch (Exception exception)
        {
            Of(context)._logger.LogWarning("getMinBufferSize failed: {Exception}", exception.Message);
            // AudioTrack.ERROR
            return -1;
        }
    }

    /// <summary>
    /// Builds a media track in performance mode none, routed to the device, as the library asks; the library receives
    /// a global reference of its own to the track
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="deviceId">The output device</param>
    /// <param name="rate">The sample rate</param>
    /// <param name="encoding">The encoding</param>
    /// <param name="channelMask">The channel mask</param>
    /// <param name="bufferBytes">The size of the buffer</param>
    /// <param name="hwAvSync">Not 0 for a track with the HW A/V sync flag</param>
    /// <param name="track">Receives the global reference to the track</param>
    /// <param name="reply">Receives the text of the answer</param>
    /// <param name="replyContext">The context of <paramref name="reply"/></param>
    /// <returns>0 on success, 1 on failure</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OpenTrack(
        void* context, int deviceId, uint rate, int encoding, int channelMask, int bufferBytes, uint hwAvSync, void** track,
        delegate* unmanaged[Cdecl]<void*, byte*, void> reply, void* replyContext)
    {
        return Run(context, reply, replyContext, self =>
        {
            AudioDeviceInfo device = self.OutputDevice(deviceId) ?? throw new InvalidOperationException("the output device is gone");
            AudioAttributes attributes = hwAvSync != 0 ? new AudioAttributes.Builder(Media).SetFlags(AudioFlags.HwAvSync)!.Build()! : Media;
            using AudioTrack opened = new AudioTrack.Builder()
                .SetAudioAttributes(attributes)
                .SetAudioFormat(new AudioFormat.Builder().SetSampleRate((int)rate)!.SetEncoding((Encoding)encoding)!.SetChannelMask((ChannelOut)channelMask)!.Build()!)
                .SetTransferMode(AudioTrackMode.Stream)
                .SetPerformanceMode(AudioTrackPerformanceMode.None)
                .SetBufferSizeInBytes(bufferBytes)
                .Build();
            if (opened.State != AudioTrackState.Initialized)
            {
                AudioTrackState state = opened.State;
                opened.Release();
                throw new InvalidOperationException($"AudioTrack state {(int)state}");
            }
            if (!opened.SetPreferredDevice(device))
            {
                opened.Release();
                throw new InvalidOperationException($"AudioTrack refused the output device {device.Id}");
            }
            // The library owns this reference and releases the track; disposing the peer leaves the track alone
            *track = (void*)JNIEnv.NewGlobalRef(opened.Handle);
            return null;
        });
    }

    /// <summary>
    /// Probes whether the track goes straight to the HAL: <c>setPlaybackRate</c> fails only on direct, offloaded and
    /// FAST tracks. Up to Android 8.1 it also reads, by reflection, the attribute flags the track was built with and
    /// the output flags of the native track
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="track">The global reference to the track</param>
    /// <param name="reply">Receives the text of the answer</param>
    /// <param name="replyContext">The context of <paramref name="reply"/></param>
    /// <returns>0 on success, 1 on failure</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ProbeDirect(void* context, void* track, delegate* unmanaged[Cdecl]<void*, byte*, void> reply, void* replyContext)
    {
        return Run(context, reply, replyContext, self =>
        {
            using AudioTrack audioTrack = Java.Lang.Object.GetObject<AudioTrack>((nint)track, JniHandleOwnership.DoNotTransfer)!;
            int state = (int)audioTrack.State;
            int mode = (int)audioTrack.PerformanceMode;
            int rate = audioTrack.PlaybackRate;
            int result = (int)audioTrack.SetPlaybackRate(rate - 1);
            bool restored = result != (int)TrackStatus.Success || (audioTrack.SetPlaybackRate(rate) == (int)TrackStatus.Success && audioTrack.PlaybackRate == rate);
            int? attributeFlags = null;
            int? outputFlags = null;
            if (HiddenAudio.Reflected)
            {
                attributeFlags = self.OrNull(() => HiddenAudio.AttributeFlags(audioTrack));
                outputFlags = self.OrNull(() => HiddenAudio.CallInt(audioTrack, "native_get_flags"));
            }
            return AudioJson.Json(writer =>
            {
                writer.WriteStartObject();
                writer.WriteNumber("state", state);
                writer.WriteNumber("performanceMode", mode);
                writer.WriteNumber("result", result);
                writer.WriteBoolean("restored", restored);
                if (attributeFlags.HasValue)
                {
                    writer.WriteNumber("attributeFlags", attributeFlags.Value);
                }
                else
                {
                    writer.WriteNull("attributeFlags");
                }
                if (outputFlags.HasValue)
                {
                    writer.WriteNumber("outputFlags", outputFlags.Value);
                }
                else
                {
                    writer.WriteNull("outputFlags");
                }
                writer.WriteEndObject();
            });
        });
    }

    /// <summary>
    /// Sets the bit-perfect mixer of the device for the format, where Android 14 lists one
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="deviceId">The output device</param>
    /// <param name="rate">The sample rate</param>
    /// <param name="encoding">The encoding</param>
    /// <param name="channelMask">The channel mask</param>
    /// <param name="accepted">Receives 1 when Android took the mixer</param>
    /// <param name="reply">Receives the text of the answer</param>
    /// <param name="replyContext">The context of <paramref name="reply"/></param>
    /// <returns>0 on success, 1 on failure</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int SetBitPerfectMixer(
        void* context, int deviceId, uint rate, int encoding, int channelMask, uint* accepted, delegate* unmanaged[Cdecl]<void*, byte*, void> reply,
        void* replyContext)
    {
        return Run(context, reply, replyContext, self =>
        {
            AudioDeviceInfo? device;

            *accepted = 0;
            if (!OperatingSystem.IsAndroidVersionAtLeast(34))
                return null;
            device = self.OutputDevice(deviceId);
            if (device is null)
                return null;
            foreach (AudioMixerAttributes mixer in self._audioManager.GetSupportedMixerAttributes(device))
            {
                if (mixer.MixerBehavior != AudioMixerBehavior.BitPerfect || mixer.Format.SampleRate != rate
                    || (int)mixer.Format.Encoding != encoding || (int)mixer.Format.ChannelMask != channelMask)
                    continue;
                if (self._audioManager.SetPreferredMixerAttributes(Media, device, mixer))
                    *accepted = 1;
                return null;
            }
            return null;
        });
    }

    /// <summary>
    /// The preferred mixer of the device, as JSON; null before Android 14 or without one
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="deviceId">The output device</param>
    /// <param name="reply">Receives the text of the answer</param>
    /// <param name="replyContext">The context of <paramref name="reply"/></param>
    /// <returns>0 on success, 1 on failure</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int PreferredMixer(void* context, int deviceId, delegate* unmanaged[Cdecl]<void*, byte*, void> reply, void* replyContext)
    {
        return Run(context, reply, replyContext, self =>
        {
            AudioDeviceInfo? device;
            AudioMixerAttributes? mixer;

            if (!OperatingSystem.IsAndroidVersionAtLeast(34))
                return "null";
            device = self.OutputDevice(deviceId);
            mixer = device is null ? null : self._audioManager.GetPreferredMixerAttributes(Media, device);
            return mixer is null ? "null" : AudioJson.Json(mixer, AudioJson.WriteMixer);
        });
    }

    /// <summary>
    /// Clears the preferred mixer of the device; a failure goes to the log
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="deviceId">The output device</param>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ClearMixer(void* context, int deviceId)
    {
        OutputCallbacks self = Of(context);

        try
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(34))
                return;
            AudioDeviceInfo? device = self.OutputDevice(deviceId);
            if (device is not null)
                self._audioManager.ClearPreferredMixerAttributes(Media, device);
        }
        catch (Exception exception)
        {
            self._logger.LogWarning("mixer attributes not cleared: {Exception}", exception.Message);
        }
    }

    /// <summary>
    /// Routes the routing proxy of an OpenSL ES player, a global reference OpenSL ES keeps, to a device
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="proxy">The global reference to the routing proxy</param>
    /// <param name="deviceId">The output device</param>
    /// <param name="routed">Receives 1 when the proxy took the device</param>
    /// <param name="reply">Receives the text of the answer</param>
    /// <param name="replyContext">The context of <paramref name="reply"/></param>
    /// <returns>0 on success, 1 on failure</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int RouteProxy(
        void* context, void* proxy, int deviceId, uint* routed, delegate* unmanaged[Cdecl]<void*, byte*, void> reply, void* replyContext)
    {
        return Run(context, reply, replyContext, self =>
        {
            *routed = 0;
            AudioDeviceInfo? device = self.OutputDevice(deviceId);
            if (device is null)
                return null;
            using Java.Lang.Object routing = Java.Lang.Object.GetObject<Java.Lang.Object>((nint)proxy, JniHandleOwnership.DoNotTransfer)!;
            if (Android.Runtime.Extensions.JavaCast<IAudioRouting>(routing)!.SetPreferredDevice(device))
                *routed = 1;
            return null;
        });
    }

    /// <summary>
    /// The audio ports and patches of the policy, through the hidden <c>AudioManager.listAudioPorts</c> and
    /// <c>listAudioPatches</c>; null from Android 9, which restricts hidden APIs
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="reply">Receives the text of the answer</param>
    /// <param name="replyContext">The context of <paramref name="reply"/></param>
    /// <returns>0 on success, 1 on failure</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int AudioRoutes(void* context, delegate* unmanaged[Cdecl]<void*, byte*, void> reply, void* replyContext)
    {
        return Run(context, reply, replyContext, static _ => HiddenAudio.Routes());
    }

    /// <summary>
    /// The output of <c>getprop</c>: every system property the app can read
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="reply">Receives the text of the answer</param>
    /// <param name="replyContext">The context of <paramref name="reply"/></param>
    /// <returns>0 on success, 1 on failure</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int SystemProperties(void* context, delegate* unmanaged[Cdecl]<void*, byte*, void> reply, void* replyContext)
    {
        return Run(context, reply, replyContext, static _ =>
        {
            Java.Lang.Process process = new Java.Lang.ProcessBuilder("getprop").RedirectErrorStream(true)!.Start()!;
            using StreamReader reader = new StreamReader(process.InputStream!);
            string text = reader.ReadToEnd();
            process.WaitFor();
            return text;
        });
    }

    /// <summary>
    /// The static integer constants and the member names of the framework audio classes, by reflection; null from
    /// Android 9
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="reply">Receives the text of the answer</param>
    /// <param name="replyContext">The context of <paramref name="reply"/></param>
    /// <returns>0 on success, 1 on failure</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int FrameworkMembers(void* context, delegate* unmanaged[Cdecl]<void*, byte*, void> reply, void* replyContext)
    {
        return Run(context, reply, replyContext, static _ => HiddenAudio.FrameworkMembers());
    }

    /// <summary>
    /// The rows of <c>Settings.System</c> and <c>Settings.Global</c> the app can read
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="reply">Receives the text of the answer</param>
    /// <param name="replyContext">The context of <paramref name="reply"/></param>
    /// <returns>0 on success, 1 on failure</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Settings(void* context, delegate* unmanaged[Cdecl]<void*, byte*, void> reply, void* replyContext)
    {
        return Run(context, reply, replyContext, static self => AudioJson.Json(writer =>
        {
            writer.WriteStartArray();
            AudioJson.WriteSettingsTable(writer, self._context.ContentResolver!, "system", AndroidSettings.System.ContentUri);
            AudioJson.WriteSettingsTable(writer, self._context.ContentResolver!, "global", AndroidSettings.Global.ContentUri);
            writer.WriteEndArray();
        }));
    }

    /// <summary>
    /// Asks the user for the permission of a USB device; the answer comes as a broadcast
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="deviceName">The name of the device, in UTF-8</param>
    /// <param name="reply">Receives the text of the answer</param>
    /// <param name="replyContext">The context of <paramref name="reply"/></param>
    /// <returns>0 on success, 1 on failure</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int RequestUsbPermission(void* context, byte* deviceName, delegate* unmanaged[Cdecl]<void*, byte*, void> reply, void* replyContext)
    {
        return Run(context, reply, replyContext, self =>
        {
            string name = Marshal.PtrToStringUTF8((nint)deviceName)!;
            UsbDevice device = self.UsbDeviceOf(name);
            // The system adds the device and the answer to the intent, so it must be mutable, which Android 12
            // requires to be stated; the package makes it explicit, which Android 14 requires of a mutable intent
            Intent intent = new Intent(ACTION_USB_PERMISSION).SetPackage(self._context.PackageName)!;
            PendingIntentFlags flags = OperatingSystem.IsAndroidVersionAtLeast(31) ? PendingIntentFlags.Mutable : 0;
            self._usbManager!.RequestPermission(device, PendingIntent.GetBroadcast(self._context, 0, intent, flags));
            self._logger.LogInformation("USB permission requested for {Name} ({Id})", name, UsbId(device));
            return null;
        });
    }

    /// <summary>
    /// Opens a USB device and stores the usbfs descriptor of the connection, which stays open until
    /// <see cref="CloseUsbDevice"/>
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="deviceName">The name of the device, in UTF-8</param>
    /// <param name="fd">Receives the usbfs descriptor</param>
    /// <param name="reply">Receives the text of the answer</param>
    /// <param name="replyContext">The context of <paramref name="reply"/></param>
    /// <returns>0 on success, 1 on failure</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OpenUsbDevice(
        void* context, byte* deviceName, int* fd, delegate* unmanaged[Cdecl]<void*, byte*, void> reply, void* replyContext)
    {
        return Run(context, reply, replyContext, self =>
        {
            string name = Marshal.PtrToStringUTF8((nint)deviceName)!;
            UsbDevice device = self.UsbDeviceOf(name);
            if (!self._usbManager!.HasPermission(device))
                throw new UnauthorizedAccessException($"no USB permission for {name}");
            UsbDeviceConnection connection = self._usbManager.OpenDevice(device) ?? throw new IOException($"UsbManager.openDevice({name}) failed");
            int descriptor = connection.FileDescriptor;
            lock (self._connections)
                self._connections[descriptor] = connection;
            self._logger.LogInformation("USB connection open on {Name} ({Id}), file descriptor {Descriptor}", name, UsbId(device), descriptor);
            *fd = descriptor;
            return null;
        });
    }

    /// <summary>
    /// Closes the USB connection of a usbfs descriptor; a failure goes to the log
    /// </summary>
    /// <param name="context">The context of the table</param>
    /// <param name="fd">The usbfs descriptor</param>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void CloseUsbDevice(void* context, int fd)
    {
        OutputCallbacks self = Of(context);

        try
        {
            UsbDeviceConnection? connection;
            lock (self._connections)
            {
                if (!self._connections.Remove(fd, out connection))
                    return;
            }
            connection.Close();
            self._logger.LogInformation("USB connection of file descriptor {Descriptor} closed", fd);
        }
        catch (Exception exception)
        {
            self._logger.LogError("USB connection of descriptor {Descriptor} not closed: {Exception}", fd, exception.Message);
        }
    }

    /// <summary>
    /// The library saw the outputs change: <see cref="OutputsChanged"/> is raised on the main thread
    /// </summary>
    /// <param name="context">The context of the table</param>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnOutputsChanged(void* context)
    {
        OutputCallbacks self = Of(context);
        MainThread.BeginInvokeOnMainThread(() => self.OutputsChanged?.Invoke());
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The audio devices of Android came or went
    /// </summary>
    private sealed class DeviceCallback : AudioDeviceCallback
    {
        /// <summary>
        /// The callbacks
        /// </summary>
        private readonly OutputCallbacks _owner;

        /// <summary>
        /// Tells <paramref name="owner"/> the changes
        /// </summary>
        /// <param name="owner">The callbacks</param>
        public DeviceCallback(OutputCallbacks owner)
        {
            this._owner = owner;
        }

        /// <inheritdoc />
        public override void OnAudioDevicesAdded(AudioDeviceInfo[]? addedDevices)
        {
            this._owner.DevicesChanged();
        }

        /// <inheritdoc />
        public override void OnAudioDevicesRemoved(AudioDeviceInfo[]? removedDevices)
        {
            this._owner.DevicesChanged();
        }
    }

    /// <summary>
    /// The route of media changed, before Android 13
    /// </summary>
    private sealed class RouteCallback : MediaRouter.SimpleCallback
    {
        /// <summary>
        /// The callbacks
        /// </summary>
        private readonly OutputCallbacks _owner;

        /// <summary>
        /// Tells <paramref name="owner"/> the changes
        /// </summary>
        /// <param name="owner">The callbacks</param>
        public RouteCallback(OutputCallbacks owner)
        {
            this._owner = owner;
        }

        /// <inheritdoc />
        public override void OnRouteSelected(MediaRouter? router, MediaRouteType type, MediaRouter.RouteInfo? info)
        {
            this._owner.OutputsChanged?.Invoke();
        }

        /// <inheritdoc />
        public override void OnRouteUnselected(MediaRouter? router, MediaRouteType type, MediaRouter.RouteInfo? info)
        {
            this._owner.OutputsChanged?.Invoke();
        }

        /// <inheritdoc />
        public override void OnRouteChanged(MediaRouter? router, MediaRouter.RouteInfo? info)
        {
            this._owner.OutputsChanged?.Invoke();
        }
    }

    /// <summary>
    /// A USB device came or went, or the user answered a permission request
    /// </summary>
    private sealed class UsbReceiver : BroadcastReceiver
    {
        /// <summary>
        /// The callbacks
        /// </summary>
        private readonly OutputCallbacks _owner;

        /// <summary>
        /// Tells <paramref name="owner"/> the broadcasts
        /// </summary>
        /// <param name="owner">The callbacks</param>
        public UsbReceiver(OutputCallbacks owner)
        {
            this._owner = owner;
        }

        /// <inheritdoc />
        public override void OnReceive(Context? context, Intent? intent)
        {
            UsbDevice? device;
            string name;
            string? action;

            if (intent is null)
                return;
            if (OperatingSystem.IsAndroidVersionAtLeast(33))
            {
                device = (UsbDevice?)intent.GetParcelableExtra(UsbManager.ExtraDevice, Java.Lang.Class.FromType(typeof(UsbDevice)));
            }
            else
            {
                // The typed overload exists from Android 13
#pragma warning disable CA1422
                device = (UsbDevice?)intent.GetParcelableExtra(UsbManager.ExtraDevice);
#pragma warning restore CA1422
            }
            name = device is null ? "unknown device" : $"{device.DeviceName} ({UsbId(device)})";
            action = intent.Action;
            if (action == UsbManager.ActionUsbDeviceAttached)
            {
                this._owner._logger.LogInformation("USB device attached: {Name}", name);
            }
            else if (action == UsbManager.ActionUsbDeviceDetached)
            {
                this._owner._logger.LogInformation("USB device detached: {Name}", name);
            }
            else
            {
                string answer = intent.GetBooleanExtra(UsbManager.ExtraPermissionGranted, false) ? "granted" : "denied";
                this._owner._logger.LogInformation("USB permission {Answer} for {Name}", answer, name);
            }
            this._owner.ReadPermissions();
            this._owner.DevicesChanged();
        }
    }

    #endregion
}
