// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Design;

namespace LuxDroid.Pages.Player;

/// <summary>
/// The player at full screen, over the pages of the music tabs: it opens from the foot, and Back, the arrow and a drag
/// down close it
/// </summary>
public sealed class PlayerPage : ContentPage
{
    #region Class fields

    /// <summary>
    /// The frame, whose foot fades while the player is open
    /// </summary>
    private readonly LFrame _frame;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page, which opens from the foot
    /// </summary>
    /// <param name="services">The services of the app</param>
    public PlayerPage(IServiceProvider services)
    {
        PlayerView player = new PlayerView(services, () => _ = this.Navigation.PopModalAsync());

        this._frame = services.GetRequiredService<LFrame>();
        NavigationPage.SetHasNavigationBar(this, false);
        player.Converge(this);
        this.Content = player;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        this._frame.PlayerOpen = false;
    }

    #endregion
}
