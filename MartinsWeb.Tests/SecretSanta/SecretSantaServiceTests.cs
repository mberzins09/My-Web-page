using MartinsWeb.Common.Services;
using MartinsWeb.Data;
using MartinsWeb.SecretSanta.Models;
using MartinsWeb.SecretSanta.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MartinsWeb.Tests.SecretSanta;

/// <summary>Records emails instead of sending them. Addresses in FailFor throw like an SMTP error.</summary>
internal class FakeEmailSender : IEmailSender
{
    public List<(string To, string Subject, string Body)> Sent { get; } = [];
    public HashSet<string> FailFor { get; } = [];

    public Task SendAsync(string toAddress, string subject, string body, CancellationToken ct = default)
    {
        if (FailFor.Contains(toAddress)) throw new InvalidOperationException("SMTP down");
        Sent.Add((toAddress, subject, body));
        return Task.CompletedTask;
    }
}

/// <summary>Service tests against a real (in-memory) SQLite database, with fake email.</summary>
public sealed class SecretSantaServiceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly AppDbContext _db;
    private readonly FakeEmailSender _email = new();
    private readonly SecretSantaService _svc;
    private readonly List<string> _log = [];

    private static readonly SecretSantaDrawOptions Options =
        new(SpouseRestriction: true, LastYearRestriction: true, "Santa {Gifter}", "Hi {Gifter}, buy for {Giftee}");

    public SecretSantaServiceTests()
    {
        _connection.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _svc = new SecretSantaService(_db, new SecretSantaPairingGenerator(new Random(123)), _email);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private Task Log(string line) { _log.Add(line); return Task.CompletedTask; }

    private async Task SeedFamilyAsync()
    {
        var defaults = TestData.Family().Select(p => new SecretSantaDefaultParticipant
        {
            Name = p.Name,
            Email = p.Email,
            Spouse = TestData.Family().FirstOrDefault(s => s.Id == p.SpouseId)?.Name,
            LastYearGiftee = TestData.Family().FirstOrDefault(s => s.Id == p.LastYearGifteeId)?.Name
        }).ToList();
        Assert.Equal(9, await _svc.SeedDefaultsAsync(defaults));
    }

    [Fact]
    public async Task Seed_ResolvesNames_AndOnlyRunsOnEmptyTable()
    {
        await SeedFamilyAsync();
        var people = await _svc.GetParticipantsAsync();
        var anna = people.Single(p => p.Name == "Anna");

        Assert.Equal("Jānis", people.Single(p => p.Id == anna.SpouseId).Name);
        Assert.Equal("Pēteris", people.Single(p => p.Id == anna.LastYearGifteeId).Name);
        Assert.Equal(0, await _svc.SeedDefaultsAsync([new() { Name = "X", Email = "x@example.com" }]));
    }

    [Fact]
    public async Task RunDraw_EmailsEveryone_SavesPairs_AndUpdatesLastYearGiftee()
    {
        await SeedFamilyAsync();

        var draw = await _svc.RunDrawAsync(Options, Log);

        Assert.NotNull(draw);
        Assert.True(draw.Completed);
        Assert.Equal(9, _email.Sent.Count);
        Assert.Equal(9, _email.Sent.Select(e => e.To).Distinct().Count());
        Assert.Contains("Emails sent successfully.", _log);

        // Every email is personalised with the stored pair.
        var saved = await _db.SecretSantaPairings.AsNoTracking().ToListAsync();
        Assert.Equal(9, saved.Count);
        foreach (var pair in saved)
        {
            var email = _email.Sent.Single(e => e.To == pair.GifterEmail);
            Assert.Equal($"Santa {pair.GifterName}", email.Subject);
            Assert.Equal($"Hi {pair.GifterName}, buy for {pair.GifteeName}", email.Body);
        }

        // LastYearGiftee now points at this year's giftee.
        var people = await _db.SecretSantaParticipants.AsNoTracking().ToListAsync();
        Assert.All(saved, pair => Assert.Equal(pair.GifteeId, people.Single(p => p.Id == pair.GifterId).LastYearGifteeId));
    }

    [Fact]
    public async Task SecondDraw_RespectsLastYearGifteeFromFirstDraw()
    {
        await SeedFamilyAsync();
        await _svc.RunDrawAsync(Options, Log);
        var firstYear = await _db.SecretSantaPairings.AsNoTracking().ToDictionaryAsync(p => p.GifterId!.Value, p => p.GifteeId);

        var second = await _svc.RunDrawAsync(Options, Log);

        Assert.NotNull(second);
        Assert.All(second.Pairings, p => Assert.NotEqual(firstYear[p.GifterId!.Value], p.GifteeId));
    }

    [Fact]
    public async Task FailedEmail_KeepsLastYearGiftee_UntilResendSucceeds()
    {
        await SeedFamilyAsync();
        var before = await _db.SecretSantaParticipants.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.LastYearGifteeId);
        _email.FailFor.Add("marta@example.com");

        var draw = await _svc.RunDrawAsync(Options, Log);

        Assert.NotNull(draw);
        Assert.False(draw.Completed);
        Assert.Equal(8, _email.Sent.Count);
        Assert.Contains(_log, l => l.StartsWith("Failed to send email to Marta"));
        _db.ChangeTracker.Clear();
        Assert.Equal(before, await _db.SecretSantaParticipants.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.LastYearGifteeId));

        // Fix SMTP and resend: only Marta gets an email, then the draw completes.
        _email.FailFor.Clear();
        await _svc.ResendFailedAsync(draw.Id, Log);

        Assert.Equal(9, _email.Sent.Count);
        Assert.Equal(1, _email.Sent.Count(e => e.To == "marta@example.com"));
        Assert.True((await _db.SecretSantaDraws.AsNoTracking().SingleAsync()).Completed);
        Assert.NotEqual(before, await _db.SecretSantaParticipants.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.LastYearGifteeId));
    }

    [Fact]
    public async Task InactiveParticipants_AreLeftOut()
    {
        await SeedFamilyAsync();
        var oskars = (await _svc.GetParticipantsAsync()).Single(p => p.Name == "Oskars");
        Assert.Null(await _svc.SaveParticipantAsync(oskars.Id, oskars.Name, oskars.Email, isActive: false, oskars.SpouseId, oskars.LastYearGifteeId));

        var draw = await _svc.RunDrawAsync(Options, Log);

        Assert.Equal(8, draw!.Pairings.Count);
        Assert.DoesNotContain(draw.Pairings, p => p.GifterName == "Oskars" || p.GifteeName == "Oskars");
        Assert.DoesNotContain(_email.Sent, e => e.To == "oskars@example.com");
    }

    [Fact]
    public async Task ImpossibleDraw_SavesNothing_AndSendsNothing()
    {
        Assert.Null(await _svc.SaveParticipantAsync(null, "A", "a@example.com", true, null, null));
        var a = (await _svc.GetParticipantsAsync()).Single();
        Assert.Null(await _svc.SaveParticipantAsync(null, "B", "b@example.com", true, spouseId: a.Id, null));

        var draw = await _svc.RunDrawAsync(Options, Log);

        Assert.Null(draw);
        Assert.Contains("Could not generate valid pairings.", _log);
        Assert.Empty(_email.Sent);
        Assert.Empty(await _db.SecretSantaDraws.ToListAsync());
    }

    [Fact]
    public async Task Spouse_IsKeptSymmetric()
    {
        foreach (var n in new[] { "A", "B", "C" })
            Assert.Null(await _svc.SaveParticipantAsync(null, n, $"{n}@example.com", true, null, null));
        var ids = (await _svc.GetParticipantsAsync()).ToDictionary(p => p.Name, p => p.Id);

        await _svc.SaveParticipantAsync(ids["A"], "A", "A@example.com", true, spouseId: ids["B"], null);
        var people = (await _svc.GetParticipantsAsync()).ToDictionary(p => p.Name);
        Assert.Equal(ids["A"], people["B"].SpouseId);

        // A switches to C: B is unlinked, C now points to A.
        await _svc.SaveParticipantAsync(ids["A"], "A", "A@example.com", true, spouseId: ids["C"], null);
        people = (await _svc.GetParticipantsAsync()).ToDictionary(p => p.Name);
        Assert.Null(people["B"].SpouseId);
        Assert.Equal(ids["A"], people["C"].SpouseId);
        Assert.Equal(ids["C"], people["A"].SpouseId);
    }

    [Theory]
    [InlineData("", "x@example.com")]
    [InlineData("X", "not-an-email")]
    public async Task InvalidParticipant_IsRejected(string name, string email)
    {
        Assert.NotNull(await _svc.SaveParticipantAsync(null, name, email, true, null, null));
        Assert.Empty(await _svc.GetParticipantsAsync());
    }

    [Fact]
    public async Task DuplicateName_IsRejected()
    {
        Assert.Null(await _svc.SaveParticipantAsync(null, "Anna", "a@example.com", true, null, null));
        Assert.NotNull(await _svc.SaveParticipantAsync(null, "anna", "b@example.com", true, null, null));
    }

    [Fact]
    public async Task Delete_ClearsReferences_ButKeepsHistory()
    {
        await SeedFamilyAsync();
        await _svc.RunDrawAsync(Options, Log);
        var anna = (await _svc.GetParticipantsAsync()).Single(p => p.Name == "Anna");

        await _svc.DeleteParticipantAsync(anna.Id);
        _db.ChangeTracker.Clear();

        var people = await _db.SecretSantaParticipants.AsNoTracking().ToListAsync();
        Assert.Equal(8, people.Count);
        Assert.DoesNotContain(people, p => p.SpouseId == anna.Id || p.LastYearGifteeId == anna.Id);
        var history = await _db.SecretSantaPairings.AsNoTracking().ToListAsync();
        Assert.Equal(9, history.Count);
        Assert.Contains(history, p => p.GifterName == "Anna" && p.GifterId == null);
    }
}
