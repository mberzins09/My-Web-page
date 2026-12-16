namespace MartinsWeb.SecretSanta.Models;

/// <summary>A person taking part in Secret Santa.</summary>
public class SecretSantaParticipant
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";

    /// <summary>Inactive participants stay in the list but are skipped by the draw.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Spouse/partner. Kept symmetric by <c>SecretSantaService</c>.</summary>
    public int? SpouseId { get; set; }
    public SecretSantaParticipant? Spouse { get; set; }

    /// <summary>Who this person gave a gift to last time. Updated automatically after a completed draw.</summary>
    public int? LastYearGifteeId { get; set; }
    public SecretSantaParticipant? LastYearGiftee { get; set; }
}

/// <summary>One "generate and send" run.</summary>
public class SecretSantaDraw
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int Year { get; set; }
    public bool SpouseRestriction { get; set; }
    public bool LastYearRestriction { get; set; }
    public string EmailSubject { get; set; } = "";
    /// <summary>Email template with {Gifter}/{Giftee} placeholders, kept so failed emails can be resent with the same text.</summary>
    public string EmailBody { get; set; } = "";

    /// <summary>True once every email was sent and LastYearGiftee values were updated.</summary>
    public bool Completed { get; set; }

    public List<SecretSantaPairing> Pairings { get; set; } = [];
}

/// <summary>
/// One gifter → giftee pair of a draw. Names/emails are copied here so the
/// history stays correct even if a participant is later renamed or deleted.
/// </summary>
public class SecretSantaPairing
{
    public int Id { get; set; }
    public int DrawId { get; set; }
    public SecretSantaDraw Draw { get; set; } = null!;

    public int? GifterId { get; set; }
    public string GifterName { get; set; } = "";
    public string GifterEmail { get; set; } = "";

    public int? GifteeId { get; set; }
    public string GifteeName { get; set; } = "";

    public bool EmailSent { get; set; }
    public DateTime? SentAt { get; set; }
    public string? Error { get; set; }
}

/// <summary>Settings chosen on the page for a new draw.</summary>
public record SecretSantaDrawOptions(
    bool SpouseRestriction,
    bool LastYearRestriction,
    string EmailSubject,
    string EmailBody);

/// <summary>A generated pair (not yet saved).</summary>
public record SecretSantaMatch(SecretSantaParticipant Gifter, SecretSantaParticipant Giftee);

/// <summary>
/// Shape of the "SecretSanta:DefaultParticipants" config entries used to seed an
/// empty participants table. Spouse/LastYearGiftee are names, like in the old console app.
/// </summary>
public class SecretSantaDefaultParticipant
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Spouse { get; set; }
    public string? LastYearGiftee { get; set; }
}
