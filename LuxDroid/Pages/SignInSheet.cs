using Microsoft.Extensions.Localization;
using LuxDroid.Localization;
using LuxDroid.Pages.Settings;
using LuxDroid.Server;

namespace LuxDroid.Pages;

/// <summary>
/// The sign-in to LuxDSP through the proxy in a sheet: the password and the code of the authenticator. A refusal shows
/// under its field and the sheet stays open; the sheet closes once LuxDSP takes the sign-in, and one sheet at a time
/// is open
/// </summary>
public sealed class SignInSheet : ScrollView
{
    #region Static fields

    /// <summary>
    /// A sheet is open
    /// </summary>
    private static bool s_open;

    #endregion

    #region Class fields

    /// <summary>
    /// LuxDSP as the phone sees it, which signs in
    /// </summary>
    private readonly PhoneServer _server;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The password of LuxDSP
    /// </summary>
    private readonly TextField _password;

    /// <summary>
    /// The code of the authenticator
    /// </summary>
    private readonly TextField _code;

    /// <summary>
    /// The button that signs in
    /// </summary>
    private readonly FilledButton _submit;

    /// <summary>
    /// Closes the sheet
    /// </summary>
    private Action _close = () => { };

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the sheet
    /// </summary>
    /// <param name="services">The services of the app</param>
    private SignInSheet(IServiceProvider services)
    {
        VerticalStackLayout body = new VerticalStackLayout { Padding = new Thickness(16, 8, 16, 32), Spacing = 12 };

        this._server = services.GetRequiredService<PhoneServer>();
        this._texts = services.GetRequiredService<IStringLocalizer<AppTexts>>();
        this._password = new TextField(this._texts["signIn.password"], null, password: true);
        this._code = new TextField(this._texts["signIn.code"], null, Keyboard.Numeric);
        this._submit = new FilledButton(this._texts["signIn.submit"]) { HeightRequest = 48, Margin = new Thickness(0, 8, 0, 0) };
        this._submit.Clicked += async (_, _) => await this.SubmitAsync();
        body.Add(new BoxView { WidthRequest = 32, HeightRequest = 4, CornerRadius = 2, HorizontalOptions = LayoutOptions.Center }
            .Themed(BoxView.ColorProperty, Palette.Outline));
        body.Add(new Label { Text = this._texts["signIn.title"], Margin = new Thickness(0, 8, 0, 0) }.Typed(TypeRole.TitleMedium).Themed(Label.TextColorProperty, Palette.OnSurface));
        body.Add(this._password);
        body.Add(this._code);
        body.Add(this._submit);
        this.Content = body;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Opens the sign-in, unless it is open already or no activity is in front to show it
    /// </summary>
    /// <param name="services">The services of the app</param>
    public static void Show(IServiceProvider services)
    {
        if (s_open || Microsoft.Maui.ApplicationModel.Platform.CurrentActivity is null)
            return;

        SignInSheet sheet = new SignInSheet(services);
        s_open = true;
        sheet._close = Sheet.Show(sheet, null, () => s_open = false);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Signs in with the password and the code typed, and closes the sheet once LuxDSP takes them
    /// </summary>
    /// <returns>A task that completes once LuxDSP answered</returns>
    private async Task SubmitAsync()
    {
        this._password.Error = string.IsNullOrEmpty(this._password.Entry.Text) ? this._texts["errors.required"].Value : null;
        this._code.Error = string.IsNullOrEmpty(this._code.Text) ? this._texts["errors.required"].Value : null;
        if (this._password.Error is not null || this._code.Error is not null)
            return;

        this._submit.IsEnabled = false;
        LoginOutcome outcome = await this._server.SignInAsync(this._password.Entry.Text!, this._code.Text);
        this._submit.IsEnabled = true;
        switch (outcome)
        {
            case LoginOutcome.Open:
                this._close();
                return;
            case LoginOutcome.WrongPassword:
                this._password.Error = this._texts["signIn.wrongPassword"];
                break;
            case LoginOutcome.WrongCode:
                this._code.Error = this._texts["signIn.wrongCode"];
                break;
            case LoginOutcome.Unavailable:
                this._code.Error = this._texts["signIn.unavailable"];
                break;
            case LoginOutcome.Throttled:
                this._code.Error = this._texts["signIn.throttled"];
                break;
            default:
                this._code.Error = this._texts["errors.unreachable"];
                break;
        }
        this._code.Entry.Text = string.Empty;
    }

    #endregion
}
