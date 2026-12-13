using LuxDroid.Core;

namespace LuxDroid.Tests;

/// <summary>
/// The tree of the car: its tabs, the lists of the library, the ids of its items and the letters of a long list
/// </summary>
public class CarBrowseTests
{
    #region Public methods

    /// <summary>
    /// The tabs are the four of the Home of the app, in its order
    /// </summary>
    [Fact]
    public void TheTabsAreTheFourOfHome()
    {
        Assert.Equal(new CarNode[] { CarNode.Library, CarNode.Favorites, CarNode.Recents, CarNode.ServicesAndRadio }, CarTree.Tabs());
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

    #endregion
}
