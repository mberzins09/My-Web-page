namespace MartinsWeb.TableTennis.Models
{
    // ════════════════════════════════════════════════════════════════════════
    //  Structure of one tournament (groups / play-off brackets), rebuilt from
    //  its stored games by TournamentStructureBuilder.
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>One stored game: players and sets. Id order = the order the import stored them in.</summary>
    public sealed record TsGame(int Id, int P1, int P2, int S1, int S2)
    {
        public int  Winner => S1 > S2 ? P1 : P2;
        public int  Loser  => S1 > S2 ? P2 : P1;
        public bool Has(int playerId) => P1 == playerId || P2 == playerId;
        public int  Opponent(int playerId) => P1 == playerId ? P2 : P1;
    }

    public sealed class TsStructure
    {
        public List<TsStage> Stages { get; } = [];

        /// <summary>Where each game was played: "Group B", "Main bracket · Semi-finals", ...</summary>
        public Dictionary<int, string> GameLabels { get; } = [];

        /// <summary>Final place of a player when the brackets decide it: "1", "3", "5–8".</summary>
        public Dictionary<int, string> FinalPlaces { get; } = [];

        /// <summary>Numeric sort key for <see cref="FinalPlaces"/> (lower = better).</summary>
        public Dictionary<int, int> FinalPlaceOrder { get; } = [];
    }

    public abstract class TsStage
    {
        public int    Number { get; set; }
        public string Title  { get; set; } = "";
    }

    // ── Groups ──────────────────────────────────────────────────────────────

    public sealed class TsGroupStage : TsStage
    {
        public List<TsGroup> Groups { get; } = [];
    }

    public sealed class TsGroup
    {
        public string Name { get; set; } = "";

        /// <summary>Games played in this group.</summary>
        public List<TsGame> Games { get; } = [];

        /// <summary>Results from an earlier group stage between players of this group, counted here again (shown with *).</summary>
        public List<TsGame> CarriedOver { get; } = [];

        public IEnumerable<TsGame> AllGames => Games.Concat(CarriedOver);
        public bool IsCarriedOver(TsGame g) => CarriedOver.Contains(g);

        /// <summary>Players in finishing order (place 1 first).</summary>
        public List<TsGroupStanding> Standings { get; } = [];

        /// <summary>The game between two players of this group, if it is stored.</summary>
        public TsGame? GameBetween(int a, int b) =>
            AllGames.FirstOrDefault(g => (g.P1 == a && g.P2 == b) || (g.P1 == b && g.P2 == a));
    }

    public sealed class TsGroupStanding
    {
        public int PlayerId { get; set; }
        public int Place    { get; set; }
        public int Wins     { get; set; }
        public int Losses   { get; set; }
        public int SetsWon  { get; set; }
        public int SetsLost { get; set; }

        /// <summary>LGTF group points: 2 for a win, 1 for a loss.</summary>
        public int Points => Wins * 2 + Losses;
    }

    // ── Play-off brackets ───────────────────────────────────────────────────

    public sealed class TsKnockoutStage : TsStage
    {
        public List<TsTree> Trees { get; } = [];
    }

    public sealed class TsTree
    {
        public string Title { get; set; } = "";

        /// <summary>Places this bracket decides, when known (1-based, inclusive).</summary>
        public int? FirstPlace { get; set; }
        public int? LastPlace  { get; set; }

        public int RoundCount { get; set; }
        public List<TsMatch> Matches { get; } = [];

        /// <summary>Matches whose winner plays no further game in this bracket - normally just the final.</summary>
        public List<TsMatch> Roots { get; } = [];

        /// <summary>Winner of the bracket (null when the final is missing / not single).</summary>
        public int? WinnerId { get; set; }

        public HashSet<int> Players { get; } = [];

        /// <summary>
        /// "Semi-finals", "Quarter-finals" ... in the main bracket and small placement brackets; a bigger
        /// lower bracket (repechage - players join in later rounds) just counts its rounds.
        /// </summary>
        public string RoundTitle(int round) =>
            Title == "Main bracket" || RoundCount <= 2 || round == RoundCount
                ? TournamentRoundNames.Title(round, RoundCount)
                : $"Round {round}";
    }

    public sealed class TsMatch
    {
        public required TsGame Game { get; init; }
        public int Round { get; set; }

        /// <summary>The earlier match of this bracket that player 1 / player 2 of <see cref="Game"/> won (null = bye / first game).</summary>
        public TsMatch? Feeder1 { get; set; }
        public TsMatch? Feeder2 { get; set; }
    }

    public static class TournamentRoundNames
    {
        public static string Title(int round, int roundCount) => (roundCount - round) switch
        {
            0 => "Final",
            1 => "Semi-finals",
            2 => "Quarter-finals",
            var d => $"Round of {1 << (d + 1)}"
        };
    }
}
