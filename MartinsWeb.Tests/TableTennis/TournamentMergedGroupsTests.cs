using MartinsWeb.TableTennis.Models;
using MartinsWeb.TableTennis.Services;

namespace MartinsWeb.Tests.TableTennis;

/// <summary>
/// The "merged groups" system of the Rēzekne / Preiļi organizers: no play-off - after the groups the top two
/// of group A and of group H form a new group, taking their game from A / H along (3rd-4th the same); the next
/// stage merges halves of those groups again, and so on.
/// </summary>
public class TournamentMergedGroupsTests
{
    // #9346 (API): 8 groups of 4, then three stages of 8 merged groups of 4 (4 new games + 2 carried each).
    // One walkover in stage 4 (Titarenko - Jedušs is not stored).
    private static readonly TsGame[] Event9346 =
    [
        new(423133, 122, 100388, 3, 0),
        new(423134, 1764, 100388, 3, 0),
        new(423135, 2253, 1764, 2, 3),
        new(423136, 122, 1764, 3, 0),
        new(423137, 100388, 2253, 0, 3),
        new(423138, 122, 2253, 3, 0),
        new(423139, 54, 984, 3, 0),
        new(423140, 54, 100034, 3, 0),
        new(423141, 984, 2083, 0, 3),
        new(423142, 100034, 984, 0, 3),
        new(423143, 54, 2083, 3, 0),
        new(423144, 2083, 100034, 3, 0),
        new(423145, 3830, 1149, 3, 0),
        new(423146, 10436, 3830, 0, 3),
        new(423147, 42, 1149, 3, 0),
        new(423148, 42, 10436, 3, 0),
        new(423149, 42, 3830, 3, 0),
        new(423150, 1149, 10436, 3, 0),
        new(423151, 2016, 3526, 3, 0),
        new(423152, 2016, 3196, 3, 0),
        new(423153, 1518, 3196, 3, 0),
        new(423154, 3526, 1518, 0, 3),
        new(423155, 2016, 1518, 3, 0),
        new(423156, 3196, 3526, 3, 1),
        new(423157, 4332, 100020, 3, 0),
        new(423158, 604, 4332, 3, 1),
        new(423159, 600, 4332, 3, 0),
        new(423160, 600, 100020, 3, 0),
        new(423161, 100020, 604, 1, 3),
        new(423162, 600, 604, 3, 1),
        new(423163, 5166, 4521, 3, 0),
        new(423164, 5166, 1516, 3, 0),
        new(423165, 5166, 742, 0, 3),
        new(423166, 742, 1516, 3, 1),
        new(423167, 4521, 742, 0, 3),
        new(423168, 1516, 4521, 3, 1),
        new(423169, 126, 4853, 3, 0),
        new(423170, 126, 1962, 3, 0),
        new(423171, 4146, 1962, 3, 0),
        new(423172, 4853, 4146, 0, 3),
        new(423173, 1962, 4853, 2, 3),
        new(423174, 126, 4146, 2, 3),
        new(423175, 289, 4545, 3, 0),
        new(423176, 289, 2586, 3, 1),
        new(423177, 423, 2586, 3, 0),
        new(423178, 289, 423, 1, 3),
        new(423179, 4545, 423, 1, 3),
        new(423180, 2586, 4545, 0, 3),
        new(423181, 122, 289, 3, 1),
        new(423182, 1764, 423, 1, 3),
        new(423183, 122, 423, 3, 0),
        new(423184, 289, 1764, 3, 0),
        new(423185, 54, 126, 3, 1),
        new(423186, 2083, 4146, 0, 3),
        new(423187, 126, 2083, 3, 0),
        new(423188, 54, 4146, 3, 0),
        new(423189, 3830, 742, 1, 3),
        new(423190, 42, 5166, 3, 0),
        new(423191, 5166, 3830, 3, 2),
        new(423192, 42, 742, 2, 3),
        new(423193, 1518, 600, 0, 3),
        new(423194, 2016, 604, 3, 1),
        new(423195, 2016, 600, 3, 1),
        new(423196, 604, 1518, 2, 3),
        new(423197, 2253, 2586, 3, 0),
        new(423198, 100388, 4545, 0, 3),
        new(423199, 2253, 4545, 3, 0),
        new(423200, 2586, 100388, 3, 1),
        new(423201, 984, 1962, 3, 0),
        new(423202, 100034, 4853, 1, 3),
        new(423203, 1962, 100034, 3, 0),
        new(423204, 984, 4853, 3, 0),
        new(423205, 10436, 1516, 1, 3),
        new(423206, 1149, 4521, 3, 0),
        new(423207, 1149, 1516, 1, 3),
        new(423208, 4521, 10436, 3, 1),
        new(423209, 3196, 100020, 3, 0),
        new(423210, 3526, 4332, 1, 3),
        new(423211, 3196, 4332, 3, 0),
        new(423212, 100020, 3526, 2, 3),
        new(423213, 122, 600, 3, 1),
        new(423214, 423, 2016, 0, 3),
        new(423215, 122, 2016, 3, 0),
        new(423216, 600, 423, 3, 1),
        new(423217, 54, 42, 3, 0),
        new(423218, 4146, 742, 2, 3),
        new(423219, 54, 742, 3, 0),
        new(423220, 42, 4146, 3, 0),
        new(423221, 289, 604, 3, 0),
        new(423222, 1764, 1518, 0, 3),
        new(423223, 289, 1518, 3, 1),
        new(423224, 604, 1764, 3, 1),
        new(423225, 2083, 5166, 1, 3),
        new(423226, 126, 3830, 1, 3),
        new(423227, 3830, 2083, 3, 0),
        new(423228, 126, 5166, 0, 3),
        new(423229, 2253, 3196, 1, 3),
        new(423230, 2253, 4332, 3, 0),
        new(423231, 4545, 3196, 1, 3),
        new(423232, 4332, 4545, 3, 1),
        new(423233, 984, 1149, 3, 0),
        new(423234, 1149, 4853, 3, 0),
        new(423235, 4853, 1516, 0, 3),
        new(423236, 984, 1516, 3, 0),
        new(423237, 100020, 100388, 0, 3),
        new(423238, 100388, 3526, 0, 3),
        new(423239, 2586, 100020, 3, 2),
        new(423240, 2586, 3526, 2, 3),
        new(423241, 10436, 100034, 3, 2),
        new(423242, 100034, 4521, 1, 3),
        new(423243, 1962, 10436, 3, 2),
        new(423244, 1962, 4521, 2, 3),
        new(423245, 3526, 1962, 1, 3),
        new(423246, 2586, 4521, 3, 2),
        new(423247, 3526, 4521, 0, 3),
        new(423248, 1962, 2586, 3, 1),
        new(423249, 100388, 10436, 3, 0),
        new(423250, 100020, 10436, 3, 1),
        new(423251, 100388, 100034, 2, 3),
        new(423252, 100034, 100020, 3, 2),
        new(423253, 1516, 2253, 2, 3),
        new(423254, 3196, 1516, 3, 0),
        new(423255, 2253, 984, 3, 0),
        new(423256, 3196, 984, 3, 2),
        new(423257, 4332, 4853, 3, 1),
        new(423258, 4545, 1149, 3, 0),
        new(423259, 4853, 4545, 0, 3),
        new(423260, 4332, 1149, 2, 3),
        new(423261, 289, 3830, 3, 2),
        new(423262, 1518, 5166, 0, 3),
        new(423263, 289, 5166, 3, 0),
        new(423264, 1764, 126, 0, 3),
        new(423265, 604, 2083, 0, 3),
        new(423266, 604, 126, 0, 3),
        new(423267, 2083, 1764, 0, 3),
        new(423268, 122, 742, 3, 1),
        new(423269, 2016, 54, 3, 2),
        new(423270, 122, 54, 3, 0),
        new(423271, 742, 2016, 2, 3),
        new(423272, 600, 4146, 3, 1),
        new(423273, 423, 42, 1, 3),
        new(423274, 600, 42, 0, 3),
        new(423275, 4146, 423, 3, 1)
    ];

