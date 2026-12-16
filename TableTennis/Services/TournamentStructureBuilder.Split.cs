namespace MartinsWeb.TableTennis.Services
{
    /// <summary>
    /// First losses of a knockout part (old data, games not in playing order) from the bracket's shape instead
    /// of the stored order.
    ///
    /// After round 1 its winners play only winners (the rest of the bracket, places among them) and its losers
    /// only losers (the placement bracket). So the round-1 games are exactly the games BETWEEN the two halves:
    /// every player has at most one of them, won by the winners' side. The players are split into the two
    /// halves so that this holds; the losers' first loss is their round-1 game, and the winners' half is split
    /// again (round 2) and so on, down to the winner. A late-stored round-1 game (#5775: four round-of-16 games
    /// stored after the placement games) does not matter - only who played whom and who won.
    /// </summary>
    public static partial class TournamentStructureBuilder
    {
        private const int SplitNodeLimit = 20_000;

        /// <summary>First loss of every player the halves decide (null when the games are no knockout).</summary>
        private static Dictionary<int, TsGame>? FirstLossesBySplit(List<TsGame> games)
        {
            var result = new Dictionary<int, TsGame>();
            var current = games;

            while (current.Count > 0)
            {
                var split = SplitRoundOne(current);
                if (split is null) return result.Count > 0 ? result : null;

                foreach (var g in split.Value.Cross) result[g.Loser] = g;

                var winners = split.Value.Winners;
                var cross = split.Value.Cross.Select(g => g.Id).ToHashSet();
                current = current.Where(g => !cross.Contains(g.Id) && winners.Contains(g.P1) && winners.Contains(g.P2)).ToList();
                if (current.Count > 0 && ConnectedParts(current).Count > 1) break;   // incomplete - the rest by stored order
            }

            return result;
        }

        /// <summary>
        /// Splits the players into round-1 winners and losers. Every player is coloured W or L; a game is either
        /// inside one colour or the round-1 game of both its players (W won it), at most one per player. Players
        /// without a round-1 game had a bye (W) or a walkover (L) - allowed as far as the bracket size needs byes,
        /// every other one costs. Depth-first search, earliest stored games tried first.
        /// </summary>
        private static (HashSet<int> Winners, List<TsGame> Cross)? SplitRoundOne(List<TsGame> games)
        {
            var players = games.SelectMany(g => new[] { g.P1, g.P2 }).Distinct().ToList();
            if (players.Count < 2) return null;

            var index = players.Select((p, i) => (p, i)).ToDictionary(x => x.p, x => x.i);
            int n = players.Count;
            var of = Enumerable.Range(0, n).Select(_ => new List<int>()).ToArray();
            var gw = new int[games.Count];
            var gl = new int[games.Count];
            var order = Enumerable.Range(0, games.Count).OrderBy(k => games[k].Id).ToList();
            foreach (int k in order)
            {
                gw[k] = index[games[k].Winner];
                gl[k] = index[games[k].Loser];
                of[gw[k]].Add(k);
                of[gl[k]].Add(k);
            }

            // The part's winner starts in W
            var lost = new bool[n];
            for (int k = 0; k < games.Count; k++) lost[gl[k]] = true;
            var unbeaten = Enumerable.Range(0, n).Where(i => !lost[i]).ToList();
            if (unbeaten.Count != 1) return null;

            int size = 1;
            while (size < n) size *= 2;
            int byesAllowed = size - n;

            const int None = -2, Unknown = -1;
            int[]? best = null;
            int bestCost = int.MaxValue;
            int nodes = 0;

            // State: colour (0 unknown, 1 W, 2 L) and round-1 game (Unknown, None, game index) per player
            var startColour = new int[n];
            var startCross = Enumerable.Repeat(Unknown, n).ToArray();
            startColour[unbeaten[0]] = 1;
            Search(startColour, startCross);

            // Too many walkovers / extra byes: not a knockout of this kind
            if (best is null || bestCost > Math.Max(1, n / 8)) return null;

            var winners = new HashSet<int>();
            var crossGames = new List<TsGame>();
            for (int i = 0; i < n; i++)
            {
                if (best[i] == 1) winners.Add(players[i]);
            }
            // the cross games are those between the colours
            foreach (var g in games)
                if (winners.Contains(g.Winner) && !winners.Contains(g.Loser)) crossGames.Add(g);

            // A split with no loser at all says nothing
            if (crossGames.Count == 0 || winners.Count == n) return null;
            return (winners, crossGames);

            int Cost(int[] colour, int[] cross)
            {
                int byes = 0, walkovers = 0;
                for (int i = 0; i < n; i++)
                {
                    if (cross[i] != None) continue;
                    if (colour[i] == 1) byes++; else walkovers++;
                }
                return walkovers + Math.Max(0, byes - byesAllowed);
            }

            // Applies the rules until nothing changes; false when they contradict
            bool Propagate(int[] colour, int[] cross)
            {
                bool changed = true;
                while (changed)
                {
                    changed = false;
                    for (int k = 0; k < games.Count; k++)
                    {
                        int w = gw[k], l = gl[k];
                        if (colour[w] == 2 && colour[l] == 1) return false;   // a round-1 loser never beats a winner

                        if (colour[w] == 1 && colour[l] == 2)
                        {
                            // between the halves: the round-1 game of both
                            if (cross[w] == Unknown) { cross[w] = k; changed = true; } else if (cross[w] != k) return false;
                            if (cross[l] == Unknown) { cross[l] = k; changed = true; } else if (cross[l] != k) return false;
                        }
                    }

                    // A player whose round-1 game is known played every other game inside his half
                    for (int i = 0; i < n; i++)
                    {
                        if (colour[i] == 0 || cross[i] == Unknown) continue;
                        foreach (int k in of[i])
                        {
                            if (k == cross[i]) continue;
                            int o = gw[k] == i ? gl[k] : gw[k];
                            if (colour[o] == 0) { colour[o] = colour[i]; changed = true; }
                            else if (colour[o] != colour[i]) return false;
                        }
                        if (cross[i] >= 0)
                        {
                            int k = cross[i];
                            int o = gw[k] == i ? gl[k] : gw[k];
                            int want = gw[k] == i ? 2 : 1;
                            if (colour[i] != (gw[k] == i ? 1 : 2)) return false;
                            if (colour[o] == 0) { colour[o] = want; changed = true; }
                            else if (colour[o] != want) return false;
                            if (cross[o] == Unknown) { cross[o] = k; changed = true; }
                            else if (cross[o] != k) return false;
                        }
                    }
                }
                return true;
            }

            void Search(int[] colour, int[] cross)
            {
                if (++nodes > SplitNodeLimit || bestCost == 0) return;
                if (!Propagate(colour, cross)) return;

                int cost = Cost(colour, cross);
                if (cost >= bestCost) return;

                // The coloured player with the fewest choices left
                int pick = -1; List<int>? choices = null;
                for (int i = 0; i < n; i++)
                {
                    if (colour[i] == 0 || cross[i] != Unknown) continue;
                    var c = new List<int>();
                    foreach (int k in of[i])
                    {
                        bool iWon = gw[k] == i;
                        if (colour[i] == 1 != iWon) continue;            // W won its round-1 game, L lost it
                        int o = iWon ? gl[k] : gw[k];
                        if (colour[o] == colour[i]) continue;
                        if (cross[o] != Unknown && cross[o] != k) continue;
                        c.Add(k);
                    }
                    if (choices is null || c.Count < choices.Count) { pick = i; choices = c; }
                }

                if (pick < 0)
                {
                    if (colour.Any(c => c == 0)) return;   // not connected
                    best = (int[])colour.Clone();
                    bestCost = cost;
                    return;
                }

                foreach (int k in choices!)
                {
                    var c2 = (int[])colour.Clone();
                    var x2 = (int[])cross.Clone();
                    x2[pick] = k;
                    Search(c2, x2);
                }

                var c3 = (int[])colour.Clone();
                var x3 = (int[])cross.Clone();
                x3[pick] = None;
                Search(c3, x3);
            }
        }
    }
}
