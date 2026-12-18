// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Hardware.Usb;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Microsoft.Extensions.Logging;
using LuxDroid.Design;
using LuxDroid.Playback;
using LuxDroid.Settings;

namespace LuxDroid;

/// <summary>
/// The only activity, with the native pages of the app and the L frame over them. Android offers it for any USB audio
/// device that is attached; with the Behavior setting off, the app does not start for it. The player follows the
/// activity: it is on while the activity is visible, and its state is read meanwhile. In the app the volume keys always
/// act on the music volume, also with the player idle.
/// </summary>
[Activity(
    Theme = "@style/LuxDroid.Theme",
    MainLauncher = true,
    Exported = true,
    LaunchMode = LaunchMode.SingleTop,
    WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout |
        ConfigChanges.SmallestScreenSize | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden |
        ConfigChanges.Navigation)]
[IntentFilter([UsbManager.ActionUsbDeviceAttached])]
[MetaData(UsbManager.ActionUsbDeviceAttached, Resource = "@xml/usb_audio_devices")]
public sealed class MainActivity : MauiAppCompatActivity
{
    #region Constants

    /// <summary>
    /// The key of the saved state that tells whether the user stopped the player
    /// </summary>
    private const string STOPPED_BY_USER_KEY = "stoppedByUser";

    #endregion

    #region Class fields

    /// <summary>
    /// The host of the player, once the activity was created for the pages
    /// </summary>
    private LuxDroidHost? _host;

    #endregion

    #region Public methods

    /// <inheritdoc />
    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, [GeneratedEnum] Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == LuxDroidHost.PERMISSIONS_REQUEST)
            this._host?.PermissionsAnswered(permissions, grantResults);
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        IServiceProvider services;

        base.OnCreate(savedInstanceState);
        services = IPlatformApplication.Current!.Services;
        if (savedInstanceState is null && this.Intent?.Action == UsbManager.ActionUsbDeviceAttached
            && !services.GetRequiredService<AppSettingsStore>().Behavior.StartOnAttach)
        {
            services.GetRequiredService<ILogger<MainActivity>>().LogInformation("a DAC was plugged in: the app does not start for it");
            this.Finish();
            return;
        }
        services.GetRequiredService<LFrame>().Attach(this);
        this.VolumeControlStream = Android.Media.Stream.Music;
        Platform.PlaybackService.HandKeys(this);
        this._host = services.GetRequiredService<LuxDroidHost>();
        this._host.Created(this, savedInstanceState?.GetBoolean(STOPPED_BY_USER_KEY) == true);
        this._host.RequestPermissions(this);
    }

    /// <inheritdoc />
    protected override void OnDestroy()
    {
        this._host?.Destroyed(this);
        // The pages let go of their views while the services of the window are there: MAUI disposes them before the
        // views of the tabs go, and a tab that never came in front ends its first navigation as its view goes
        if (Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault(window => window.Handler?.PlatformView == this)?.Page is Page page)
            page.DisconnectHandlers();
        base.OnDestroy();
    }

    /// <inheritdoc />
    protected override void OnResume()
    {
        base.OnResume();
        this._host?.Resumed();
    }

    /// <inheritdoc />
    protected override void OnPause()
    {
        this._host?.Paused();
        base.OnPause();
    }

    /// <inheritdoc />
    protected override void OnUserLeaveHint()
    {
        base.OnUserLeaveHint();
        this._host?.UserLeaving();
    }

    /// <inheritdoc />
    protected override void OnSaveInstanceState(Bundle outState)
    {
        base.OnSaveInstanceState(outState);
        if (this._host is not null)
            outState.PutBoolean(STOPPED_BY_USER_KEY, this._host.StoppedByUser);
    }

    /// <summary>
    /// Android opens the app again when a USB audio device is attached
    /// </summary>
    /// <param name="intent">The intent of the attach</param>
    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        this.Intent = intent;
        this._host?.NewIntent();
    }

    #endregion
}
