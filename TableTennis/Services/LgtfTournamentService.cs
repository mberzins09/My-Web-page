using Microsoft.Data.Sqlite;

namespace MartinsWeb.TableTennis.Services
{
    /// <summary>
    /// Data for the tournament pages (/lgtf-tt/tournaments and /lgtf-tt/alt/tournaments):
    /// the list of tournaments, and one tournament with its games, participants, rating changes
    /// and the groups / brackets rebuilt by <see cref="TournamentStructureBuilder"/>.
    /// </summary>
    public class LgtfTournamentService
    {
        private readonly string _cs;

        // Normalises c.start_date to yyyy-MM-dd text (old rows store .NET ticks).
        private const string NormDate = @"
            CASE
                WHEN CAST(c.start_date AS INTEGER) > 10000000000
                THEN date('1970-01-01', '+' || ((CAST(c.start_date AS INTEGER) - 621355968000000000) / 10000000) || ' seconds')
                ELSE c.start_date
            END";

        public LgtfTournamentService(IConfiguration config)
        {
            _cs = config.GetConnectionString("LgtfConnection")
                  ?? $"Data Source={Path.Combine(Directory.GetCurrentDirectory(), "lgtf.sqlite")}";
        }

        // ── List ──────────────────────────────────────────────────────────────

        /// <summary>Tournaments of one month, or - when <paramref name="search"/> is given - matching the name (newest first, max 200).</summary>
        public async Task<List<TtTournamentListItem>> ListAsync(int year, int month, string? search)
        {
            var result = new List<TtTournamentListItem>();
            await using var con = new SqliteConnection(_cs);
            await con.OpenAsync();

            bool searching = !string.IsNullOrWhiteSpace(search);
            var cmd = con.CreateCommand();
            cmd.CommandText = $@"
                SELECT c.id, c.name, ({NormDate}) AS d, c.coef, IFNULL(c.event_type, 'singles'),
                       COUNT(g.id),
                       (SELECT COUNT(*) FROM (SELECT player1_id AS p FROM games WHERE competition_id = c.id
                                              UNION SELECT player2_id FROM games WHERE competition_id = c.id))
                FROM   competitions c
                JOIN   games g ON g.competition_id = c.id
                WHERE  {(searching
                        ? "c.name LIKE $q"
                        : $"CAST(strftime('%Y', ({NormDate})) AS INTEGER) = $y AND CAST(strftime('%m', ({NormDate})) AS INTEGER) = $m")}
                GROUP  BY c.id
                ORDER  BY d DESC, c.id DESC
                LIMIT  200";

            if (searching) cmd.Parameters.AddWithValue("$q", $"%{search!.Trim()}%");
            cmd.Parameters.AddWithValue("$y", year);
            cmd.Parameters.AddWithValue("$m", month);

            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                result.Add(new TtTournamentListItem
                {
                    Id        = r.GetInt32(0),
                    Name      = r.IsDBNull(1) ? "" : r.GetString(1),
                    Date      = DateTime.TryParse(r.IsDBNull(2) ? null : r.GetString(2), out var d) ? d : DateTime.MinValue,
                    Coef      = r.IsDBNull(3) ? 0 : r.GetDouble(3),
                    EventType = r.GetString(4),
                    Games     = r.GetInt32(5),
                    Players   = r.GetInt32(6),
                });
            }

            return result;
        }

        /// <summary>Fills <see cref="TtTournamentListItem.Marked"/>: which of the user's marked players played in each tournament.</summary>
        public async Task AddMarkedPlayersAsync(List<TtTournamentListItem> items, TtMarks marks)
        {
            foreach (var item in items) item.Marked = [];
            if (items.Count == 0 || marks.IsEmpty) return;

            await using var con = new SqliteConnection(_cs);
            await con.OpenAsync();

            // ids are ints from our own lists - safe to inline
            string comps   = string.Join(",", items.Select(i => i.Id));
            string players = string.Join(",", marks.PlayerIds);

            var cmd = con.CreateCommand();
            cmd.CommandText = $@"
                SELECT x.competition_id, x.pid, IFNULL(p.Name, ''), IFNULL(p.Surname, '')
                FROM (SELECT competition_id, player1_id AS pid FROM games WHERE competition_id IN ({comps}) AND player1_id IN ({players})
                      UNION
                      SELECT competition_id, player2_id FROM games WHERE competition_id IN ({comps}) AND player2_id IN ({players})) x
                LEFT JOIN PlayerDB p ON p.Id = x.pid";

            var byId = items.ToDictionary(i => i.Id);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                int pid = r.GetInt32(1);
                byId[r.GetInt32(0)].Marked.Add(new TtMarkedPlayer(pid, $"{r.GetString(2)} {r.GetString(3)}".Trim(), marks.Of(pid)));
            }

