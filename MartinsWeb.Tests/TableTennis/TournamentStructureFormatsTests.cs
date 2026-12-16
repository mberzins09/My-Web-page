using MartinsWeb.TableTennis.Models;
using MartinsWeb.TableTennis.Services;

namespace MartinsWeb.Tests.TableTennis;

/// <summary>Real tournaments the first version got wrong (see TournamentStructureBuilder).</summary>
public class TournamentStructureFormatsTests
{
    // #9286 (API): 6 groups, then a main bracket of 12 and a REPECHAGE bracket for 3rd place: quarter-final
    // losers play round-1 losers, their winners meet the semi-final losers. The same again for the groups'
    // 3rd-4th and 5th-6th places.
    private static readonly TsGame[] Event9286 =
    [
        new(418966, 4644, 1936, 0, 3),
        new(418967, 176, 1936, 3, 0),
        new(418968, 176, 4644, 3, 0),
        new(418969, 4717, 1936, 3, 0),
        new(418970, 1963, 4717, 0, 3),
        new(418971, 176, 4717, 3, 0),
        new(418972, 1963, 4644, 3, 2),
        new(418973, 4717, 4644, 3, 0),
        new(418974, 1936, 1963, 3, 0),
        new(418975, 176, 1963, 3, 0),
        new(418976, 1137, 4643, 3, 0),
        new(418977, 3, 4845, 2, 3),
        new(418978, 1137, 3830, 3, 0),
        new(418979, 1137, 3, 3, 0),
        new(418980, 4643, 4845, 0, 3),
        new(418981, 3830, 4643, 3, 0),
        new(418982, 4845, 3830, 3, 1),
        new(418983, 1137, 4845, 3, 1),
        new(418984, 3830, 3, 2, 3),
        new(418985, 3, 4643, 3, 0),
        new(418986, 209, 100351, 3, 0),
        new(418987, 209, 100194, 3, 0),
        new(418988, 4846, 4719, 3, 0),
        new(418989, 100351, 100194, 0, 3),
        new(418990, 3934, 209, 3, 1),
        new(418991, 4846, 100194, 3, 0),
        new(418992, 4719, 209, 0, 3),
        new(418993, 4846, 209, 3, 0),
        new(418994, 100194, 3934, 1, 3),
        new(418995, 100194, 4719, 3, 1),
        new(418996, 4719, 100351, 3, 0),
        new(418997, 4846, 3934, 3, 1),
        new(418998, 4846, 100351, 3, 0),
        new(418999, 3934, 4719, 3, 1),
        new(419000, 100351, 3934, 0, 3),
        new(419001, 569, 4858, 3, 0),
        new(419002, 4715, 4858, 3, 0),
        new(419003, 2160, 210, 0, 3),
        new(419004, 4849, 2160, 3, 1),
        new(419005, 4715, 4849, 3, 1),
        new(419006, 2160, 569, 0, 3),
        new(419007, 4858, 2160, 3, 0),
        new(419008, 4715, 569, 3, 1),
        new(419009, 210, 4858, 3, 0),
        new(419010, 210, 569, 0, 3),
        new(419011, 4715, 2160, 3, 1),
        new(419012, 4715, 210, 3, 0),
        new(419013, 4849, 210, 0, 3),
        new(419014, 569, 4849, 2, 3),
        new(419015, 4858, 4849, 1, 3),
        new(419016, 126, 474, 3, 0),
        new(419017, 49, 4272, 3, 0),
        new(419018, 10132, 126, 0, 3),
        new(419019, 474, 10132, 3, 1),
        new(419020, 49, 10132, 3, 0),
        new(419021, 4272, 126, 0, 3),
        new(419022, 49, 126, 3, 2),
        new(419023, 4272, 474, 3, 1),
        new(419024, 10132, 4272, 0, 3),
        new(419025, 49, 474, 3, 0),
        new(419026, 4847, 4272, 0, 3),
        new(419027, 4847, 10132, 3, 1),
        new(419028, 126, 4847, 3, 0),
        new(419029, 474, 4847, 3, 1),
        new(419030, 49, 4847, 3, 0),
        new(419031, 184, 100237, 3, 0),
        new(419032, 3057, 4332, 3, 0),
        new(419033, 1179, 100223, 2, 3),
        new(419034, 4332, 100237, 3, 2),
        new(419035, 184, 4332, 3, 1),
        new(419036, 100237, 100223, 0, 3),
        new(419037, 3057, 1179, 3, 0),
        new(419038, 184, 100223, 3, 1),
        new(419039, 4332, 1179, 0, 3),
        new(419040, 184, 3057, 3, 2),
        new(419041, 1179, 100237, 3, 2),
        new(419042, 100223, 4332, 3, 0),
        new(419043, 100237, 3057, 0, 3),
        new(419044, 184, 1179, 3, 1),
        new(419045, 100223, 3057, 0, 3),
        new(419046, 3934, 3057, 3, 2),
        new(419047, 49, 4845, 3, 0),
        new(419048, 4717, 184, 0, 3),
        new(419049, 126, 569, 0, 3),
        new(419050, 176, 3934, 3, 0),
        new(419051, 49, 4715, 0, 3),
        new(419052, 4846, 184, 0, 3),
        new(419053, 569, 1137, 0, 3),
        new(419054, 176, 4715, 3, 0),
        new(419055, 184, 1137, 1, 3),
        new(419056, 176, 1137, 3, 1),
        new(419057, 569, 3057, 3, 1),
        new(419058, 4846, 4845, 3, 0),
        new(419059, 49, 4717, 3, 1),
        new(419060, 3934, 126, 1, 3),
        new(419061, 569, 4846, 1, 3),
        new(419062, 49, 126, 0, 3),
        new(419063, 4715, 4846, 3, 2),
        new(419064, 184, 126, 3, 0),
        new(419065, 4715, 184, 3, 1),
        new(419066, 4846, 126, 3, 0),
        new(419067, 4717, 3934, 3, 0),
        new(419068, 3057, 4717, 3, 2),
        new(419069, 100194, 1179, 1, 3),
        new(419070, 4272, 3830, 3, 0),
        new(419071, 1963, 100223, 0, 3),
        new(419072, 474, 4849, 0, 3),
        new(419073, 1936, 1179, 3, 2),
        new(419074, 4272, 210, 3, 0),
        new(419075, 209, 100223, 1, 3),
        new(419076, 4849, 3, 1, 3),
        new(419077, 1936, 4272, 2, 3),
        new(419078, 100223, 3, 1, 3),
        new(419079, 4272, 3, 3, 2),
        new(419080, 4849, 100194, 3, 2),
        new(419081, 209, 3830, 3, 2),
        new(419082, 210, 1963, 1, 3),
        new(419083, 1179, 474, 3, 0),
        new(419084, 4849, 209, 3, 2),
        new(419085, 1963, 1179, 2, 3),
        new(419086, 1936, 4849, 3, 1),
        new(419087, 100223, 1179, 2, 3),
        new(419088, 1936, 1179, 3, 2),
        new(419089, 4849, 100223, 3, 2),
        new(419090, 209, 1963, 3, 1),
        new(419091, 100194, 3830, 0, 3),
        new(419092, 210, 474, 3, 2),
        new(419093, 3830, 210, 0, 3),
        new(419094, 100194, 474, 3, 1),
        new(419095, 100351, 100237, 0, 3),
        new(419096, 10132, 2160, 1, 3),
        new(419097, 4644, 100237, 0, 3),
        new(419098, 4847, 4858, 1, 3),
        new(419099, 4719, 4332, 2, 3),
        new(419100, 2160, 4643, 3, 1),
        new(419101, 100237, 4858, 1, 3),
        new(419102, 4332, 2160, 3, 0),
        new(419103, 4858, 4332, 3, 0),
        new(419104, 4643, 100351, 3, 0),
        new(419105, 4644, 10132, 3, 2),
        new(419106, 4643, 4719, 0, 3),
        new(419107, 4847, 4644, 3, 2),
        new(419108, 100237, 4719, 0, 3),
        new(419109, 2160, 4847, 1, 3),
        new(419110, 4719, 4847, 3, 1),
        new(419111, 100237, 2160, 1, 3),
        new(419112, 4643, 4644, 2, 3),
        new(419113, 100351, 10132, 0, 3)
    ];

