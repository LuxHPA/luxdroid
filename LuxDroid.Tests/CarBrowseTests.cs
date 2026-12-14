using LuxDroid.Core;

namespace LuxDroid.Tests;

/// <summary>
/// The car: its tabs, the lists of the library, the ids of its items, the letters of a long list, the size of a list
/// in its transaction and the state of the session without a player followed
/// </summary>
public class CarBrowseTests
{
    #region Public methods

    /// <summary>
    /// The tabs are Home first, then Library, Favorites, and Services and Radio
    /// </summary>
    [Fact]
    public void TheTabsStartWithHome()
    {
        Assert.Equal(new CarNode[] { CarNode.Home, CarNode.Library, CarNode.Favorites, CarNode.ServicesAndRadio }, CarTree.Tabs());
    }

    /// <summary>
    /// Library has the five lists with the control of the music server, without tracks and playlists otherwise, as the
    /// app
    /// </summary>
    [Fact]
    public void LibraryHasTheListsOfTheApp()
    {
        Assert.Equal(new CarNode[] { CarNode.Artists, CarNode.Albums, CarNode.Tracks, CarNode.Genres, CarNode.Playlists }, CarTree.LibraryLists(true));
        Assert.Equal(new CarNode[] { CarNode.Artists, CarNode.Albums, CarNode.Genres }, CarTree.LibraryLists(false));
    }

    /// <summary>
    /// Each list of the library reads the list of the API of its name
    /// </summary>
    [Fact]
    public void EachListReadsItsListOfTheApi()
    {
        Assert.Equal(new string[] { "artists", "albums", "tracks", "genres", "playlists" }, CarTree.LibraryLists(true).Select(CarTree.ApiList));
        Assert.Throws<ArgumentOutOfRangeException>(() => CarTree.ApiList(CarNode.Album));
    }

    /// <summary>
    /// An id reads back as the item it was made of, with a reference that holds the separator
    /// </summary>
    [Fact]
    public void AnIdReadsBackAsItsItem()
    {
        CarMediaId[] ids =
        {
            new CarMediaId(CarNode.Root),
            new CarMediaId(CarNode.Artist, "artist:42"),
            new CarMediaId(CarNode.Album, "a|b c/%", 7),
            new CarMediaId(CarNode.Letter, "artists", 0),
        };

        foreach (CarMediaId id in ids)
            Assert.Equal(id, CarMediaId.Parse(id.ToString()));
    }

    /// <summary>
    /// An id leaves out the parts the item does not have
    /// </summary>
    [Fact]
    public void AnIdLeavesOutWhatTheItemHasNot()
    {
        Assert.Equal("servicesandradio", new CarMediaId(CarNode.ServicesAndRadio).ToString());
        Assert.Equal("track|t%7C1", new CarMediaId(CarNode.Track, "t|1").ToString());
        Assert.Equal("album|x|12", new CarMediaId(CarNode.Album, "x", 12).ToString());
    }

    /// <summary>
    /// What is not an id of the car reads as none
    /// </summary>
    [Fact]
    public void WhatIsNotAnIdReadsAsNone()
    {
        Assert.Null(CarMediaId.Parse(null));
        Assert.Null(CarMediaId.Parse(""));
        Assert.Null(CarMediaId.Parse("nothing"));
        Assert.Null(CarMediaId.Parse("Album|x"));
        Assert.Null(CarMediaId.Parse("3|x"));
        Assert.Null(CarMediaId.Parse("album|x|-1"));
        Assert.Null(CarMediaId.Parse("album|x|1|2"));
    }

    /// <summary>
    /// A list up to the limit goes whole, as one the server tells no letters of
    /// </summary>
    [Fact]
    public void AListUpToTheLimitGoesWhole()
    {
        LetterOffset[] index = { new LetterOffset('A', 0), new LetterOffset('B', 300) };

        Assert.Null(CarLetter.Split(index, 500, 500));
        Assert.Null(CarLetter.Split(index, 10, 500));
        Assert.Null(CarLetter.Split(Array.Empty<LetterOffset>(), 5000, 500));
    }

    /// <summary>
    /// A list over the limit opens on its letters, each with the items up to the next letter or the end
    /// </summary>
    [Fact]
    public void AListOverTheLimitOpensOnItsLetters()
    {
        LetterOffset[] index = { new LetterOffset('#', 0), new LetterOffset('A', 4), new LetterOffset('M', 340), new LetterOffset('Z', 990) };

        Assert.Equal(
            new CarLetter[] { new CarLetter('#', 0, 4), new CarLetter('A', 4, 336), new CarLetter('M', 340, 650), new CarLetter('Z', 990, 11) },
            CarLetter.Split(index, 1001, 500));
    }

