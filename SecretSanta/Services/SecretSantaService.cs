using System.Net.Mail;
using Microsoft.EntityFrameworkCore;

namespace MartinsWeb.SecretSanta.Services;

/// <summary>
/// Database + email side of Secret Santa. Pairing logic lives in
/// <see cref="SecretSantaPairingGenerator"/>, email text in <see cref="SecretSantaEmailTemplate"/>.
/// </summary>
public class SecretSantaService(
    AppDbContext db,
    SecretSantaPairingGenerator generator,
    IEmailSender emailSender)
{
    // ── Participants ──────────────────────────────────────────────────────────

    /// <summary>
    /// Detached copies (no tracking), so the page can bind its inputs straight to them
    /// without half-typed values leaking into the DbContext before Save validates them.
    /// </summary>
    public Task<List<SecretSantaParticipant>> GetParticipantsAsync() =>
        db.SecretSantaParticipants.AsNoTracking().OrderBy(p => p.Name).ToListAsync();

    /// <summary>Creates (id == null) or updates a participant. Returns an error message, or null on success.</summary>
    public async Task<string?> SaveParticipantAsync(int? id, string name, string email, bool isActive, int? spouseId, int? lastYearGifteeId)
    {
        name = name.Trim();
        email = email.Trim();
        if (name.Length == 0) return "Name is required.";
        if (!MailAddress.TryCreate(email, out _)) return "Email is not valid.";

        // Small table: load everything so spouse links can be fixed on both sides.
        var all = await db.SecretSantaParticipants.ToListAsync();
        if (all.Any(p => p.Id != id && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
            return $"A participant named '{name}' already exists.";

        SecretSantaParticipant participant;
        if (id == null)
        {
            participant = new SecretSantaParticipant();
            db.SecretSantaParticipants.Add(participant);
        }
        else
        {
            participant = all.FirstOrDefault(p => p.Id == id) ?? throw new InvalidOperationException("Participant not found.");
            if (spouseId == id) return "A participant can't be their own spouse.";
            if (lastYearGifteeId == id) return "A participant can't be their own last year giftee.";
        }

        participant.Name = name;
        participant.Email = email;
        participant.IsActive = isActive;
        participant.LastYearGifteeId = lastYearGifteeId;
        await db.SaveChangesAsync(); // new participants get their Id here

        SetSpouse(participant, spouseId == null ? null : all.FirstOrDefault(p => p.Id == spouseId), all);
        await db.SaveChangesAsync();
        return null;
    }

    /// <summary>Keeps spouse links symmetric: A.Spouse = B ⇔ B.Spouse = A.</summary>
    private static void SetSpouse(SecretSantaParticipant p, SecretSantaParticipant? spouse, List<SecretSantaParticipant> all)
    {
        // Unlink whoever pointed at p, and p's previous spouse.
        foreach (var other in all.Where(o => o.Id != p.Id && o.SpouseId == p.Id && o.Id != spouse?.Id))
            other.SpouseId = null;
        if (spouse != null)
        {
            // The new spouse's previous partner loses their link.
            foreach (var other in all.Where(o => o.Id != p.Id && o.SpouseId == spouse.Id))
                other.SpouseId = null;
            spouse.SpouseId = p.Id;
        }
        p.SpouseId = spouse?.Id;
    }

    public async Task DeleteParticipantAsync(int id)
    {
        var all = await db.SecretSantaParticipants.ToListAsync();
        var participant = all.FirstOrDefault(p => p.Id == id);
        if (participant == null) return;
        foreach (var p in all)
        {
            if (p.SpouseId == id) p.SpouseId = null;
            if (p.LastYearGifteeId == id) p.LastYearGifteeId = null;
        }
        db.SecretSantaParticipants.Remove(participant);
        await db.SaveChangesAsync();
    }

    /// <summary>Fills an EMPTY participants table from config. Returns how many were added.</summary>
    public async Task<int> SeedDefaultsAsync(IReadOnlyList<SecretSantaDefaultParticipant> defaults)
    {
        if (defaults.Count == 0 || await db.SecretSantaParticipants.AnyAsync()) return 0;

        var created = defaults.Select(d => new SecretSantaParticipant { Name = d.Name.Trim(), Email = d.Email.Trim() }).ToList();
        db.SecretSantaParticipants.AddRange(created);
        await db.SaveChangesAsync();

        var byName = created.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < defaults.Count; i++)
        {
            if (defaults[i].Spouse is { } s && byName.TryGetValue(s.Trim(), out var spouse)) created[i].SpouseId = spouse.Id;
            if (defaults[i].LastYearGiftee is { } g && byName.TryGetValue(g.Trim(), out var giftee)) created[i].LastYearGifteeId = giftee.Id;
        }
        await db.SaveChangesAsync();
        return created.Count;
    }

    // ── Draws ─────────────────────────────────────────────────────────────────

    public Task<List<SecretSantaDraw>> GetDrawsAsync() =>
        db.SecretSantaDraws.Include(d => d.Pairings).OrderByDescending(d => d.CreatedAt).ToListAsync();

    /// <summary>
    /// Generates pairings for all active participants, saves them, emails every gifter
    /// and, when ALL emails were sent, sets each gifter's LastYearGiftee.
    /// Returns null if no valid pairing exists. <paramref name="log"/> receives progress lines.
    /// </summary>
    public async Task<SecretSantaDraw?> RunDrawAsync(
        SecretSantaDrawOptions options, Func<string, Task> log, CancellationToken ct = default)
    {
        var active = await db.SecretSantaParticipants.Where(p => p.IsActive).OrderBy(p => p.Name).ToListAsync(ct);
        await log($"Participants ({active.Count}): {string.Join(", ", active.Select(p => p.Name))}");
        await log($"Spouse restriction: {OnOff(options.SpouseRestriction)}, last year restriction: {OnOff(options.LastYearRestriction)}");

        if (string.IsNullOrWhiteSpace(options.EmailSubject) || string.IsNullOrWhiteSpace(options.EmailBody))
        {
            await log("Email subject and body are required.");
            return null;
        }

        var matches = active.Count < 2 ? null
            : generator.Generate(active, options.SpouseRestriction, options.LastYearRestriction);
        if (matches == null)
        {
            await log("Could not generate valid pairings.");
            return null;
        }

        var draw = new SecretSantaDraw
        {
            Year = DateTime.Now.Year,
            SpouseRestriction = options.SpouseRestriction,
            LastYearRestriction = options.LastYearRestriction,
            EmailSubject = options.EmailSubject,
            EmailBody = options.EmailBody,
            Pairings = matches.Select(m => new SecretSantaPairing
            {
                GifterId = m.Gifter.Id,
                GifterName = m.Gifter.Name,
                GifterEmail = m.Gifter.Email,
                GifteeId = m.Giftee.Id,
                GifteeName = m.Giftee.Name
            }).ToList()
        };
        db.SecretSantaDraws.Add(draw);
        await db.SaveChangesAsync(ct);
        await log($"Pairings generated and saved (draw #{draw.Id}). Sending emails...");

        await SendPendingAsync(draw, log, ct);
        return draw;
    }

    /// <summary>Retries the emails of a draw that failed earlier (same pairs, same text).</summary>
    public async Task ResendFailedAsync(int drawId, Func<string, Task> log, CancellationToken ct = default)
    {
        var draw = await db.SecretSantaDraws.Include(d => d.Pairings).FirstOrDefaultAsync(d => d.Id == drawId, ct);
        if (draw == null) { await log($"Draw #{drawId} not found."); return; }
        if (draw.Completed) { await log($"Draw #{drawId} is already complete."); return; }

        await log($"Resending failed emails of draw #{drawId}...");
        await SendPendingAsync(draw, log, ct);
    }

    private async Task SendPendingAsync(SecretSantaDraw draw, Func<string, Task> log, CancellationToken ct)
    {
        foreach (var pairing in draw.Pairings.Where(p => !p.EmailSent))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await emailSender.SendAsync(
                    pairing.GifterEmail,
                    SecretSantaEmailTemplate.Render(draw.EmailSubject, pairing.GifterName, pairing.GifteeName),
                    SecretSantaEmailTemplate.Render(draw.EmailBody, pairing.GifterName, pairing.GifteeName),
                    ct);
                pairing.EmailSent = true;
                pairing.SentAt = DateTime.UtcNow;
                pairing.Error = null;
                await log($"Email sent to {pairing.GifterName}");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                pairing.Error = ex.Message;
                await log($"Failed to send email to {pairing.GifterName} ({pairing.GifterEmail}): {ex.Message}");
            }
            // Save after every email so a crash midway doesn't lose who already got theirs.
            await db.SaveChangesAsync(CancellationToken.None);
        }

        int failed = draw.Pairings.Count(p => !p.EmailSent);
        if (failed > 0)
        {
            await log($"{failed} email(s) failed. Fix the problem and press \"Resend failed\" for draw #{draw.Id}. " +
                      "LastYearGiftee is updated only after every email is sent.");
            return;
        }

        var gifterIds = draw.Pairings.Where(p => p.GifterId != null).Select(p => p.GifterId!.Value).ToList();
        var gifters = await db.SecretSantaParticipants.Where(p => gifterIds.Contains(p.Id)).ToListAsync(CancellationToken.None);
        foreach (var gifter in gifters)
            gifter.LastYearGifteeId = draw.Pairings.First(p => p.GifterId == gifter.Id).GifteeId;
        draw.Completed = true;
        await db.SaveChangesAsync(CancellationToken.None);

        await log("Emails sent successfully.");
        await log($"LastYearGiftee updated for {gifters.Count} participant(s).");
    }

    private static string OnOff(bool value) => value ? "on" : "off";
}