    // #7341 (old desktop import, no stored order): 6 groups whose games are interleaved round by round,
    // a main bracket whose quarter-final Reinholds-Pavlovs is stored after the final, placement brackets
    // for every place, and a consolation bracket for places 13-26.
    private static readonly TsGame[] Event7341 =
    [
        new(323626, 937, 3925, 3, 0),
        new(323627, 43, 3522, 3, 0),
        new(323628, 176, 5133, 3, 2),
        new(323629, 160, 469, 3, 0),
        new(323630, 884, 4226, 3, 0),
        new(323631, 4097, 177, 0, 3),
        new(323632, 87, 1055, 0, 3),
        new(323633, 3057, 992, 0, 3),
        new(323634, 3934, 1530, 0, 3),
        new(323635, 1973, 4031, 3, 1),
        new(323636, 3620, 4146, 3, 1),
        new(323637, 2140, 177, 3, 0),
        new(323638, 937, 1055, 3, 0),
        new(323639, 43, 992, 3, 1),
        new(323640, 176, 1530, 3, 1),
        new(323641, 170, 4031, 3, 0),
        new(323642, 181, 4146, 3, 0),
        new(323643, 438, 4097, 3, 1),
        new(323644, 3925, 87, 3, 1),
        new(323645, 3522, 3057, 2, 3),
        new(323646, 5133, 3934, 3, 0),
        new(323647, 469, 1973, 0, 3),
        new(323648, 4226, 3620, 0, 3),
        new(323649, 2140, 4097, 3, 0),
        new(323650, 937, 87, 3, 1),
        new(323651, 43, 3057, 3, 0),
        new(323652, 177, 438, 3, 1),
        new(323653, 1055, 3925, 3, 0),
        new(323654, 992, 3522, 3, 0),
        new(323655, 1530, 5133, 1, 3),
        new(323656, 170, 1973, 3, 0),
        new(323657, 181, 3620, 3, 0),
        new(323658, 4031, 160, 2, 3),
        new(323659, 4146, 884, 1, 3),
        new(323660, 170, 160, 3, 0),
        new(323661, 181, 884, 3, 0),
        new(323662, 4031, 469, 3, 0),
        new(323663, 4146, 4226, 3, 0),
        new(323664, 170, 469, 3, 0),
        new(323665, 181, 4226, 3, 0),
        new(323666, 160, 1973, 2, 3),
        new(323667, 884, 3620, 3, 0),
        new(323668, 2140, 438, 3, 1),
        new(323669, 176, 3934, 3, 1),
        new(323670, 177, 5133, 3, 1),
        new(323671, 43, 884, 3, 0),
        new(323672, 1973, 176, 0, 3),
        new(323673, 992, 1055, 2, 3),
        new(323674, 170, 177, 3, 0),
        new(323675, 2140, 176, 3, 2),
        new(323676, 1055, 181, 0, 3),
        new(323677, 170, 43, 3, 0),
        new(323678, 2140, 181, 1, 3),
        new(323679, 170, 181, 3, 0),
        new(323680, 43, 2140, 1, 3),
        new(323681, 177, 937, 0, 3),
        new(323682, 176, 1055, 3, 0),
        new(323683, 937, 176, 3, 2),
        new(323684, 177, 1055, 3, 0),
        new(323685, 5133, 884, 0, 3),
        new(323686, 1973, 992, 1, 3),
        new(323687, 884, 992, 0, 3),
        new(323688, 5133, 1973, 3, 0),
        new(323689, 43, 937, 3, 1),
        new(323692, 4097, 3934, 3, 0),
        new(323693, 3057, 4146, 3, 1),
        new(323694, 469, 3925, 0, 3),
        new(323695, 438, 4226, 3, 0),
        new(323696, 4031, 1530, 0, 3),
        new(323697, 3522, 87, 3, 1),
        new(323698, 160, 4097, 1, 3),
        new(323699, 3057, 3925, 1, 3),
        new(323700, 438, 1530, 0, 3),
        new(323701, 3522, 3620, 1, 3),
        new(323702, 4097, 3925, 1, 3),
        new(323703, 1530, 3620, 2, 3),
        new(323704, 3925, 3620, 0, 3),
        new(323705, 4097, 1530, 1, 3),
        new(323706, 438, 3522, 3, 0),
        new(323707, 160, 438, 1, 3),
        new(323708, 4146, 469, 3, 2),
        new(323709, 4226, 4031, 0, 3),
        new(323710, 3934, 4146, 1, 3),
        new(323711, 4031, 87, 1, 3),
        new(323712, 4146, 87, 3, 1),
        new(323713, 3934, 4031, 2, 3),
        new(323714, 469, 4226, 1, 3)
    ];