            foreach (var item in items)
                item.Marked = [.. item.Marked.OrderByDescending(m => m.Mark).ThenBy(m => m.Name)];
        }

        // ── One tournament ────────────────────────────────────────────────────

        public async Task<TtTournamentResults?> GetAsync(int competitionId, TtRankingKind kind)
        {
            await using var con = new SqliteConnection(_cs);
            await con.OpenAsync();

            var head = con.CreateCommand();
            head.CommandText = $@"
                SELECT c.name, ({NormDate}), c.coef, IFNULL(c.event_type, 'singles'), IFNULL(c.external_event_id, 0)
                FROM   competitions c WHERE c.id = $id";
            head.Parameters.AddWithValue("$id", competitionId);

            var model = new TtTournamentResults { Id = competitionId, Kind = kind };
            await using (var r = await head.ExecuteReaderAsync())
            {
                if (!await r.ReadAsync()) return null;
                model.Name      = r.IsDBNull(0) ? "" : r.GetString(0);
                model.Date      = DateTime.TryParse(r.IsDBNull(1) ? null : r.GetString(1), out var d) ? d : DateTime.MinValue;
                model.Coef      = r.IsDBNull(2) ? 0 : r.GetDouble(2);
                model.EventType = r.GetString(3);
                model.FromApi   = r.GetInt64(4) > 0;
            }

            // Games + players (with the ranking points stored on each game - used by the LGTF calculation)
            var points = new Dictionary<int, int>();   // first non-zero points of each player in this tournament
            var cmd = con.CreateCommand();
            cmd.CommandText = @"
                SELECT g.id, g.player1_id, g.player2_id, g.player1_sets, g.player2_sets,
                       IFNULL(g.player1_points, 0), IFNULL(g.player2_points, 0),
                       p1.Name, p1.Surname, p1.Gender, p2.Name, p2.Surname, p2.Gender
                FROM   games g
                LEFT JOIN PlayerDB p1 ON p1.Id = g.player1_id
                LEFT JOIN PlayerDB p2 ON p2.Id = g.player2_id
                WHERE  g.competition_id = $id
                ORDER  BY g.id";
            cmd.Parameters.AddWithValue("$id", competitionId);

            await using (var r = await cmd.ExecuteReaderAsync())
            {
                while (await r.ReadAsync())
                {
                    var g = new TtTournamentGame
                    {
                        Id = r.GetInt32(0), P1 = r.GetInt32(1), P2 = r.GetInt32(2),
                        S1 = r.IsDBNull(3) ? 0 : r.GetInt32(3), S2 = r.IsDBNull(4) ? 0 : r.GetInt32(4),
                    };
                    model.Games[g.Id] = g;

                    AddPlayer(model, g.P1, r, 7);
                    AddPlayer(model, g.P2, r, 10);

                    int pts1 = r.GetInt32(5), pts2 = r.GetInt32(6);
                    if (kind == TtRankingKind.Lgtf && pts1 > 0 && pts2 > 0 && g.S1 != g.S2)
                    {
                        bool p1Won = g.S1 > g.S2;
                        g.Change1 = RatingCalculator.Calculate(pts1, pts2, p1Won, model.Coef);
                        g.Change2 = RatingCalculator.Calculate(pts2, pts1, !p1Won, model.Coef);
                    }
                    if (pts1 > 0) points.TryAdd(g.P1, pts1);
                    if (pts2 > 0) points.TryAdd(g.P2, pts2);
                }
            }

            if (kind == TtRankingKind.Lgtf)
            {
                foreach (var p in model.Players.Values)
                    if (points.TryGetValue(p.Id, out var pts)) p.Points = pts;
            }
            else
            {
                await LoadAlternativeAsync(con, model);
            }

            // Per-player totals
            foreach (var g in model.Games.Values)
            {
                foreach (var pid in new[] { g.P1, g.P2 })
                {
                    var p = model.Players[pid];
                    p.Games++;
                    if (g.Winner == pid && g.S1 != g.S2) p.Wins++;
                }
            }

            if (kind == TtRankingKind.Lgtf)
            {
                foreach (var p in model.Players.Values)
                {
                    var changes = model.Games.Values.Where(g => g.Has(p.Id)).Select(g => g.ChangeOf(p.Id)).Where(c => c != null).ToList();
                    p.Change = changes.Count > 0 ? changes.Sum() : null;
                }
            }

            model.HasRatings = model.Games.Values.Any(g => g.Change1 != null);

            // Groups / brackets
            // API imports keep the API order of the games; old desktop imports don't (see TournamentStructureBuilder)
            model.Structure = TournamentStructureBuilder.Build(
                model.Games.Values.Select(g => new TsGame(g.Id, g.P1, g.P2, g.S1, g.S2)), ordered: model.FromApi,
                mergedGroups: TournamentStructureBuilder.UsesMergedGroups(model.Name));
            foreach (var p in model.Players.Values)
            {
                if (model.Structure.FinalPlaces.TryGetValue(p.Id, out var place))
                {
                    p.FinalPlace      = place;
                    p.FinalPlaceOrder = model.Structure.FinalPlaceOrder[p.Id];
                }
            }

            return model;
        }

        private static void AddPlayer(TtTournamentResults model, int id, SqliteDataReader r, int col)
        {
            if (model.Players.ContainsKey(id)) return;

            string name    = r.IsDBNull(col)     ? "" : r.GetString(col);
            string surname = r.IsDBNull(col + 1) ? "" : r.GetString(col + 1);
            string? gender = r.IsDBNull(col + 2) ? null : r.GetString(col + 2);

            model.Players[id] = new TtTournamentPlayer
            {
                Id     = id,
                Name   = string.IsNullOrWhiteSpace(name + surname) ? $"#{id}" : $"{name} {surname}".Trim(),
                Gender = string.IsNullOrWhiteSpace(gender) ? null : gender.Trim().ToLowerInvariant(),
            };
        }

        /// <summary>Alternative ranking: per-game changes and points before / after the tournament (tables may not exist yet).</summary>
        private static async Task LoadAlternativeAsync(SqliteConnection con, TtTournamentResults model)
        {
            try
            {
                var gcmd = con.CreateCommand();
                gcmd.CommandText = @"
                    SELECT r.game_id, r.player_id, r.points_after - r.points_before
                    FROM   rankings2_game_results r
                    JOIN   games g ON g.id = r.game_id
                    WHERE  g.competition_id = $id";
                gcmd.Parameters.AddWithValue("$id", model.Id);

                await using (var r = await gcmd.ExecuteReaderAsync())
                {
                    while (await r.ReadAsync())
                    {
                        if (!model.Games.TryGetValue(r.GetInt32(0), out var g)) continue;
                        int pid = r.GetInt32(1), change = r.GetInt32(2);
                        if (g.P1 == pid) g.Change1 = change;
                        else if (g.P2 == pid) g.Change2 = change;
                    }
                }

                var tcmd = con.CreateCommand();
                tcmd.CommandText = @"
                    SELECT player_id, points_before, points_after
                    FROM   rankings2_tournament_results
                    WHERE  competition_id = $id";
                tcmd.Parameters.AddWithValue("$id", model.Id);

                await using (var r = await tcmd.ExecuteReaderAsync())
                {
                    while (await r.ReadAsync())
                    {
                        if (!model.Players.TryGetValue(r.GetInt32(0), out var p)) continue;
                        p.Points = r.GetInt32(1);
                        p.Change = r.GetInt32(2) - r.GetInt32(1);
                    }
                }
            }
            catch (SqliteException)
            {
                // Alternative ranking tables not created yet - the page shows results without ratings
            }
        }
    }
}
