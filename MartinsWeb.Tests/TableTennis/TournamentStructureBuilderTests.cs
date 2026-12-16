using MartinsWeb.TableTennis.Models;
using MartinsWeb.TableTennis.Services;

namespace MartinsWeb.Tests.TableTennis;

public class TournamentStructureBuilderTests
{
    // Real tournament (#9364, 76 games): 5 groups (5+4+4+4+4 players), then a play-off with
    // placement brackets for places 1-15, then a second group stage of 6 players. The Lipste-Vēvele
    // result is carried over from group A, so the last group misses that game (14 of 15).
    private static readonly TsGame[] Event9364 =
    [
        new(424540, 4480, 4302, 3, 0),
        new(424541, 100213, 4302, 3, 0),
        new(424542, 214, 4302, 3, 0),
        new(424543, 100414, 4480, 3, 0),
        new(424544, 100213, 100414, 3, 0),
        new(424545, 214, 100213, 3, 1),
        new(424546, 214, 100414, 3, 1),
        new(424547, 214, 4480, 3, 1),
        new(424548, 4480, 100213, 1, 3),
        new(424549, 4302, 100414, 0, 3),
        new(424550, 4064, 4478, 3, 0),
        new(424551, 4064, 4157, 3, 2),
        new(424552, 4064, 100085, 3, 2),
        new(424553, 4157, 100085, 3, 1),
        new(424554, 4478, 4157, 0, 3),
        new(424555, 100085, 4478, 3, 0),
        new(424556, 100130, 100198, 3, 0),
        new(424557, 5167, 100130, 1, 3),
        new(424558, 100198, 5167, 3, 1),
        new(424559, 2038, 100130, 3, 0),
        new(424560, 2038, 100198, 3, 0),
        new(424561, 2038, 5167, 3, 1),
        new(424562, 4634, 4871, 1, 3),
        new(424563, 895, 4871, 3, 0),
        new(424564, 10123, 4634, 1, 3),
        new(424565, 895, 10123, 3, 0),
        new(424566, 895, 4634, 3, 0),
        new(424567, 4871, 10123, 1, 3),
        new(424568, 206, 4479, 3, 1),
        new(424569, 206, 3014, 3, 1),
        new(424570, 4381, 4479, 3, 0),
        new(424571, 3014, 4381, 2, 3),
        new(424572, 206, 4381, 3, 0),
        new(424573, 4479, 3014, 3, 2),
        new(424574, 4157, 100130, 1, 3),
        new(424575, 206, 100085, 2, 3),
        new(424576, 100198, 895, 2, 3),
        new(424577, 2038, 10123, 3, 1),
        new(424578, 100414, 4381, 3, 2),
        new(424579, 4634, 100213, 0, 3),
        new(424580, 4479, 4064, 2, 3),
        new(424581, 214, 100130, 3, 0),
        new(424582, 100085, 895, 2, 3),
        new(424583, 2038, 100414, 3, 0),
        new(424584, 100213, 4064, 3, 1),
        new(424585, 214, 895, 3, 0),
        new(424586, 2038, 100213, 1, 3),
        new(424587, 214, 100213, 3, 1),
        new(424588, 895, 2038, 3, 0),
        new(424589, 100130, 100085, 0, 3),
        new(424590, 100414, 4064, 3, 0),
        new(424591, 100085, 100414, 0, 3),
        new(424592, 100130, 4064, 2, 3),
        new(424593, 206, 100198, 0, 3),
        new(424594, 10123, 4381, 0, 3),
        new(424595, 4634, 4479, 1, 3),
        new(424596, 4157, 100198, 1, 3),
        new(424597, 4381, 4479, 3, 2),
        new(424598, 100198, 4381, 3, 0),
        new(424599, 4157, 4479, 3, 0),
        new(424600, 10123, 4634, 3, 1),
        new(424601, 206, 10123, 3, 0),
        new(424602, 4302, 3014, 3, 0),
        new(424603, 5167, 4478, 3, 0),
        new(424604, 4480, 5167, 3, 2),
        new(424605, 4480, 3014, 3, 0),
        new(424606, 4480, 4478, 3, 0),
        new(424607, 4871, 4302, 3, 0),
        new(424608, 3014, 4871, 0, 3),
        new(424609, 4871, 5167, 0, 3),
        new(424610, 4302, 4478, 3, 2),
        new(424611, 3014, 5167, 3, 1),
        new(424612, 4478, 3014, 3, 0),
        new(424613, 4478, 4871, 0, 3),
        new(424614, 5167, 4302, 3, 1),
        new(424615, 4480, 4871, 0, 3)
    ];