    // #5775 (old, play-off only): a full 16-player bracket with every place played. Four round-of-16 games
    // (240917-240920) are stored AFTER all the placement games for places 9-16.
    private static readonly TsGame[] Event5775PlayOff =
    [
        new(240890, 193, 47, 1, 3),
        new(240891, 34, 675, 3, 0),
        new(240892, 199, 527, 3, 0),
        new(240893, 590, 159, 2, 3),
        new(240894, 454, 634, 3, 0),
        new(240895, 579, 1492, 1, 3),
        new(240896, 47, 34, 3, 0),
        new(240897, 199, 159, 3, 2),
        new(240898, 454, 1492, 3, 1),
        new(240899, 47, 199, 1, 3),
        new(240900, 454, 199, 2, 3),
        new(240901, 1492, 47, 3, 1),
        new(240902, 634, 579, 3, 1),
        new(240903, 34, 159, 1, 3),
        new(240904, 579, 34, 3, 1),
        new(240905, 377, 886, 3, 0),
        new(240906, 78, 160, 1, 3),
        new(240907, 193, 675, 3, 0),
        new(240908, 527, 590, 1, 3),
        new(240909, 377, 160, 3, 0),
        new(240910, 193, 590, 3, 0),
        new(240911, 377, 193, 0, 3),
        new(240912, 160, 590, 3, 1),
        new(240913, 886, 78, 3, 1),
        new(240914, 675, 527, 1, 3),
        new(240915, 886, 527, 2, 3),
        new(240916, 78, 675, 1, 3),
        new(240917, 454, 377, 3, 0),
        new(240918, 886, 634, 0, 3),
        new(240919, 579, 78, 3, 1),
        new(240920, 160, 1492, 2, 3)
    ];

