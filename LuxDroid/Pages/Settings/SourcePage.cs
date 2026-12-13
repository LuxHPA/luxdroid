using Microsoft.Extensions.Localization;
using LuxDroid.Localization;
using LuxDroid.Server;
using LuxDroid.Settings;
using LuxHPA.Api;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using SourceSettings = LuxDroid.Settings.SourceSettings;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// Where the player gets its audio from: the address of LuxDSP, its ports and its password. The password shows when
/// LuxDSP asks for one, as it answers at the address and port typed, or when one is saved.
/// </summary>
public sealed class SourcePage : SettingsFormPage
{
    #region Static fields

    /// <summary>
    /// How long the page waits for LuxDSP to tell whether it asks for a password
    /// </summary>
    private static readonly TimeSpan s_probeTimeout = TimeSpan.FromSeconds(3);

    #endregion

    #region Class fields

    /// <summary>
    /// The address of LuxDSP
    /// </summary>
    private readonly TextField _address;

    /// <summary>
    /// The port of the web pages of LuxDSP
    /// </summary>
    private readonly TextField _webPort;

    /// <summary>
    /// The port of the players of LuxDSP
    /// </summary>
    private readonly TextField _playerPort;

    /// <summary>
    /// The password of LuxDSP, shown when LuxDSP asks for one or one is saved; its room stays in the page while it is
    /// hidden, so the page keeps its layout when LuxDSP answers
    /// </summary>
    private readonly TextField _password;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page, in the first run when <paramref name="next"/> is set
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="settings">The settings</param>
    /// <param name="next">In the first run, where «Continue» goes: the page is then the first one of the stack, without the arrow back</param>
    public SourcePage(IStringLocalizer<AppTexts> texts, AppSettingsStore settings, Func<Task>? next = null)
        : base(texts, settings, texts["source.luxdsp"], next, back: next is null)
    {
        SourceSettings source = settings.Source;
        this._address = new TextField(texts["source.address"], source.Address, Keyboard.Url);
        this._webPort = new TextField(texts["source.webUiPort"], source.WebPort.ToString(CultureInfo.CurrentCulture), Keyboard.Numeric);
        this._playerPort = new TextField(texts["source.playerPort"], source.PlayerPort.ToString(CultureInfo.CurrentCulture), Keyboard.Numeric);
        this._password = new TextField(texts["source.password"], source.Password, password: true);
        this._password.Opacity = string.IsNullOrEmpty(source.Password) ? 0 : 1;
        this._password.InputTransparent = string.IsNullOrEmpty(source.Password);
        this.AddFields(this._address, this._webPort, this._playerPort, this._password);
        this._address.Entry.Unfocused += async (_, _) => await this.ProbeAsync();
        this._webPort.Entry.Unfocused += async (_, _) => await this.ProbeAsync();
        _ = this.ProbeAsync();
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override bool Collect()
    {
        string? host = this.Required(this._address);
        int? web = this.Integer(this._webPort, 1, 65535, "errors.port");
        int? player = this.Integer(this._playerPort, 1, 65535, "errors.port");
        if (host is null || web is null || player is null)
            return false;

        this.Settings.Save(new SourceSettings(host, web.Value, player.Value, this._password.InputTransparent ? string.Empty : this._password.Entry.Text ?? string.Empty));
        return true;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Asks LuxDSP at the address and port typed whether it wants a password, and shows the field when it
    /// does
    /// </summary>
    private async Task ProbeAsync()
    {
        if (string.IsNullOrEmpty(this._address.Text) || !int.TryParse(this._webPort.Text, out int port))
            return;

        // An IPv6 address goes in brackets in the URL
        string host = this._address.Text.Contains(':') ? $"[{this._address.Text}]" : this._address.Text;
        using HttpClient http = new HttpClient { Timeout = s_probeTimeout };
        try
        {
            SetupState? setup = await http.GetFromJsonAsync($"http://{host}:{port}/api/setup", ServerJsonContext.Default.SetupState);
            bool asked = setup?.LoginRequired == true || !string.IsNullOrEmpty(this.Settings.Source.Password);
            this._password.Opacity = asked ? 1 : 0;
            this._password.InputTransparent = !asked;
        }
        catch (Exception error)
        {
            // LuxDSP not reached: the field stays as it is
            if (!(error is HttpRequestException || error is TaskCanceledException || error is JsonException || error is UriFormatException
                  || error is InvalidOperationException))
                throw;
        }
    }

    #endregion
}
