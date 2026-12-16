using MartinsWeb.Common.Models;

namespace MartinsWeb.TableTennis.Models
{
    /// <summary>How a player is highlighted for the logged-in user. Me wins over Friend.</summary>
    public enum TtMark { None = 0, Friend = 1, Me = 2 }

    /// <summary>
    /// A LGTF player (PlayerDB id in lgtf.sqlite) a user follows as a friend, or marked as himself.
    /// Highlighted on the ranking and tournament pages: friends with a blue border, the user golden.
    /// </summary>
    public class LgtfPlayerMark
    {
        public int    Id       { get; set; }
        public int    UserId   { get; set; }
        public User?  User     { get; set; }
        public int    PlayerId { get; set; }
        public TtMark Kind     { get; set; }
    }

    /// <summary>The logged-in user's marks (empty for guests).</summary>
    public sealed class TtMarks
    {
        private readonly Dictionary<int, TtMark> _byPlayer;

        public TtMarks(IEnumerable<LgtfPlayerMark> marks) =>
            _byPlayer = marks.GroupBy(m => m.PlayerId).ToDictionary(g => g.Key, g => g.Max(m => m.Kind));

        public static TtMarks Empty { get; } = new([]);

        public bool IsEmpty => _byPlayer.Count == 0;
        public IReadOnlyCollection<int> PlayerIds => _byPlayer.Keys;

        public TtMark Of(int playerId) => _byPlayer.GetValueOrDefault(playerId);

        /// <summary>CSS class for a marked player's element ("" when not marked).</summary>
        public string Css(int playerId) => CssOf(Of(playerId));

        public static string CssOf(TtMark mark) => mark switch
        {
            TtMark.Me     => "tt-mk-me",
            TtMark.Friend => "tt-mk-friend",
            _             => "",
        };
    }
}
