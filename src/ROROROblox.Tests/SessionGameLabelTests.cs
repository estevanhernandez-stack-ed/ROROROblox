using System.Globalization;
using ROROROblox.App.History;
using ROROROblox.App.Localization;
using ROROROblox.Core;

namespace ROROROblox.Tests;

/// <summary>
/// A follow launch's history row says "Following a friend" in the language being shown, not the one
/// that was active when the account launched.
/// <para>
/// Until 2026-12-06 the launch wrote the label itself into <c>session-history.json</c> as the row's
/// game name. Seen on the live Turkish History frame the same day: every older follow row still read
/// "Following a friend" in English. New rows carry <see cref="LaunchSession.IsFollow"/> and no name;
/// rows already on disk are recognised by their stored text.
/// </para>
/// </summary>
[Collection("MutatesUiCulture")]
public class SessionGameLabelTests
{
    private const string Key = "Shell_History_FollowingAFriend";

    private static T Under<T>(string culture, Func<T> read)
    {
        var previous = TranslationSource.Instance.CurrentCulture;
        TranslationSource.Instance.CurrentCulture = new CultureInfo(culture);
        try { return read(); }
        finally { TranslationSource.Instance.CurrentCulture = previous; }
    }

    private static LaunchSession Row(string? game, bool isFollow = false, long? place = null) => new(
        Id: Guid.NewGuid(),
        AccountId: Guid.NewGuid(),
        AccountDisplayName: "Pokey",
        AccountAvatarUrl: null,
        GameName: game,
        PlaceId: place,
        IsPrivateServer: false,
        LaunchedAtUtc: DateTimeOffset.UtcNow,
        EndedAtUtc: null,
        OutcomeHint: null,
        IsFollow: isFollow);

    [Fact]
    public void AFollowRowWithNoName_ReadsTheLabel_InTheLanguageBeingShown()
    {
        var row = Row(game: null, isFollow: true);

        Assert.Equal("Following a friend", Under("", () => SessionGameLabel.For(row)));
        Assert.Equal("Bir arkadaşı takip ediyor", Under("tr", () => SessionGameLabel.For(row)));
        Assert.Equal("Mengikuti teman", Under("id", () => SessionGameLabel.For(row)));
    }

    [Fact]
    public void ARowAlreadyOnDisk_WithTheEnglishLabelStored_ReadsInTurkish()
    {
        // What every follow row written before the field looks like: the text, and no flag.
        var legacy = Row(game: "Following a friend");

        Assert.Equal("Bir arkadaşı takip ediyor", Under("tr", () => SessionGameLabel.For(legacy)));
    }

    [Fact]
    public void ARowAlreadyOnDisk_WithTheGermanLabelStored_ReadsInEnglish()
    {
        var legacy = Row(game: "Folgt einem Freund");

        Assert.Equal("Following a friend", Under("", () => SessionGameLabel.For(legacy)));
    }

    [Fact]
    public void TheStoredLabelOfEveryShippedLanguage_IsRecognised()
    {
        var stored = UiCulture.Candidates
            .Select(c => Under(c.CultureName, () => Loc.Get(Key)))
            .ToList();

        // Floor: nine languages with nine different labels. A catalog that fell back to English
        // would hand this test nine copies of one string and prove one case nine times.
        Assert.Equal(UiCulture.Candidates.Count, stored.Distinct(StringComparer.Ordinal).Count());

        foreach (var text in stored)
        {
            Assert.Equal("Following a friend", Under("", () => SessionGameLabel.For(Row(game: text))));
        }
    }

    [Fact]
    public void AFollowRowThatLearnedItsGame_ShowsTheGame()
    {
        var row = Row(game: "Pet Sim 99", isFollow: true, place: 8737899170);

        Assert.Equal("Pet Sim 99", Under("tr", () => SessionGameLabel.For(row)));
    }

    [Fact]
    public void AnOrdinaryGameName_IsLeftAlone()
    {
        Assert.Equal("Adopt Me!", Under("tr", () => SessionGameLabel.For(Row(game: "Adopt Me!", place: 920587237))));
        // Close to the label is not the label: only the exact stored text is a follow row.
        Assert.Equal("Following a friend 2", Under("tr", () => SessionGameLabel.For(Row(game: "Following a friend 2"))));
    }

    [Fact]
    public void ARowWithNoNameThatIsNotAFollow_StaysUnnamed()
    {
        // The page and the spoken name each supply their own "(unknown game)" for null.
        Assert.Null(SessionGameLabel.For(Row(game: null)));
        Assert.Null(SessionGameLabel.For(Row(game: "   ")));
    }
}
