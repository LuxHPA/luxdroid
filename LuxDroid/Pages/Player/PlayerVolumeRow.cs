// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Pages.Music;
using LuxDroid.Playback;
using LuxDroid.Server;
using LuxHPA.Api;
using Microsoft.Extensions.Logging;
using ServerVolume = LuxHPA.Api.PlayerVolume;
using LuxDroid.Design;

namespace LuxDroid.Pages.Player;

/// <summary>
/// The volume of the player: the mute, the bar in dB or by position over the levels of its scale with the level, − and
/// + for a volume by steps, the mute alone on an output with one level; hidden for a fixed volume. The bar shows the
/// level under the finger while it is dragged, and sets it where the drag ends.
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
    /// The labels of levels
    /// </summary>
    private readonly Formats _formats;

    /// <summary>
    /// The log of the volume shown
    /// </summary>
    private readonly ILogger<PhoneVolume> _logger;

    /// <summary>
    /// The volume shown while the player is on screen
    /// </summary>
    private PhoneVolume? _phoneVolume;

    /// <summary>
    /// The volume is being dragged
    /// </summary>
    private bool _sliding;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the row, which shows the volume from its first frame
    /// </summary>
    /// <param name="player">The player of the phone</param>
    /// <param name="host">The host of the player of the phone</param>
    /// <param name="server">LuxDSP as the phone sees it</param>
    /// <param name="commands">What the music tabs do on the music server</param>
    /// <param name="formats">The labels of levels</param>
    /// <param name="logger">The log of the volume shown</param>
    public PlayerVolumeRow(LuxDroidPlayer player, LuxDroidHost host, PhoneServer server, MusicCommands commands, Formats formats, ILogger<PhoneVolume> logger)
    {
        this._player = player;
        this._host = host;
        this._server = server;
        this._commands = commands;
        this._formats = formats;
        this._logger = logger;
        this.Bar.DragStarted += (_, _) => this._sliding = true;
        this.Bar.ValueChanged += (_, change) =>
        {
            PhoneVolume? target = this._phoneVolume;
            List<double?>? scale = target?.Volume?.Scale;
            if (target is not null && scale is not null && scale.Count > 0)
                this.Level = target.Level(scale[(int)Math.Round(Math.Clamp(change.NewValue, 0, scale.Count - 1))], this._formats);
        };
        this.Bar.DragCompleted += async (_, _) =>
        {
            PhoneVolume? target = this._phoneVolume;
            List<double?>? scale = target?.Volume?.Scale;
            this._sliding = false;
            if (target is not null && scale is not null && scale.Count > 0)
                await this._commands.RunAsync("player.volumeFailed", () => target.SetLevelAsync(scale[(int)Math.Round(this.Bar.Value)]));
        };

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
    /// Shows the volume: the bar in dB or by position over the levels of its scale, − and + for a volume by steps, the
    /// mute alone on an output with one level; nothing for a fixed volume
    /// </summary>
    private void Show()
    {
        PhoneVolume? target = this._phoneVolume;
        ServerVolume? shown = target?.Volume;
        bool bar;

        if (target is null || shown is null)
        {
            this.IsVisible = false;
            return;
        }

        this.IsVisible = shown.Kind != VolumeKind.Fixed;
        this.Muted = shown.Muted;
        bar = shown.Kind == VolumeKind.Absolute && shown.Scale is not null && shown.Scale.Count > 1;
        this.Offer(bar, shown.Kind == VolumeKind.Incremental && shown.Value is null);
        if (bar && !this._sliding)
        {
            this.Bar.Maximum = shown.Scale!.Count - 1;
            this.Bar.Value = Math.Max(0, shown.Scale.IndexOf(shown.Value));
            this.Level = target.Level(shown.Value, this._formats);
        }
    }

    #endregion
}
