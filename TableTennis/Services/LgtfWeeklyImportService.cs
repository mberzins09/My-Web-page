namespace MartinsWeb.TableTennis.Services
{
    /// <summary>
    /// Runs the LGTF imports automatically every Tuesday at 01:00 Latvian time:
    ///   1. Singles &amp; non-season teams   (same as the "Import Singles &amp; Teams" button)
    ///   2. Season teams                   (same as the "Import Season Teams" button, from 6 months back)
    /// Both imports skip what is already in the database, so re-running them is safe.
    /// The manual buttons on /lgtf-tt/admin keep working; the two can't overlap.
    /// </summary>
    public class LgtfWeeklyImportService : BackgroundService
    {
        private static readonly DayOfWeek RunDay  = DayOfWeek.Tuesday;
        private static readonly TimeSpan  RunTime = new(1, 0, 0);
        private static readonly TimeZoneInfo Latvia = TimeZoneInfo.FindSystemTimeZoneById("Europe/Riga");

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<LgtfWeeklyImportService> _log;

        public LgtfWeeklyImportService(IServiceScopeFactory scopeFactory, ILogger<LgtfWeeklyImportService> log)
        {
            _scopeFactory = scopeFactory;
            _log          = log;
        }

        protected override async Task ExecuteAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                DateTime nextUtc = GetNextRunUtc(DateTime.UtcNow);
                _log.LogInformation("LGTF weekly import scheduled for {NextRun:yyyy-MM-dd HH:mm} (Riga time)",
                    TimeZoneInfo.ConvertTimeFromUtc(nextUtc, Latvia));

                TimeSpan wait = nextUtc - DateTime.UtcNow;
                if (wait > TimeSpan.Zero)
                    await Task.Delay(wait, ct);

                try { await RunImportsAsync(ct); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
                catch (Exception ex) { _log.LogError(ex, "LGTF weekly import failed"); }
            }
        }

        private async Task RunImportsAsync(CancellationToken ct)
        {
            using var scope = _scopeFactory.CreateScope();
            var importer = scope.ServiceProvider.GetRequiredService<LgtfImportService>();

            void Progress(string msg)
            {
                if (!string.IsNullOrWhiteSpace(msg))
                    _log.LogInformation("[LGTF import] {Message}", msg.Trim());
            }

            _log.LogInformation("LGTF weekly import: singles & non-season teams");
            await importer.ImportSinglesAndTeamsAsync(Progress);

            ct.ThrowIfCancellationRequested();

            _log.LogInformation("LGTF weekly import: season teams");
            await importer.ImportSeasonTeamsAsync(DateTime.Today.AddMonths(-6), Progress);

            _log.LogInformation("LGTF weekly import finished");
        }

        /// <summary>Next Tuesday 01:00 in Riga (strictly after <paramref name="nowUtc"/>), returned as UTC.</summary>
        private static DateTime GetNextRunUtc(DateTime nowUtc)
        {
            DateTime nowRiga = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, Latvia);
            int daysAhead = ((int)RunDay - (int)nowRiga.DayOfWeek + 7) % 7;
            DateTime candidate = nowRiga.Date.AddDays(daysAhead) + RunTime;
            if (candidate <= nowRiga)
                candidate = candidate.AddDays(7);

            return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(candidate, DateTimeKind.Unspecified), Latvia);
        }
    }
}
