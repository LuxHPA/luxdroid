// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using LuxDroid.Pages.Music;
using LuxDroid.Playback;
using LuxDroid.Server;
using LuxHPA.Api;
using LuxHPA.Api.Presentation;
using Microsoft.Extensions.Logging;
using ServerVolume = LuxHPA.Api.PlayerVolume;
using LuxDroid.Design;

namespace LuxDroid.Pages.Player;

/// <summary>
/// The volume of the player: the mute, the bar in dB or by position over the levels of its scale with the level, − and
/// + for a volume by steps, the mute alone on an output with one level; hidden for a fixed volume. The bar shows the
/// level under the finger while it is dragged, and sets it where the drag ends. A drag ends without setting anything
/// when the scale, the output or the player changes under it.
/// </summary>
public sealed class PlayerVolumeRow : VolumeRow
{
    #region Class fields

    /// <summary>
    /// The player of the phone
    /// </summary>
    private readonly LuxDroidPlayer _player;

    /// <summary>
    /// The host of the player of the phone
    /// </summary>
    private readonly LuxDroidHost _host;

    /// <summary>
    /// LuxDSP as the phone sees it
    /// </summary>
    private readonly PhoneServer _server;

    /// <summary>
    /// What the music tabs do on the music server, which runs the commands and shows their failures
    /// </summary>
    private readonly MusicCommands _commands;

    /// <summary>
    /// The log of the volume shown
    /// </summary>
    private readonly ILogger<PhoneVolume> _logger;

    /// <summary>
    /// The volume shown while the player is on screen
    /// </summary>
    private PhoneVolume? _phoneVolume;

    /// <summary>
    /// The control of the volume, which holds the bar while it is dragged
    /// </summary>
    private readonly VolumeSlider _slider = new VolumeSlider();

    /// <summary>
    /// The levels the drag under way started on; null without one
    /// </summary>
    private IReadOnlyList<double?>? _dragged;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the row, which shows the volume from its first frame
    /// </summary>
    /// <param name="player">The player of the phone</param>
    /// <param name="host">The host of the player of the phone</param>
    /// <param name="server">LuxDSP as the phone sees it</param>
    /// <param name="commands">What the music tabs do on the music server</param>
    /// <param name="logger">The log of the volume shown</param>
    public PlayerVolumeRow(LuxDroidPlayer player, LuxDroidHost host, PhoneServer server, MusicCommands commands, ILogger<PhoneVolume> logger)
    {
        this._player = player;
        this._host = host;
        this._server = server;
        this._commands = commands;
        this._logger = logger;
        this.Bar.DragStarted += (_, _) =>
        {
            this._dragged = this._slider.Levels;
            this._slider.Hold(this._dragged, this.Bar.Value);
        };
        this.Bar.ValueChanged += (_, change) =>
        {
            if (this._dragged is null || this._slider.Hold(this._dragged, change.NewValue))
                this.Level = this._phoneVolume?.Level(this._slider.LevelAt(change.NewValue));
        };
        this.Bar.DragCompleted += (_, _) => this.SetDragged();

        this._phoneVolume = new PhoneVolume(this._player, this._host, this._server, this._logger);
        this._phoneVolume.Changed += this.Show;
        this.Show();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Follows the volume again, when the player is back on the screen, and shows it
    /// </summary>
    public void Follow()
    {
        if (this._phoneVolume is null)
        {
            this._phoneVolume = new PhoneVolume(this._player, this._host, this._server, this._logger);
            this._phoneVolume.Changed += this.Show;
        }
        this.Show();
    }

    /// <summary>
    /// Stops following the volume, when the player leaves the screen
    /// </summary>
    public void Release()
    {
        this._phoneVolume?.Dispose();
        this._phoneVolume = null;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void ToggleMute()
    {
        PhoneVolume? target = this._phoneVolume;
        ServerVolume? shown = target?.Volume;

        if (target is not null && shown is not null)
            _ = this._commands.RunAsync("player.volumeFailed", () => target.SetMutedAsync(!shown.Muted));
    }

    /// <inheritdoc />
    protected override void Step(int steps)
    {
        _ = this._commands.RunAsync("player.volumeFailed", () => this._server.SendAsync(new PlayerCommand.StepVolume(steps)));
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Sets the level the drag ended at; a drag whose levels are no longer those of the volume gives the bar back to it
    /// </summary>
    private void SetDragged()
    {
        IReadOnlyList<double?> levels = this._dragged!;
        double position = this.Bar.Value;

        // The output or the player can have changed since the volume was last shown
        this.Show();
        this._dragged = null;
        if (!this._slider.Hold(levels, position))
            return;
        PhoneVolume target = this._phoneVolume!;
        double? level = this._slider.LevelAt(position);
        this._slider.Settle(levels, position);
        _ = this._commands.RunAsync("player.volumeFailed", () => target.SetLevelAsync(level));
    }

    /// <summary>
    /// Shows the volume: the bar in dB or by position over the levels of its scale, − and + for a volume by steps, the
    /// mute alone on an output with one level; nothing for a fixed volume
    /// </summary>
    private void Show()
    {
        PhoneVolume? target = this._phoneVolume;

        this._slider.Show(target?.Volume, this.Owner);
        this.IsVisible = this._slider.Offer != VolumeOffer.None;
        this.Muted = target?.Volume?.Muted == true;
        this.Offer(this._slider.Offer == VolumeOffer.Slider, this._slider.Offer == VolumeOffer.Steps);
        if (this._slider.Offer == VolumeOffer.Slider)
        {
            this.Bar.Maximum = this._slider.Maximum;
            this.Bar.Value = this._slider.Position;
            this.Level = target!.Level(this._slider.Level);
        }
    }

    #endregion

    #region Properties

    /// <summary>
    /// What the volume shown belongs to: the run of the player of the phone and the output it plays on, which moves
    /// before the player starts again there, and the player of the music server the app controls
    /// </summary>
    private object Owner
    {
        get
        {
            OutputChoice? output = this._host.OutputList.ChosenOutput();

            return (this._player.Volume, output?.Output.Id, output?.Driver.Id, this._server.MusicServerPlayerId);
        }
    }

    #endregion
}
