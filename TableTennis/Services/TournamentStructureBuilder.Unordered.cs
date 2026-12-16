namespace MartinsWeb.TableTennis.Services
{
    /// <summary>
    /// Old (desktop-imported) tournaments: the stored game order is not the playing order - group games
    /// of all groups are interleaved round by round, and knockout games can be stored late (a quarter-final
    /// after the final). So the structure is found from WHO played WHOM instead:
    ///
    ///   1. Groups: everybody plays everybody, so a group is a clique in the "played each other" graph
    ///      (one missing game allowed - walkovers are not stored). Knockout games almost never form one:
    ///      two players who met in a bracket go different ways and never share a third opponent.
    ///      Groups that share players belong to different stages (a later group of qualifiers / losers).
    ///   2. Knockout: players of different pools never meet (main bracket = group winners, consolation
    ///      = the rest), so the games split into connected parts. In each part every player starts in the
    ///      bracket and stays until his FIRST loss - so the bracket is exactly the set of first losses. They come
    ///      from the bracket's shape: round-1 winners and losers never meet again (TournamentStructureBuilder.Split).
    ///      Where the games don't fit that (repechage, a round robin for places) a loss to the part's unbeaten
    ///      winner is still a first loss, otherwise the earliest stored loss is taken.
    ///      The games left over split into parts again (3rd place, places 5-8, a repechage bracket ...)
    ///      and the same is repeated. Inside a bracket the rounds follow from who beat whom.
    /// </summary>
    public static partial class TournamentStructureBuilder
    {
        private sealed class GroupCandidate
        {
            public required HashSet<int> Players { get; init; }
            public List<TsGame> Games { get; } = [];
            public List<TsGame> Carried { get; } = [];
            public double Time { get; set; }   // median id of its own games ≈ when it was played
            public int Stage { get; set; }
        }

        private static TsStructure BuildUnordered(List<TsGame> list, bool mergedGroups = false)
        {
            if (list.Count == 0) return Finish([]);

            var pairGames = list.GroupBy(g => PairKey(g.P1, g.P2)).ToDictionary(x => x.Key, x => x.OrderBy(g => g.Id).ToList());
            var groups = FindGroups(list, pairGames, mergedGroups);

            // ── Group stages ────────────────────────────────────────────────
            var owned = groups.SelectMany(g => g.Games).Select(g => g.Id).ToHashSet();
            var stages = new List<(double Time, object Stage)>();

            foreach (var byStage in groups.GroupBy(g => g.Stage).OrderBy(x => x.Key))
            {
                var stage = new TsGroupStage();
                foreach (var c in byStage.OrderBy(c => c.Time))
                    stage.Groups.Add(MakeGroup(c.Games, c.Carried));
                stages.Add((byStage.Min(c => c.Time), stage));
            }

            // ── Knockout ────────────────────────────────────────────────────
            var ko = list.Where(g => !owned.Contains(g.Id)).ToList();
            if (ko.Count > 0)
            {
                var seeds = new Dictionary<int, int>();
                foreach (var gs in stages.OrderBy(s => s.Time).Select(s => s.Stage).OfType<TsGroupStage>())
                    foreach (var st in gs.Groups.SelectMany(g => g.Standings))
                        seeds[st.PlayerId] = st.Place;

                var trees = ParseKnockoutUnordered(ko);
                FinishTrees(trees, seeds);

                var stage = new TsKnockoutStage();
                stage.Trees.AddRange(OrderForDisplay(trees));
                stages.Add((Median(ko.Select(g => (double)g.Id)), stage));
            }

            return Finish(stages.OrderBy(s => s.Time).Select(s => s.Stage).ToList());
        }

        // ════════════════════════════════════════════════════════════════════
        //  Groups as cliques
        // ════════════════════════════════════════════════════════════════════

        private static List<GroupCandidate> FindGroups(List<TsGame> list, Dictionary<long, List<TsGame>> pairGames, bool mergedGroups)
        {
            var adj = new Dictionary<int, HashSet<int>>();
            foreach (var g in list)
            {
                (adj.TryGetValue(g.P1, out var a) ? a : adj[g.P1] = []).Add(g.P2);
                (adj.TryGetValue(g.P2, out var b) ? b : adj[g.P2] = []).Add(g.P1);
            }

            bool Played(int x, int y) => adj.TryGetValue(x, out var n) && n.Contains(y);
            int Edges(HashSet<int> set)
            {
                var arr = set.ToArray(); int e = 0;
                for (int i = 0; i < arr.Length; i++)
                    for (int j = i + 1; j < arr.Length; j++)
                        if (Played(arr[i], arr[j])) e++;
                return e;
            }

            // Maximal cliques of 3+ players
            var cliques = new List<HashSet<int>>();
            BronKerbosch([], adj.Keys.ToHashSet(), [], adj, cliques);

            // A group with a walkover (missing game) splits into overlapping cliques - join them back
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int i = 0; i < cliques.Count && !merged; i++)
                {
                    for (int j = i + 1; j < cliques.Count && !merged; j++)
                    {
                        var u = cliques[i].Union(cliques[j]).ToHashSet();
                        int common = cliques[i].Intersect(cliques[j]).Count();
                        if (u.Count < 4 || common < u.Count - 2) continue;

                        // A walkover player has no other group. One who has (a complete group of his own,
                        // apart from these players) only met them in the play-off - not one group.
                        var outer = cliques[i].Except(cliques[j]).Concat(cliques[j].Except(cliques[i]));
                        if (outer.Any(x => cliques.Any(o => o != cliques[i] && o != cliques[j] && o.Contains(x)
                                                         && o.Count >= 3 && !o.Overlaps(u.Where(y => y != x)))))
                            continue;

                        int missing = AllPairs(u.Count) - Edges(u);
                        if (missing > Math.Max(1, AllPairs(u.Count) / 7)) continue;

                        cliques[i] = u;
                        cliques.RemoveAt(j);
                        cliques.RemoveAll(c => c != u && c.IsSubsetOf(u));
                        merged = true;
                    }
                }
            }

            double medianId = Median(list.Select(g => (double)g.Id));
            var accepted = new List<GroupCandidate>();
            var ownedPairs = new HashSet<long>();

            // In playing order: the first group stage is played before anything else, so its groups win
            // over cliques that knockout games (later) happen to form with some of their players
            double PlayedAt(HashSet<int> c) => Median(PairsOf(c).Where(pairGames.ContainsKey).Select(pk => (double)pairGames[pk][0].Id));

            foreach (var c in cliques
                         .Where(c => c.Count >= 3)
                         .OrderBy(PlayedAt)
                         .ThenByDescending(c => c.Count))
            {
                var pairs = new List<long>();
                var arr = c.ToArray();
                for (int i = 0; i < arr.Length; i++)
                    for (int j = i + 1; j < arr.Length; j++)
                        if (pairGames.ContainsKey(PairKey(arr[i], arr[j]))) pairs.Add(PairKey(arr[i], arr[j]));

                // Pairs no accepted group uses yet - or played again (a second game of the pair)
                int fresh = pairs.Count(p => !ownedPairs.Contains(p) || pairGames[p].Count > 1);

                // A merged group (Rēzekne system): blocks of players from earlier groups, all pairs across
                // blocks new. Same shape as a 4-player bracket, so small ones only where the organizer uses it.
                bool Old(int a, int b) => ownedPairs.Contains(PairKey(a, b)) && pairGames[PairKey(a, b)].Count == 1;
                if (accepted.Any(a => a.Players.Overlaps(c)) && MergedBlocks(c, Old) is { } blocks
                    && blocks.Sum(b => AllPairs(b.Count)) + fresh == AllPairs(c.Count)
                    && (mergedGroups || fresh >= c.Count + 1))
                {
                    accepted.Add(new GroupCandidate { Players = c });
                    foreach (var p in pairs) ownedPairs.Add(p);
                    continue;
                }

                if (c.Count == 3)
                {
                    // A triangle can also come from a repechage bracket. A real group of three is in the
                    // first stage: nobody in it is in another group, and it is played early.
                    if (accepted.Any(a => a.Players.Overlaps(c))) continue;
                    if (pairs.Count(p => pairGames[p][0].Id < medianId) < 2) continue;
                }

                if (fresh < Math.Max(2, (int)Math.Ceiling(0.5 * AllPairs(c.Count)))) continue;

                // A later-stage group (players already in a group) can lean on earlier results, so a placement
                // bracket (4 games among 4 players) + one old group result would look like a group. A real
                // later group still has more games of its own than a bracket among its players could (n - 1).
                if (accepted.Any(a => a.Players.Overlaps(c)) && fresh < c.Count + 1) continue;

                accepted.Add(new GroupCandidate { Players = c });
                foreach (var p in pairs) ownedPairs.Add(p);
            }

            // Every pair's games go to the groups containing the pair in time order: the first group gets
            // the first game; a later group without its own game shows the earlier result (carried over).
            foreach (var g in accepted)
            {
                var ids = PairsOf(g.Players).Where(pairGames.ContainsKey)
                    .Select(p => (double)pairGames[p][0].Id).ToList();
                g.Time = ids.Count > 0 ? Median(ids) : double.MaxValue;
            }

            foreach (var pair in accepted.SelectMany(g => PairsOf(g.Players)).Distinct())
            {
                if (!pairGames.TryGetValue(pair, out var games)) continue;   // walkover
                var holders = accepted.Where(g => ContainsPair(g.Players, pair)).OrderBy(g => g.Time).ToList();
                for (int k = 0; k < holders.Count; k++)
                {
                    if (k < games.Count) holders[k].Games.Add(games[k]);
                    else holders[k].Carried.Add(games[^1]);
                }
            }

            foreach (var g in accepted) g.Time = g.Games.Count > 0 ? Median(g.Games.Select(x => (double)x.Id)) : double.MaxValue;

            // Stages: a group sharing players with an earlier group is in a later stage
            foreach (var g in accepted.OrderBy(g => g.Time))
            {
                int stage = 0;
                foreach (var earlier in accepted.Where(e => e != g && e.Time < g.Time && e.Players.Overlaps(g.Players)))
                    stage = Math.Max(stage, earlier.Stage + 1);
                g.Stage = stage;
            }

            return accepted.Where(g => g.Games.Count > 0).ToList();
        }

        private static IEnumerable<long> PairsOf(HashSet<int> players)
        {
            var arr = players.ToArray();
            for (int i = 0; i < arr.Length; i++)
                for (int j = i + 1; j < arr.Length; j++)
                    yield return PairKey(arr[i], arr[j]);
        }

        private static bool ContainsPair(HashSet<int> players, long pair) =>
            players.Contains((int)(pair >> 32)) && players.Contains((int)(uint)pair);

        private static void BronKerbosch(HashSet<int> r, HashSet<int> p, HashSet<int> x,
            Dictionary<int, HashSet<int>> adj, List<HashSet<int>> result)
        {
            if (p.Count == 0 && x.Count == 0)
            {
                if (r.Count >= 3) result.Add([.. r]);
                return;
            }

            int pivot = p.Concat(x).MaxBy(v => adj[v].Count(p.Contains));
            foreach (var v in p.Where(v => !adj[pivot].Contains(v)).ToList())
            {
                BronKerbosch([.. r, v], p.Where(adj[v].Contains).ToHashSet(), x.Where(adj[v].Contains).ToHashSet(), adj, result);
                p.Remove(v);
                x.Add(v);
            }
        }

        private static double Median(IEnumerable<double> values)
        {
            var s = values.OrderBy(v => v).ToList();
            if (s.Count == 0) return 0;
            return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Knockout order
        // ════════════════════════════════════════════════════════════════════

        private static List<TreeState> ParseKnockoutUnordered(List<TsGame> games)
        {
            var brackets = new List<List<TsGame>>();
            foreach (var part in ConnectedParts(games).OrderBy(p => p.Min(g => g.Id)))
                Decompose(part, brackets);

            return ParseParts(brackets);
        }

        /// <summary>Reads each bracket's games in round order; every list starts a new bracket.</summary>
        private static List<TreeState> ParseParts(List<List<TsGame>> parts)
        {
            var parser = new KnockoutParser();
            foreach (var part in parts)
            {
                for (int i = 0; i < part.Count; i++)
                {
                    if (i == 0 || !parser.FitsCurrent(part[i])) parser.StartTree();
                    parser.Add(part[i]);
                }
            }
            return parser.Trees;
        }

        /// <summary>The bracket of these games (everyone's first loss), then the brackets of what is left.</summary>
        private static void Decompose(List<TsGame> games, List<List<TsGame>> output)
        {
            if (games.Count == 0) return;

            var losses = new Dictionary<int, int>();
            foreach (var g in games)
                losses[g.Loser] = losses.GetValueOrDefault(g.Loser) + 1;

            // Each player's candidate first losses: a loss to the winner of it all is certain (he only plays
            // here); otherwise all losses, the earliest stored first (ids roughly follow time).
            var options = games
                .GroupBy(g => g.Loser)
                .Select(byLoser =>
                {
                    var toChampion = byLoser.Where(g => losses.GetValueOrDefault(g.Winner) == 0).OrderBy(g => g.Id).ToList();
                    return toChampion.Count > 0 ? [toChampion[0]] : byLoser.OrderBy(g => g.Id).ToList();
                })
                .ToList();

            var bracket = ChooseFirstLosses(games, options);
            output.Add(InRoundOrder(bracket));

            var inBracket = bracket.Select(g => g.Id).ToHashSet();
            var rest = games.Where(g => !inBracket.Contains(g.Id)).ToList();
            foreach (var part in ConnectedParts(rest).OrderBy(p => p.Min(g => g.Id)))
                Decompose(part, output);
        }

        /// <summary>
        /// Every player's first loss: from the bracket's shape where the games are a knockout of that kind
        /// (see <see cref="FirstLossesBySplit"/>), else the earliest stored one.
        /// </summary>
        private static List<TsGame> ChooseFirstLosses(List<TsGame> games, List<List<TsGame>> options)
        {
            var split = options.Any(o => o.Count > 1) ? FirstLossesBySplit(games) : null;
            return options.Select(o =>
                split is not null && split.TryGetValue(o[0].Loser, out var first) && o.Any(g => g.Id == first.Id)
                    ? first
                    : o[0]).ToList();
        }

        /// <summary>Round of every bracket game (see <see cref="InRoundOrder"/>).</summary>
        private static Dictionary<int, int> BracketRounds(List<TsGame> bracket)
        {
            var bracketWins = bracket.GroupBy(g => g.Winner).ToDictionary(x => x.Key, x => x.Count());
            int WinsOf(int p) => bracketWins.GetValueOrDefault(p);

            var chains = bracket.GroupBy(g => g.Winner).ToDictionary(
                x => x.Key,
                x => x.OrderBy(g => WinsOf(g.Loser)).ThenBy(g => g.Id).ToList());

            var round = new Dictionary<int, int>();
            var busy  = new HashSet<int>();

            int RoundOf(TsGame g)
            {
                if (round.TryGetValue(g.Id, out var r)) return r;
                if (!busy.Add(g.Id)) return 0;   // inconsistent data - don't loop

                var mine = chains[g.Winner];
                int i = mine.IndexOf(g);
                int before = i > 0 ? RoundOf(mine[i - 1]) : 0;                                   // winner's previous win
                int loserBefore = chains.TryGetValue(g.Loser, out var theirs) ? RoundOf(theirs[^1]) : 0;   // loser's last win

                busy.Remove(g.Id);
                return round[g.Id] = Math.Max(before, loserBefore) + 1;
            }

            foreach (var g in bracket) RoundOf(g);
            return round;
        }

        /// <summary>
        /// Round order inside one bracket: a winner's wins go from the opponent with the fewest bracket wins
        /// to the one with the most, and every game comes after both players' earlier wins.
        /// </summary>
        private static List<TsGame> InRoundOrder(List<TsGame> bracket)
        {
            var round = BracketRounds(bracket);
            return bracket.OrderBy(g => round[g.Id]).ThenBy(g => g.Id).ToList();
        }

        /// <summary>Games split by who played whom: players of one part never met anyone of another.</summary>
        private static List<List<TsGame>> ConnectedParts(List<TsGame> games)
        {
            var parent = new Dictionary<int, int>();
            int Find(int x)
            {
                if (!parent.TryGetValue(x, out var p)) { parent[x] = x; return x; }
                return p == x ? x : parent[x] = Find(p);
            }

            foreach (var g in games)
                parent[Find(g.P1)] = Find(g.P2);

            return games.GroupBy(g => Find(g.P1)).Select(x => x.ToList()).ToList();
        }
    }
}