    private const int SvikisJ = 176, SvikisE = 184, Luigemaa = 1137, Pirnpuu = 4715, Somer = 4846, Pavare = 126;
    private const int Ozols = 199, Jankovskis = 454, Naglis = 377, Dobrisko = 634, Miculis = 886, Bergs = 193;
    private const int Kartuzovs = 170, Vasiljevs = 181, Reinholds = 43, Pavlovs = 937, Rudnikovs = 2140, Guds = 3620;

    [Fact]
    public void RepechageBracketDecidesThirdPlace()
    {
        var s = TournamentStructureBuilder.Build(Event9286, ordered: true);
        var ko = Assert.IsType<TsKnockoutStage>(s.Stages[1]);

        var main = ko.Trees[0];
        Assert.Equal("Main bracket", main.Title);
        Assert.Equal(11, main.Matches.Count);
        Assert.Equal(SvikisJ, main.WinnerId);

        var repechage = ko.Trees[1];
        Assert.Equal("Places 3–12", repechage.Title);
        Assert.Equal(9, repechage.Matches.Count);
        Assert.Equal(Pirnpuu, repechage.WinnerId);
        // semi-final losers join in round 3
        Assert.Contains(repechage.Matches, m => m.Round == 3 && m.Game.Has(Pirnpuu));

        Assert.Equal("1", s.FinalPlaces[SvikisJ]);
        Assert.Equal("2", s.FinalPlaces[Luigemaa]);
        Assert.Equal("3", s.FinalPlaces[Pirnpuu]);
        Assert.Equal("4", s.FinalPlaces[SvikisE]);
        Assert.Equal("5", s.FinalPlaces[Somer]);
        Assert.Equal("6", s.FinalPlaces[Pavare]);
    }