    // player ids used below
    private const int Malvess = 214, Plaudis = 100213, Kostjucenko = 895, Bermans = 2038;
    private const int Bornakovs = 100130, Voitenko = 4064, Pridoroznijs = 100085, Upelniece = 100414;

    [Fact]
    public void FindsGroupsThenPlayoffThenGroups()
    {
        var s = TournamentStructureBuilder.Build(Event9364);

        Assert.Equal(3, s.Stages.Count);
        var groups = Assert.IsType<TsGroupStage>(s.Stages[0]);
        Assert.IsType<TsKnockoutStage>(s.Stages[1]);
        var lastGroups = Assert.IsType<TsGroupStage>(s.Stages[2]);

        Assert.Equal([5, 4, 4, 4, 4], groups.Groups.Select(g => g.Standings.Count));
        Assert.Equal([10, 6, 6, 6, 6], groups.Groups.Select(g => g.Games.Count));

        var last = Assert.Single(lastGroups.Groups);
        Assert.Equal(6, last.Standings.Count);
        Assert.Equal(14, last.Games.Count);
    }

    [Fact]
    public void GroupStandingsUseTwoPointsForWinOneForLoss()
    {
        var groupA = ((TsGroupStage)TournamentStructureBuilder.Build(Event9364).Stages[0]).Groups[0];

        var first = groupA.Standings[0];
        Assert.Equal(Malvess, first.PlayerId);   // 4 wins
        Assert.Equal(8, first.Points);
        Assert.Equal(Plaudis, groupA.Standings[1].PlayerId);
    }

    [Fact]
    public void PlayoffIsSplitIntoPlacementBrackets()
    {
        var ko = (TsKnockoutStage)TournamentStructureBuilder.Build(Event9364).Stages[1];

        var main = ko.Trees[0];
        Assert.Equal("Main bracket", main.Title);
        Assert.Equal(4, main.RoundCount);             // round of 16 → final
        Assert.Equal(14, main.Matches.Count);
        Assert.Equal(Malvess, main.WinnerId);
        Assert.Equal(1, main.FirstPlace);

        var third = ko.Trees[1];                      // semi-final losers
        Assert.Equal("Places 3–4", third.Title);
        Assert.Equal(Kostjucenko, third.WinnerId);

        var fifth = ko.Trees[2];                      // quarter-final losers
        Assert.Equal("Places 5–8", fifth.Title);
        Assert.Equal(3, fifth.Matches.Count);

        Assert.Equal("Places 7–8", ko.Trees[3].Title);
        Assert.Equal("Places 9–15", ko.Trees[4].Title);
    }

    [Fact]
    public void FinalPlacesComeFromTheBrackets()
    {
        var s = TournamentStructureBuilder.Build(Event9364);

        Assert.Equal("1", s.FinalPlaces[Malvess]);
        Assert.Equal("2", s.FinalPlaces[Plaudis]);
        Assert.Equal("3", s.FinalPlaces[Kostjucenko]);
        Assert.Equal("4", s.FinalPlaces[Bermans]);
        Assert.Equal("5", s.FinalPlaces[Upelniece]);
        Assert.Equal("6", s.FinalPlaces[Pridoroznijs]);
        Assert.Equal("7", s.FinalPlaces[Voitenko]);
        Assert.Equal("8", s.FinalPlaces[Bornakovs]);
    }

    [Fact]
    public void EveryGameGetsALabel()
    {
        var s = TournamentStructureBuilder.Build(Event9364);

        Assert.Equal(Event9364.Length, s.GameLabels.Count);
        Assert.Equal("Stage 1 · Groups · Group A", s.GameLabels[424540]);
        Assert.Equal("Main bracket · Final", s.GameLabels[424587]);
    }
}
