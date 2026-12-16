using MartinsWeb.SecretSanta.Models;

namespace MartinsWeb.Tests.SecretSanta;

/// <summary>Made-up participants (the repo is public, so no real names/emails here).</summary>
internal static class TestData
{
    /// <summary>
    /// Same shape as the real family list: 3 couples + 3 singles, everyone with a last year giftee.
    /// Ids: 1-2, 3-4, 5-6 are couples; 7, 8, 9 are single.
    /// </summary>
    public static List<SecretSantaParticipant> Family() =>
    [
        P(1, "Anna",   spouse: 2,    lastYear: 3),
        P(2, "Jānis",  spouse: 1,    lastYear: 8),
        P(3, "Pēteris",spouse: 4,    lastYear: 2),
        P(4, "Ilze",   spouse: 3,    lastYear: 5),
        P(5, "Kārlis", spouse: 6,    lastYear: 4),
        P(6, "Līga",   spouse: 5,    lastYear: 7),
        P(7, "Marta",  spouse: null, lastYear: 1),
        P(8, "Oskars", spouse: null, lastYear: 9),
        P(9, "Rūta",   spouse: null, lastYear: 6),
    ];

    public static SecretSantaParticipant P(int id, string name, int? spouse = null, int? lastYear = null) => new()
    {
        Id = id,
        Name = name,
        Email = $"{name.ToLowerInvariant()}@example.com",
        SpouseId = spouse,
        LastYearGifteeId = lastYear
    };
}
