namespace MartinsWeb.TableTennis.Models
{
    /// <summary>Which ranking the rating changes on the tournament pages come from.</summary>
    public enum TtRankingKind
    {
        /// <summary>Official LGTF ranking: change calculated with RatingCalculator from the points stored on each game.</summary>
        Lgtf,

        /// <summary>Alternative (Elo-style) ranking: change read from rankings2_game_results.</summary>
        Alternative
    }

    public sealed class TtTournamentListItem
    {
        public int      Id        { get; set; }
        public string   Name      { get; set; } = "";
        public DateTime Date      { get; set; }
        public double   Coef      { get; set; }
        public string   EventType { get; set; } = "singles";
        public int      Games     { get; set; }
        public int      Players   { get; set; }

        /// <summary>The logged-in user's friends / himself who played here (set by the page).</summary>
        public List<TtMarkedPlayer> Marked { get; set; } = [];
        public TtMark   Mark => Marked.Count == 0 ? TtMark.None : Marked.Max(m => m.Mark);
    }

    public sealed record TtMarkedPlayer(int Id, string Name, TtMark Mark);

    public sealed class TtTournamentGame
    {
        public int  Id { get; set; }
        public int  P1 { get; set; }
        public int  P2 { get; set; }
        public int  S1 { get; set; }
        public int  S2 { get; set; }

        /// <summary>Rating change of player 1 / player 2 in this game (null = not rated / no ranking data).</summary>
        public int? Change1 { get; set; }
        public int? Change2 { get; set; }

        public int  Winner => S1 > S2 ? P1 : P2;
        public bool Has(int playerId) => P1 == playerId || P2 == playerId;
        public int? ChangeOf(int playerId) => P1 == playerId ? Change1 : P2 == playerId ? Change2 : null;
    }

    public sealed class TtTournamentPlayer
    {
        public int     Id      { get; set; }
        public string  Name    { get; set; } = "";
        public string? Gender  { get; set; }

        /// <summary>Ranking points entering the tournament (null = unknown).</summary>
        public int?    Points  { get; set; }

        /// <summary>Points gained / lost in this tournament (null = no ranking data).</summary>
        public int?    Change  { get; set; }

        public int     Games   { get; set; }
        public int     Wins    { get; set; }
        public int     Losses  => Games - Wins;

        /// <summary>Final place decided by the brackets ("1", "5–8"), when known.</summary>
        public string? FinalPlace { get; set; }
        public int     FinalPlaceOrder { get; set; } = int.MaxValue;
    }

    public sealed class TtTournamentResults
    {
        /// <summary>The logged-in user's friends / himself, highlighted everywhere on the page.</summary>
        public TtMarks Marks { get; set; } = TtMarks.Empty;

        public int           Id        { get; set; }
        public string        Name      { get; set; } = "";
        public DateTime      Date      { get; set; }
        public double        Coef      { get; set; }
        public string        EventType { get; set; } = "singles";
        public TtRankingKind Kind      { get; set; }

        /// <summary>Imported from the LGTF API (from October 2025): games are stored in the API order.</summary>
        public bool          FromApi   { get; set; }

        /// <summary>False when the selected ranking has no data for this tournament (e.g. alternative ranking not built yet).</summary>
        public bool          HasRatings { get; set; }

        public Dictionary<int, TtTournamentGame>   Games   { get; } = [];
        public Dictionary<int, TtTournamentPlayer> Players { get; } = [];
        public TsStructure Structure { get; set; } = new();

        public string NameOf(int playerId) => Players.TryGetValue(playerId, out var p) ? p.Name : $"#{playerId}";
        public TtTournamentGame? Game(int id) => Games.GetValueOrDefault(id);
    }
}
