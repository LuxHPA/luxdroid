// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using LuxDroid.Core;
using LuxDroid.Localization;
using LuxDroid.Settings;
using LuxDroid.Design;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// How the USB driver of LuxDroid streams
/// </summary>
public sealed class UsbPage : SettingsFormPage
{
    #region Class fields

    /// <summary>
    /// The audio queued ahead of the DAC
    /// </summary>
    private readonly Select<UsbBuffer> _buffer;

    /// <summary>
    /// The bus speed of a device whose speed the kernel does not report
    /// </summary>
    private readonly Select<UsbBusSpeed> _busSpeed;

    /// <summary>
    /// How the queue is cut into URBs
    /// </summary>
    private readonly Select<UsbPackets> _packets;

    /// <summary>
    /// Whether the interfaces go idle at the end of a stream
    /// </summary>
    private readonly ToggleRow _releaseBandwidth;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="settings">The settings</param>
    public UsbPage(IStringLocalizer<AppTexts> texts, AppSettingsStore settings)
        : base(texts, settings, texts["settings.usb"], null)
    {
        UsbSettings usb = settings.Usb;
        List<Choice<UsbBuffer>> buffers = new List<Choice<UsbBuffer>>();
        foreach (UsbBuffer option in UsbSettings.Buffers)
            buffers.Add(new Choice<UsbBuffer>(option, BufferLabel(texts, option)));
        this._buffer = new Select<UsbBuffer>(texts["usb.buffer"], buffers, usb.Buffer);
        this._busSpeed = new Select<UsbBusSpeed>(
            texts["usb.busSpeed"],
            new List<Choice<UsbBusSpeed>>
            {
                new Choice<UsbBusSpeed>(UsbBusSpeed.Automatic, texts["usb.busAutomatic"]),
                new Choice<UsbBusSpeed>(UsbBusSpeed.Full, texts["usb.busFull"]),
                new Choice<UsbBusSpeed>(UsbBusSpeed.High, texts["usb.busHigh"]),
            },
            usb.BusSpeed);
        this._packets = new Select<UsbPackets>(
            texts["usb.packets"],
            new List<Choice<UsbPackets>>
            {
                new Choice<UsbPackets>(UsbPackets.Default, texts["usb.packetsDefault"]),
                new Choice<UsbPackets>(UsbPackets.Large, texts["usb.packetsLarge"]),
                new Choice<UsbPackets>(UsbPackets.One, texts["usb.packetsOne"]),
                new Choice<UsbPackets>(UsbPackets.Two, texts["usb.packetsTwo"]),
            },
            usb.Packets);
        this._releaseBandwidth = new ToggleRow(texts["usb.releaseBandwidth"], usb.ReleaseBandwidth);
        this.AddFields(this._buffer, this._busSpeed, this._packets, this._releaseBandwidth);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// The label of a USB buffer, as <c>200 ms</c> or <c>1024 frames</c>
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="buffer">The buffer</param>
    /// <returns>The label</returns>
    public static string BufferLabel(IStringLocalizer<AppTexts> texts, UsbBuffer buffer)
    {
        return texts[buffer.Unit == UsbBufferUnit.Ms ? "common.milliseconds" : "usb.frames", buffer.Value];
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override bool Collect()
    {
        this.Settings.Save(new UsbSettings(this._buffer.Value, this._busSpeed.Value, this._packets.Value, this._releaseBandwidth.On));
        return true;
    }

    #endregion
}