    [Fact]
    public void OldTournamentFindsInterleavedGroups()
    {
        var s = TournamentStructureBuilder.Build(Event7341, ordered: false);

        Assert.Equal(2, s.Stages.Count);
        var groups = Assert.IsType<TsGroupStage>(s.Stages[0]);
        Assert.Equal([4, 4, 4, 4, 5, 5], groups.Groups.Select(g => g.Standings.Count).Order());
        Assert.All(groups.Groups, g => Assert.Equal(g.Standings.Count * (g.Standings.Count - 1) / 2, g.Games.Count));
    }

    [Fact]
    public void OldTournamentPutsLateStoredQuarterFinalIntoMainBracket()
    {
        var s = TournamentStructureBuilder.Build(Event7341, ordered: false);
        var ko = Assert.IsType<TsKnockoutStage>(s.Stages[1]);

        var main = ko.Trees[0];
        Assert.Equal("Main bracket", main.Title);
        Assert.Equal(Kartuzovs, main.WinnerId);
        Assert.Contains(main.Matches, m => m.Game.Has(Reinholds) && m.Game.Has(Pavlovs) && m.Round < main.RoundCount - 1);

        Assert.Equal("1", s.FinalPlaces[Kartuzovs]);
        Assert.Equal("2", s.FinalPlaces[Vasiljevs]);
        Assert.Equal("3", s.FinalPlaces[Rudnikovs]);
        Assert.Equal("4", s.FinalPlaces[Reinholds]);
        Assert.Equal("5", s.FinalPlaces[Pavlovs]);
        Assert.Equal("13", s.FinalPlaces[Guds]);   // consolation bracket of the groups' 3rd-5th
    }

    [Fact]
    public void OldTournamentPutsLateStoredFirstRoundIntoMainBracket()
    {
        var s = TournamentStructureBuilder.Build([.. Event5775PlayOff], ordered: false);

        var ko = Assert.IsType<TsKnockoutStage>(Assert.Single(s.Stages));
        var main = ko.Trees[0];
        Assert.Equal("Main bracket", main.Title);
        Assert.Equal(4, main.RoundCount);
        Assert.Equal(15, main.Matches.Count);
        Assert.Equal(Ozols, main.WinnerId);
        Assert.Contains(main.Matches, m => m.Round == 1 && m.Game.Has(Jankovskis) && m.Game.Has(Naglis));
        Assert.Contains(main.Matches, m => m.Round == 1 && m.Game.Has(Dobrisko) && m.Game.Has(Miculis));

        Assert.Equal("1", s.FinalPlaces[Ozols]);
        Assert.Equal("2", s.FinalPlaces[Jankovskis]);
        Assert.Equal("9", s.FinalPlaces[Bergs]);      // placement bracket of the round-of-16 losers
        Assert.Equal("10", s.FinalPlaces[Naglis]);
    }
}