    private const int Gedroics = 122, Aleksejevs = 2016, Prodan = 4521, Stucers = 100034, Volminskis = 10436;

    [Fact]
    public void EveryStageIsMergedGroups()
    {
        var s = TournamentStructureBuilder.Build(Event9346, ordered: true, mergedGroups: true);

        Assert.Equal(4, s.Stages.Count);
        var stages = s.Stages.Select(st => Assert.IsType<TsGroupStage>(st)).ToList();
        Assert.All(stages, st => Assert.Equal(8, st.Groups.Count));
        Assert.All(stages[0].Groups, g => Assert.Empty(g.CarriedOver));
        Assert.All(stages.Skip(1).SelectMany(st => st.Groups), g => Assert.Equal(2, g.CarriedOver.Count));
    }

    [Fact]
    public void FinalPlacesFollowTheHalves()
    {
        var s = TournamentStructureBuilder.Build(Event9346, ordered: true, mergedGroups: true);

        Assert.Equal(32, s.FinalPlaces.Count);
        Assert.Equal("1", s.FinalPlaces[Gedroics]);       // won the "top of top of top" group
        Assert.Equal("2", s.FinalPlaces[Aleksejevs]);
        Assert.Equal("25", s.FinalPlaces[Prodan]);        // won the group for places 25-28
        Assert.Equal("29", s.FinalPlaces[Stucers]);
        Assert.Equal("32", s.FinalPlaces[Volminskis]);
        Assert.Contains(((TsGroupStage)s.Stages[3]).Groups, g => g.Name.EndsWith("places 1–4") && g.Standings[0].PlayerId == Gedroics);
    }