    /// <summary>
    /// The letters of a list in the order of its names start at the first name with each, without accents, with
    /// <c>#</c> for what is not a letter, and a name out of order stays with the letter before it
    /// </summary>
    [Fact]
    public void TheLettersOfNamesStartAtTheFirstNameWithEach()
    {
        string[] names = { "20th Century", "Acid Jazz", "Afrobeat", "Électronique", "Bebop", "Rock", "rap", "Zydeco", "Ålternative" };

        Assert.Equal(
            new LetterOffset[] { new LetterOffset('#', 0), new LetterOffset('A', 1), new LetterOffset('E', 3), new LetterOffset('R', 5), new LetterOffset('Z', 7) },
            CarLetter.IndexOf(names));
        Assert.Empty(CarLetter.IndexOf(Array.Empty<string>()));
    }

    /// <summary>
    /// A list goes whole while its items fit the budget, and is cut at the first item past it
    /// </summary>
    [Fact]
    public void AListIsCutAtTheFirstItemPastTheBudget()
    {
        int[] sizes = { 700, 700, 700, 700 };

        Assert.Equal(4, CarTransaction.Fit(sizes, 2800));
        Assert.Equal(3, CarTransaction.Fit(sizes, 2799));
        Assert.Equal(0, CarTransaction.Fit(sizes, 699));
        Assert.Equal(0, CarTransaction.Fit(Array.Empty<int>(), 0));
    }

    /// <summary>
    /// While a command of the car waits, the player stopped, starting, connecting or not yet listed is on its way, and
    /// a problem the user must solve is an error
    /// </summary>
    [Fact]
    public void ACommandOfTheCarWaitsForWhatPassesOnItsOwn()
    {
        PhoneProblem[] passing =
        {
            PhoneProblem.None, PhoneProblem.Connecting, PhoneProblem.PlayerStopped, PhoneProblem.PlayerStarting, PhoneProblem.ControlUnreachable,
            PhoneProblem.PhoneMissing,
        };
        PhoneProblem[] problems =
        {
            PhoneProblem.Unreachable, PhoneProblem.NoSource, PhoneProblem.Rejected, PhoneProblem.NoControl, PhoneProblem.ControlRejected,
            PhoneProblem.WaitingForOutput, PhoneProblem.WaitingForAccess,
        };

        foreach (PhoneProblem problem in passing)
        {
            Assert.Equal(CarState.Connecting, CarSession.Of(problem, true, false));
            Assert.Equal(CarState.Connecting, CarSession.Of(problem, true, true));
        }
        foreach (PhoneProblem problem in problems)
            Assert.Equal(CarState.Error, CarSession.Of(problem, true, false));
    }

    /// <summary>
    /// Without a command of the car, the player off is stopped unless LuxDSP is not reachable, and a player that runs
    /// shows connecting as on its way and any other problem as an error
    /// </summary>
    [Fact]
    public void WithoutACommandOnlyConnectingIsOnItsWay()
    {
        Assert.Equal(CarState.Stopped, CarSession.Of(PhoneProblem.PlayerStopped, false, false));
        Assert.Equal(CarState.Stopped, CarSession.Of(PhoneProblem.Connecting, false, false));
        Assert.Equal(CarState.Error, CarSession.Of(PhoneProblem.Unreachable, false, false));
        Assert.Equal(CarState.Connecting, CarSession.Of(PhoneProblem.None, false, true));
        Assert.Equal(CarState.Connecting, CarSession.Of(PhoneProblem.Connecting, false, true));
        Assert.Equal(CarState.Connecting, CarSession.Of(PhoneProblem.PlayerStarting, false, true));
        Assert.Equal(CarState.Error, CarSession.Of(PhoneProblem.PhoneMissing, false, true));
        Assert.Equal(CarState.Error, CarSession.Of(PhoneProblem.ControlUnreachable, false, true));
        Assert.Equal(CarState.Error, CarSession.Of(PhoneProblem.ControlRejected, false, true));
        Assert.Equal(CarState.Error, CarSession.Of(PhoneProblem.PlayerStopped, false, true));
        Assert.Equal(CarState.Stopped, CarSession.Of(PhoneProblem.WaitingForOutput, false, false));
    }

    #endregion
}
