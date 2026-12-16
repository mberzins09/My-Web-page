namespace MartinsWeb.TableTennis.Services
{
    /// <summary>
    /// Rebuilds the structure of a tournament - group stages and play-off brackets - from nothing
    /// but its stored games (players + sets). The database has no stage / group / round columns.
    ///
    /// Two ways, chosen by where the games came from:
    ///   • ordered   (API import, from October 2025) - the stored order is the API order, so groups and
    ///               brackets are read off in sequence (this file);
    ///   • unordered (old desktop import) - the order can't be trusted (groups interleaved round by round,
    ///               knockout games stored late), so groups are found as cliques and the knockout games
    ///               re-ordered until they form consistent brackets (TournamentStructureBuilder.Unordered.cs).
    ///
    /// What the ordered way relies on (LgtfImportService.CollectGames):
    ///   • Game ids follow the API order: stage by stage; inside a stage first every group
    ///     (group by group), then every elimination tree (tree by tree, round by round).
    ///   • Walkovers are not stored, and a group result carried over from an earlier stage is stored
    ///     only once - so groups can miss a game and brackets can miss a match.
    ///
    /// How it tells them apart:
    ///   • Group  = a run of games among n ≥ 3 players where (nearly) everybody plays everybody,
    ///              no pair twice. Groups of one stage have no players in common.
    ///   • Bracket = single elimination: a player who lost never plays again in the same bracket.
    ///              Players entering a bracket come from one source: the groups / start, or losers of
    ///              an earlier bracket - in a repechage (losers) bracket they come from different rounds
    ///              of it and may join in later rounds (semi-final losers enter its last rounds).
    /// Places decided by the brackets follow from who survived each round: in a bracket for places
    /// a..b the losers of round r share the places after everyone who played on.
    /// </summary>
    public static partial class TournamentStructureBuilder
    {
        /// <summary>A group needs at least this share of its possible games (walkovers / carried-over results may be missing).</summary>
        private const double MinGroupDensity = 0.75;

        /// <param name="ordered">True when the stored game order is the API order (API-imported tournaments).</param>
        /// <param name="mergedGroups">
        /// The organizer plays "merged groups" instead of play-offs (see <see cref="UsesMergedGroups"/>), so a
        /// merged group of 4 is never taken for a 4-player bracket, which has the same shape.
        /// </param>
        public static TsStructure Build(IEnumerable<TsGame> games, bool ordered = true, bool mergedGroups = false)
        {
            var valid = games.Where(g => g.P1 != g.P2 && g.S1 != g.S2).OrderBy(g => g.Id).ToList();
            return ordered ? BuildOrdered(valid, mergedGroups) : BuildUnordered(valid, mergedGroups);
        }

        /// <summary>
        /// Rēzekne and Preiļi organizers rarely play a play-off: after the groups, the top two of group A and
        /// the top two of group B form a new group (3rd-4th the same), taking their game from group A / B
        /// along; the next stage merges those groups' halves again, and so on.
        /// </summary>
        public static bool UsesMergedGroups(string? tournamentName)
        {
            if (string.IsNullOrEmpty(tournamentName)) return false;
            var n = tournamentName.ToLowerInvariant();
            return n.Contains("rēzekn") || n.Contains("rezekn") || n.Contains("preiļ") || n.Contains("preil");
        }

        private static TsStructure BuildOrdered(List<TsGame> list, bool mergedGroups)
        {
            var parsed = new List<object>();   // TsGroupStage | TsKnockoutStage (filled with titles below)

            // Group games of earlier group stages, by pair: a later group of the same two players
            // shows that result again instead of playing (the import stores it only once).
            var earlier = new Dictionary<long, TsGame>();

            int i = 0;
            while (i < list.Count)
            {
                bool Group(Cluster c, Dictionary<long, TsGame> before) => IsGroup(c) || IsMergedGroup(c, before, mergedGroups);

                // A bigger merged group can look complete early: its first games + an old result make a
                // triangle (6 players from groups A, B, C). Then the run that goes on past it wins.
                Cluster ClusterAt(int at, Dictionary<long, TsGame> before)
                {
                    var c = GroupClusterAt(list, at, before);
                    if (c.Carried == 0) return c;
                    var longer = GroupClusterAt(list, at, before, pastComplete: true);
                    return longer.Players.Count > c.Players.Count && IsMergedGroup(longer, before, mergedGroups) ? longer : c;
                }

                var cluster = ClusterAt(i, earlier);

                if (Group(cluster, earlier))
                {
                    var stage = new TsGroupStage();
                    var used  = new HashSet<int>();

                    while (i < list.Count)
                    {
                        cluster = ClusterAt(i, earlier);
                        if (!Group(cluster, earlier) || cluster.Players.Overlaps(used))
                            break;

                        used.UnionWith(cluster.Players);
                        stage.Groups.Add(BuildGroup(cluster, earlier));
                        i = cluster.End;
                    }

                    foreach (var g in stage.Groups.SelectMany(x => x.Games))
                        earlier.TryAdd(PairKey(g.P1, g.P2), g);

                    parsed.Add(stage);
                }
                else
                {
                    var stage = new TsKnockoutStage();
                    var snapshot = new Dictionary<long, TsGame>(earlier);
                    var (end, trees) = ParseKnockout(list, i, j => Group(ClusterAt(j, snapshot), snapshot));
                    FinishTrees(trees, SeedsFrom(parsed));
                    stage.Trees.AddRange(OrderForDisplay(trees));
                    i = end;
                    parsed.Add(stage);
                }
            }

            return Finish(parsed);
        }

        /// <summary>Seed of every player from the group stages so far: group place (1 = best), later stages win.</summary>
        private static Dictionary<int, int> SeedsFrom(List<object> stages)
        {
            var seeds = new Dictionary<int, int>();
            foreach (var gs in stages.OfType<TsGroupStage>())
                foreach (var st in gs.Groups.SelectMany(g => g.Standings))
                    seeds[st.PlayerId] = st.Place;
            return seeds;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Groups
        // ════════════════════════════════════════════════════════════════════

        private sealed class Cluster
        {
            public List<TsGame> Games { get; } = [];
            public HashSet<int> Players { get; } = [];
            public int End { get; set; }   // index after the last game

            /// <summary>Earlier group results between players of this run (carried over into it).</summary>
            public int Carried { get; set; }
            public int Total => Games.Count + Carried;
        }

        private static long PairKey(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        private static int AllPairs(int n) => n * (n - 1) / 2;

        /// <summary>
        /// The longest run of games from <paramref name="start"/> that could be ONE round-robin group.
        /// A game with two players new to the run joins only when one of them plays a member of the run
        /// soon after (rounds of a group: A-B, C-D, then A-C ...).
        /// </summary>
        /// <param name="pastComplete">Don't stop when everybody has met (counting old results) - see BuildOrdered.</param>
        private static Cluster GroupClusterAt(List<TsGame> games, int start, Dictionary<long, TsGame> earlier, bool pastComplete = false)
        {
            var c = new Cluster();
            var pairs = new HashSet<long>();

            void AddPlayer(int p)
            {
                if (!c.Players.Add(p)) return;
                foreach (var other in c.Players)
                    if (other != p && earlier.ContainsKey(PairKey(p, other)))
                        c.Carried++;
            }

            void Add(TsGame g)
            {
                c.Games.Add(g);
                AddPlayer(g.P1);
                AddPlayer(g.P2);
                pairs.Add(PairKey(g.P1, g.P2));

                // The pair met in an earlier stage but really played again here - not carried over
                if (earlier.ContainsKey(PairKey(g.P1, g.P2))) c.Carried--;
            }

            Add(games[start]);
            int j = start + 1;

            for (; j < games.Count; j++)
            {
                var g = games[j];
                int n = c.Players.Count, m = c.Total;

                long key = PairKey(g.P1, g.P2);
                if (pairs.Contains(key)) break;   // same pair twice → not one group

                bool in1 = c.Players.Contains(g.P1), in2 = c.Players.Contains(g.P2);
                bool complete = !pastComplete && n >= 3 && m >= AllPairs(n);

                if (complete && in1 && in2 && earlier.ContainsKey(key))
                {
                    Add(g);   // counted as carried over, but the pair played again here
                    continue;
                }

                if (complete)
                {
                    // Everybody has played everybody. The group goes on only if a newcomer now plays
                    // (nearly) all of them - e.g. a 4-player group whose first three games were a triangle.
                    if (in1 == in2 || !JoinsCompleteGroup(games, j, in1 ? g.P2 : g.P1, c.Players, earlier))
                        break;

                    Add(g);
                    continue;
                }

                if (in1 || in2)
                {
                    Add(g);
                    continue;
                }

                // Both players new: same group only if the coming games connect them with the run
                // (directly or through other players): rounds of a group go A-B, C-D, then A-C ...
                // (first round of an 8-player group = 4 unconnected games, so look a bit further)
                if (!LinkedSoon(games, j, c.Players, Math.Max(AllPairs(n + 2) - m, Math.Max(10, 2 * (n + 2)))))
                    break;

                Add(g);
            }

            c.End = j;
            return c;
        }

        /// <summary>The next n games are (nearly all) the newcomer against the n players of the complete group.</summary>
        private static bool JoinsCompleteGroup(List<TsGame> games, int j, int newcomer, HashSet<int> group,
            Dictionary<long, TsGame> earlier)
        {
            int n = group.Count;
            var met = group.Where(p => earlier.ContainsKey(PairKey(p, newcomer))).ToHashSet();   // carried over

            for (int k = j; k < games.Count && k < j + n; k++)
            {
                var g = games[k];
                if (!g.Has(newcomer)) continue;
                int opp = g.Opponent(newcomer);
                if (group.Contains(opp)) met.Add(opp);
            }

            return met.Count >= n - 1;   // one game may be a walkover (not stored)
        }

        /// <summary>Do games[j] and the following <paramref name="window"/> games connect games[j]'s players with the run?</summary>
        private static bool LinkedSoon(List<TsGame> games, int j, HashSet<int> run, int window)
        {
            var reached = new HashSet<int> { games[j].P1, games[j].P2 };
            var pending = new List<TsGame>();

            for (int k = j + 1; k < games.Count && k <= j + window; k++)
                pending.Add(games[k]);

            // Grow the set of players connected to the new pair until it touches the run (or stops growing)
            bool grew = true;
            while (grew)
            {
                grew = false;
                for (int k = pending.Count - 1; k >= 0; k--)
                {
                    var g = pending[k];
                    bool r1 = reached.Contains(g.P1), r2 = reached.Contains(g.P2);
                    if (!r1 && !r2) continue;

                    int other = r1 ? g.P2 : g.P1;
                    if (run.Contains(other)) return true;

                    reached.Add(other);
                    pending.RemoveAt(k);
                    grew = true;
                }
            }

            return false;
        }

        private static bool IsGroup(Cluster c)
        {
            int n = c.Players.Count;
            if (n < 3 || c.Total < MinGroupDensity * AllPairs(n)) return false;

            // Leaning on carried-over results, small placement brackets would look like groups
            // (three players of one earlier group "complete" a triangle). A real later group still
            // has more games played than a bracket among its players could have (n - 1).
            return c.Carried == 0 || (n >= 4 && c.Games.Count >= n + 1);
        }

        /// <summary>
        /// A merged group: its players split into blocks - each block played all its games in earlier stages
        /// (e.g. the top two of group A, and of group B) - and every pair from different blocks plays now.
        /// </summary>
        private static bool IsMergedGroup(Cluster c, Dictionary<long, TsGame> earlier, bool mergedGroups)
        {
            int n = c.Players.Count;
            if (n < 3 || c.Carried == 0) return false;

            var blocks = MergedBlocks(c.Players, (a, b) => earlier.ContainsKey(PairKey(a, b)));
            if (blocks == null) return false;

            // every pair across blocks is played here (one may be a walkover - not stored)
            var played = c.Games.Select(g => PairKey(g.P1, g.P2)).ToHashSet();
            int cross = 0, missing = 0;
            for (int x = 0; x < blocks.Count; x++)
                for (int y = x + 1; y < blocks.Count; y++)
                    foreach (int a in blocks[x])
                        foreach (int b in blocks[y])
                        {
                            cross++;
                            if (!played.Contains(PairKey(a, b))) missing++;
                        }
            if (missing > (cross >= 6 || (mergedGroups && n >= 4) ? 1 : 0)) return false;

            // The organizer plays this system - or the games can't be a small bracket (more games than one
            // has, or the first two games' winners don't meet in a final)
            return mergedGroups || (n >= 4 && (c.Games.Count >= n + 1 || !LooksLikeBracketOf4(c.Games)));
        }

        /// <summary>
        /// Splits players into blocks of players who all met each other earlier, no pair across blocks having
        /// met: null when that doesn't hold, or there's just one block.
        /// </summary>
        private static List<List<int>>? MergedBlocks(IEnumerable<int> players, Func<int, int, bool> metEarlier)
        {
            var blocks = new List<List<int>>();
            foreach (int p in players)
            {
                var into = blocks.Where(b => b.Any(q => metEarlier(p, q))).ToList();
                if (into.Count > 1) return null;                                   // met players of two blocks
                if (into.Count == 0) { blocks.Add([p]); continue; }
                if (!into[0].All(q => metEarlier(p, q))) return null;               // block not complete
                into[0].Add(p);
            }
            return blocks.Count >= 2 && blocks.Any(b => b.Count >= 2) ? blocks : null;
        }

        /// <summary>4 games, 4 players: two semi-finals, then the winners and the losers meet (any order).</summary>
        private static bool LooksLikeBracketOf4(List<TsGame> games)
        {
            if (games.Count != 4) return false;
            foreach (var (s1, s2) in new[] { (0, 1), (0, 2), (0, 3), (1, 2), (1, 3), (2, 3) })
            {
                var a = games[s1]; var b = games[s2];
                if (a.Has(b.P1) || a.Has(b.P2)) continue;
                var rest = Enumerable.Range(0, 4).Where(k => k != s1 && k != s2).Select(k => games[k]).ToList();
                long win = PairKey(a.Winner, b.Winner), lose = PairKey(a.Loser, b.Loser);
                var restKeys = rest.Select(g => PairKey(g.P1, g.P2)).ToHashSet();
                // semi-finals stored first in API order, so they must come before the final
                if (restKeys.SetEquals([win, lose]) && rest.All(g => g.Id > Math.Max(a.Id, b.Id))) return true;
            }
            return false;
        }

        private static TsGroup BuildGroup(Cluster cluster, Dictionary<long, TsGame> earlier)
        {
            var carried = new List<TsGame>();
            var players = cluster.Players.ToList();
            var played  = cluster.Games.Select(g => PairKey(g.P1, g.P2)).ToHashSet();

            for (int a = 0; a < players.Count; a++)
                for (int b = a + 1; b < players.Count; b++)
                    if (earlier.TryGetValue(PairKey(players[a], players[b]), out var old)
                        && !played.Contains(PairKey(players[a], players[b])))   // not played again here
                        carried.Add(old);

            return MakeGroup(cluster.Games, carried);
        }

        /// <summary>A group from its games (+ results carried over from an earlier stage), with standings.</summary>
        private static TsGroup MakeGroup(IEnumerable<TsGame> played, IEnumerable<TsGame> carried)
        {
            var group = new TsGroup();
            group.Games.AddRange(played.OrderBy(g => g.Id));
            group.CarriedOver.AddRange(carried);

            var games = group.AllGames.ToList();

            var stats = new Dictionary<int, TsGroupStanding>();
            TsGroupStanding Of(int id) => stats.TryGetValue(id, out var s) ? s : stats[id] = new TsGroupStanding { PlayerId = id };

            foreach (var g in games)
            {
                var a = Of(g.P1); var b = Of(g.P2);
                a.SetsWon += g.S1; a.SetsLost += g.S2;
                b.SetsWon += g.S2; b.SetsLost += g.S1;
                if (g.S1 > g.S2) { a.Wins++; b.Losses++; } else { b.Wins++; a.Losses++; }
            }

            var ordered = new List<TsGroupStanding>();
            foreach (var tied in stats.Values.GroupBy(s => s.Points).OrderByDescending(t => t.Key))
                ordered.AddRange(BreakTie(tied.ToList(), games));

            for (int i = 0; i < ordered.Count; i++)
                ordered[i].Place = i + 1;

            group.Standings.AddRange(ordered);
            return group;
        }

        /// <summary>Players with equal points: games between them first (points, then set difference), then all sets.</summary>
        private static IEnumerable<TsGroupStanding> BreakTie(List<TsGroupStanding> tied, List<TsGame> games)
        {
            if (tied.Count == 1) return tied;

            var ids = tied.Select(t => t.PlayerId).ToHashSet();
            var between = games.Where(g => ids.Contains(g.P1) && ids.Contains(g.P2)).ToList();

            int H2hPoints(int id) => between.Where(g => g.Has(id)).Sum(g => g.Winner == id ? 2 : 1);
            int H2hSets(int id)   => between.Where(g => g.Has(id)).Sum(g => g.P1 == id ? g.S1 - g.S2 : g.S2 - g.S1);

            return tied
                .OrderByDescending(t => H2hPoints(t.PlayerId))
                .ThenByDescending(t => H2hSets(t.PlayerId))
                .ThenByDescending(t => t.SetsWon - t.SetsLost)
                .ThenByDescending(t => t.SetsWon)
                .ThenBy(t => t.PlayerId);
        }

        // ════════════════════════════════════════════════════════════════════
        //  Brackets
        // ════════════════════════════════════════════════════════════════════

        /// <summary>Where a player entering a bracket comes from: the bracket + round of his last loss, (-1, 0) = from outside (groups / start).</summary>
        private readonly record struct Origin(int Tree, int Round)
        {
            public static readonly Origin Entry = new(-1, 0);
        }

        private sealed class TreeState
        {
            public required TsTree Tree { get; init; }
            public int Index { get; init; }

            /// <summary>Where its players came from (several in a repechage bracket).</summary>
            public HashSet<Origin> Origins { get; } = [];
            public HashSet<int> Lost { get; } = [];
            public HashSet<long> Pairs { get; } = [];
            public Dictionary<int, TsMatch> LastWin { get; } = [];
            public int MaxRound { get; set; }
            public int Active => Tree.Players.Count - Lost.Count;
            public bool IsEntry => Origins.Count == 1 && Origins.Contains(Origin.Entry);

            /// <summary>Players from outside mixed with losers of a bracket - impossible, a sign the game order is wrong.</summary>
            public bool IsMixed => Origins.Contains(Origin.Entry) && Origins.Count > 1;
        }

        /// <summary>
        /// Builds brackets game by game. The ordered (API) path feeds it the games in stored order; the
        /// unordered path asks which remaining game fits best before adding it.
        /// </summary>
        private sealed class KnockoutParser
        {
            private readonly Dictionary<int, Origin> _lostAt = [];   // player → bracket + round of his last loss

            public List<TreeState> Trees { get; } = [];
            public TreeState? Current { get; private set; }

            public Origin OriginOf(int p) => _lostAt.TryGetValue(p, out var o) ? o : Origin.Entry;

            public bool FitsCurrent(TsGame g) => Current != null && Fits(Current, g, OriginOf);

            public bool IsFreshPair(TsGame g) =>
                Current == null || (!Current.Tree.Players.Contains(g.P1) && !Current.Tree.Players.Contains(g.P2));

            /// <summary>
            /// Rounds are played in order, so a game is never in an earlier round than the previous one;
            /// a player who won round r plays next in round r + 1 (a bye winner / late entrant joins fresh).
            /// </summary>
            public int RoundFor(TsGame g)
            {
                var t = Current!;
                int Next(int p) => t.LastWin.TryGetValue(p, out var w) ? w.Round + 1 : 1;
                return Math.Max(Math.Max(Next(g.P1), Next(g.P2)), LastRound(t));
            }

            public void StartTree()
            {
                Current = new TreeState { Tree = new TsTree(), Index = Trees.Count };
                Trees.Add(Current);
            }

            public void Add(TsGame g)
            {
                var t = Current!;
                int round = RoundFor(g);

                // (no-op for players already in the bracket: they haven't lost in it, so their origin is unchanged)
                t.Origins.Add(OriginOf(g.P1));
                t.Origins.Add(OriginOf(g.P2));

                var match = new TsMatch
                {
                    Game    = g,
                    Round   = round,
                    Feeder1 = t.LastWin.GetValueOrDefault(g.P1),
                    Feeder2 = t.LastWin.GetValueOrDefault(g.P2),
                };

                t.Tree.Matches.Add(match);
                t.Tree.Players.Add(g.P1);
                t.Tree.Players.Add(g.P2);
                t.Pairs.Add(PairKey(g.P1, g.P2));
                t.Lost.Add(g.Loser);
                t.LastWin[g.Winner] = match;
                t.LastWin.Remove(g.Loser);
                t.MaxRound = Math.Max(t.MaxRound, round);

                _lostAt[g.Loser] = new Origin(t.Index, round);
            }
        }

        /// <summary>
        /// Splits games[start..] into brackets, in stored order. Stops where <paramref name="groupStartsAt"/>
        /// says a group stage begins (only checked where a new bracket / round of fresh players would start).
        /// </summary>
        private static (int End, List<TreeState> Trees) ParseKnockout(List<TsGame> games, int start, Func<int, bool>? groupStartsAt)
        {
            var parser = new KnockoutParser();

            int j = start;
            for (; j < games.Count; j++)
            {
                var g = games[j];
                bool fits = parser.FitsCurrent(g);

                if (groupStartsAt != null && j > start && (!fits || parser.IsFreshPair(g)) && groupStartsAt(j))
                    break;

                if (!fits) parser.StartTree();
                parser.Add(g);
            }

            return (j, parser.Trees);
        }

        private static int LastRound(TreeState t) => t.Tree.Matches.Count == 0 ? 1 : t.Tree.Matches[^1].Round;

        private static bool Fits(TreeState t, TsGame g, Func<int, Origin> originOf)
        {
            if (t.Lost.Contains(g.P1) || t.Lost.Contains(g.P2)) return false;   // a loser never plays again in a bracket
            if (t.Pairs.Contains(PairKey(g.P1, g.P2)))           return false;

            bool fresh1 = !t.Tree.Players.Contains(g.P1);
            bool fresh2 = !t.Tree.Players.Contains(g.P2);
            Origin o1 = originOf(g.P1), o2 = originOf(g.P2);

            if (fresh1 && fresh2)
            {
                if (t.MaxRound >= 2 && t.Active <= 1) return false;   // final already played
                if (LastRound(t) > 2) return false;                  // new pairs start in round 1 (two byes: round 2)

                bool in1 = t.Origins.Contains(o1), in2 = t.Origins.Contains(o2);
                if (in1 && in2) return true;

                // First round of a repechage bracket pairs losers of different rounds of one bracket
                // (quarter-final loser v first-round loser)
                return t.MaxRound == 1 && (in1 || in2) && SameSource(t, in1 ? o2 : o1);
            }

            // A bye / walkover winner, or a repechage entrant (e.g. a semi-final loser) joining later
            if (fresh1) return SameSource(t, o1);
            if (fresh2) return SameSource(t, o2);
            return true;
        }

        /// <summary>The origin is the same bracket the others came from (or from outside, like them).</summary>
        private static bool SameSource(TreeState t, Origin o) => t.Origins.Any(x => x.Tree == o.Tree);

        /// <summary>Players still in the bracket after round r (at least the winner).</summary>
        private static int AliveAfter(TsTree tree, int round) =>
            Math.Max(1, tree.Matches.Where(m => m.Round > round).SelectMany(m => new[] { m.Game.P1, m.Game.P2 }).Distinct().Count());

        /// <summary>
        /// Round count, roots, winner and the places every bracket decides. Brackets from outside get the
        /// top places in order of their players' seeds (best group places first); a bracket of losers starts
        /// right after the players who played on in the bracket(s) they came from.
        /// </summary>
        private static void FinishTrees(List<TreeState> trees, Dictionary<int, int>? seeds)
        {
            foreach (var t in trees)
            {
                var tree = t.Tree;
                tree.RoundCount = t.MaxRound;

                // A match is a root when its winner plays no later match of the bracket
                var fed = tree.Matches.SelectMany(x => new[] { x.Feeder1, x.Feeder2 }).Where(x => x != null).ToHashSet();
                foreach (var m in tree.Matches)
                    if (!fed.Contains(m)) tree.Roots.Add(m);

                if (tree.Roots.Count == 1 && tree.Roots[0].Round == tree.RoundCount)
                    tree.WinnerId = tree.Roots[0].Game.Winner;
            }

            // Brackets from outside: best seeded first (stable - same seeds keep the stored order)
            double SeedOf(TreeState t) => seeds == null || seeds.Count == 0
                ? 0
                : t.Tree.Players.Average(p => seeds.TryGetValue(p, out var s) ? s : 99);

            int nextEntryPlace = 1;
            foreach (var t in trees.Where(t => t.IsEntry).OrderBy(SeedOf).ThenBy(t => t.Index))
            {
                t.Tree.FirstPlace = nextEntryPlace;
                t.Tree.LastPlace  = nextEntryPlace + t.Tree.Players.Count - 1;
                nextEntryPlace   += t.Tree.Players.Count;
            }

            // Brackets of losers, in playing order (their sources come earlier)
            foreach (var t in trees.Where(t => !t.IsEntry))
            {
                int? first = null;
                foreach (var o in t.Origins.Where(o => o.Tree >= 0 && o.Tree < trees.Count))
                {
                    var src = trees[o.Tree].Tree;
                    if (src.FirstPlace is int a)
                        first = Math.Min(first ?? int.MaxValue, a + AliveAfter(src, o.Round));
                }

                if (first is int f)
                {
                    t.Tree.FirstPlace = f;
                    t.Tree.LastPlace  = f + t.Tree.Players.Count - 1;
                }
            }

            foreach (var t in trees)
            {
                var tree = t.Tree;
                tree.Title = t.IsEntry && tree.FirstPlace == 1
                    ? "Main bracket"
                    : tree.FirstPlace is int p
                        ? (tree.LastPlace == p ? $"Place {p}" : $"Places {p}–{tree.LastPlace}")
                        : $"Bracket {t.Index + 1}";
            }
        }

        /// <summary>Main bracket first, then by the places they decide; undecided ones keep playing order at the end.</summary>
        private static IEnumerable<TsTree> OrderForDisplay(List<TreeState> trees) =>
            trees.OrderBy(t => t.Tree.FirstPlace ?? int.MaxValue).ThenBy(t => t.Index).Select(t => t.Tree);

        // ════════════════════════════════════════════════════════════════════
        //  Titles, labels, final places
        // ════════════════════════════════════════════════════════════════════

        private static TsStructure Finish(List<object> parsed)
        {
            var result = new TsStructure();
            bool several = parsed.Count > 1;

            for (int s = 0; s < parsed.Count; s++)
            {
                if (parsed[s] is TsGroupStage gs)
                {
                    gs.Number = s + 1;
                    gs.Title  = several ? $"Stage {s + 1} · Groups" : "Groups";

                    for (int k = 0; k < gs.Groups.Count; k++)
                    {
                        var group = gs.Groups[k];
                        group.Name = gs.Groups.Count == 1 ? "Group" : $"Group {GroupLetter(k)}";
                        foreach (var g in group.Games)
                            result.GameLabels[g.Id] = several ? $"{gs.Title} · {group.Name}" : group.Name;
                    }

                    result.Stages.Add(gs);
                }
                else if (parsed[s] is TsKnockoutStage ks)
                {
                    ks.Number = s + 1;
                    ks.Title  = several ? $"Stage {s + 1} · Play-off" : "Play-off";

                    foreach (var tree in ks.Trees)
                    {
                        foreach (var m in tree.Matches)
                            result.GameLabels[m.Game.Id] = $"{tree.Title} · {tree.RoundTitle(m.Round)}";

                        AddFinalPlaces(result, tree);
                    }

                    result.Stages.Add(ks);
                }
            }

            AddMergedGroupPlaces(result);
            return result;
        }

        /// <summary>
        /// Final places of a tournament played only in groups, the later ones merged from halves of earlier
        /// ones (Rēzekne system). Every group is ranked by where its players came from - top / bottom half of
        /// the stage-1 group, then of the stage-2 group ... - so the group of "top of top of top" plays for
        /// places 1-4, the next one for 5-8 and so on. Nothing when that order isn't clear.
        /// </summary>
        private static void AddMergedGroupPlaces(TsStructure result)
        {
            var stages = result.Stages.OfType<TsGroupStage>().ToList();
            if (result.FinalPlaces.Count > 0 || stages.Count < 2 || stages.Count != result.Stages.Count) return;

            var key       = new Dictionary<TsGroup, List<int>>();
            var lastGroup = new Dictionary<int, TsGroup>();   // player → his latest group so far

            foreach (var g in stages[0].Groups)
            {
                key[g] = [];
                foreach (var st in g.Standings) lastGroup[st.PlayerId] = g;
            }

            foreach (var stage in stages.Skip(1))
            {
                // blocks = a new group's players by the group they come from
                var blocksOf = stage.Groups.ToDictionary(g => g,
                    g => g.Standings.GroupBy(st => lastGroup.GetValueOrDefault(st.PlayerId)).ToList());
                if (blocksOf.Values.Any(bs => bs.Any(b => b.Key == null))) return;

                // a parent group splits into halves (thirds ...): upper = 0, lower = 1 - by the best place in it.
                // By rank, not place: when somebody leaves, the next one moves up into the upper half.
                var half = new Dictionary<(TsGroup Parent, TsGroup Child), int>();
                foreach (var byParent in blocksOf.SelectMany(kv => kv.Value.Select(b => (Child: kv.Key, Block: b)))
                                                 .GroupBy(x => x.Block.Key!))
                {
                    var parent = byParent.Key;
                    int k = 0;
                    foreach (var x in byParent.OrderBy(x => x.Block.Min(st => parent.Standings.First(p => p.PlayerId == st.PlayerId).Place)))
                        half[(parent, x.Child)] = k++;
                }

                foreach (var g in stage.Groups)
                {
                    var blocks = blocksOf[g];
                    var halves = blocks.Select(b => half[(b.Key!, g)]).Distinct().ToList();
                    var parentKeys = blocks.Select(b => string.Join(",", key[b.Key!])).Distinct().ToList();
                    if (halves.Count != 1 || parentKeys.Count != 1) return;

                    key[g] = [.. key[blocks[0].Key!], halves[0]];
                }
                foreach (var g in stage.Groups)
                    foreach (var st in g.Standings) lastGroup[st.PlayerId] = g;
            }

            // Groups that are the last one of all their players (someone who left earlier gets no place)
            var finals = lastGroup.Values.Distinct()
                .Where(g => g.Standings.All(st => lastGroup[st.PlayerId] == g)).ToList();
            foreach (var a in finals)
                foreach (var b in finals)
                    if (a != b && key[a].Count <= key[b].Count && key[a].SequenceEqual(key[b].Take(key[a].Count)))
                        return;   // same or "prefix" key - no clear order

            int offset = 0;
            foreach (var g in finals.OrderBy(g => g, Comparer<TsGroup>.Create((a, b) => CompareKeys(key[a], key[b]))))
            {
                foreach (var st in g.Standings)
                {
                    result.FinalPlaces[st.PlayerId]     = (offset + st.Place).ToString();
                    result.FinalPlaceOrder[st.PlayerId] = offset + st.Place;
                }

                // "Group A" of the last stage may play for places 25-28 - say so
                string label = $"places {offset + 1}–{offset + g.Standings.Count}";
                foreach (var game in g.Games)
                    if (result.GameLabels.TryGetValue(game.Id, out var old) && old.EndsWith(g.Name))
                        result.GameLabels[game.Id] = $"{old} · {label}";
                g.Name = $"{g.Name} · {label}";

                offset += g.Standings.Count;
            }
        }

        private static int CompareKeys(List<int> a, List<int> b)
        {
            for (int k = 0; k < Math.Min(a.Count, b.Count); k++)
                if (a[k] != b[k]) return a[k].CompareTo(b[k]);
            return a.Count.CompareTo(b.Count);
        }

        private static string GroupLetter(int k) => k < 26 ? ((char)('A' + k)).ToString() : (k + 1).ToString();

        /// <summary>
        /// Place decided by a bracket: its winner gets the first place, the loser of round r gets the
        /// range of places of that round. A later bracket overwrites it (the player played on).
        /// </summary>
        private static void AddFinalPlaces(TsStructure result, TsTree tree)
        {
            // Without a single winner the bracket is incomplete (or not really one) - its places are guesses
            if (tree.FirstPlace is not int a || tree.LastPlace is not int b || tree.WinnerId == null) return;

            // Losers of round r share the places after everyone who played on
            foreach (var round in tree.Matches.GroupBy(m => m.Round))
            {
                int from = a + AliveAfter(tree, round.Key);
                int to   = Math.Min(b, from + round.Count() - 1);
                foreach (var m in round)
                    Set(result, m.Game.Loser, from, to);
            }

            if (tree.WinnerId is int w)
                Set(result, w, a, a);
        }

        private static void Set(TsStructure result, int player, int from, int to)
        {
            result.FinalPlaces[player]     = from >= to ? from.ToString() : $"{from}–{to}";
            result.FinalPlaceOrder[player] = from;
        }
    }
}