    [Fact]
    public void CrossoverPlayOffStaysABracketElsewhere()
    {
        // Groups A (1-4) and B (5-8); semi-finals A1-B2, B1-A2, then final + 3rd place - the same shape
        // as a merged group of A1, A2, B1, B2, but a bracket when the organizer doesn't play merged groups.
        TsGame[] games =
        [
            new(1, 1, 2, 3, 0), new(2, 3, 4, 3, 0), new(3, 1, 3, 3, 0), new(4, 2, 4, 3, 0), new(5, 1, 4, 3, 0), new(6, 2, 3, 3, 0),
            new(7, 5, 6, 3, 0), new(8, 7, 8, 3, 0), new(9, 5, 7, 3, 0), new(10, 6, 8, 3, 0), new(11, 5, 8, 3, 0), new(12, 6, 7, 3, 0),
            new(13, 1, 6, 3, 1), new(14, 5, 2, 3, 1),
            new(15, 1, 5, 3, 2), new(16, 6, 2, 3, 0),
        ];

        var plain = TournamentStructureBuilder.Build(games, ordered: true);
        var ko = Assert.IsType<TsKnockoutStage>(plain.Stages[1]);
        Assert.Equal(1, ko.Trees[0].WinnerId);

        var merged = TournamentStructureBuilder.Build(games, ordered: true, mergedGroups: true);
        Assert.IsType<TsGroupStage>(merged.Stages[1]);
    }

    [Theory]
    [InlineData("Rēzeknes pilsētas 2026.-2027. gada sezonas kausa izcīņa 3. kārta", true)]
    [InlineData("Preiļu novada atklātais individuālais čempionāts galda tenisā - 3.kārta", true)]
    [InlineData("GTK Namejs reitinga turnīri", false)]
    public void OrganizersByName(string name, bool expected) =>
        Assert.Equal(expected, TournamentStructureBuilder.UsesMergedGroups(name));
}
