namespace MartinsWeb.SecretSanta.Services;

/// <summary>
/// Pure pairing logic: no database, no email. Unit-tested in MartinsWeb.Tests.
///
/// Unlike the old console version (which picked giftees greedily and could get
/// stuck on the last person and fail even when a valid answer existed), this:
///   1. tries random permutations, so every valid pairing is equally likely, and
///   2. if none are found that way, falls back to an exhaustive search, so it
///      returns null ONLY when no valid pairing exists at all.
/// </summary>
/// <param name="random">Pass a seeded Random in tests for repeatable results.</param>
/// <param name="maxRandomAttempts">Random tries before the exhaustive search (0 = search only).</param>
public class SecretSantaPairingGenerator(Random random, int maxRandomAttempts = SecretSantaPairingGenerator.DefaultMaxRandomAttempts)
{
    public const int DefaultMaxRandomAttempts = 10_000;

    private readonly Random _random = random;
    private readonly int _maxRandomAttempts = maxRandomAttempts;

    public SecretSantaPairingGenerator() : this(Random.Shared) { }

    public static bool IsAllowed(
        SecretSantaParticipant gifter, SecretSantaParticipant receiver,
        bool spouseRestriction, bool lastYearRestriction)
    {
        if (gifter.Id == receiver.Id) return false;
        if (spouseRestriction && (gifter.SpouseId == receiver.Id || receiver.SpouseId == gifter.Id)) return false;
        if (lastYearRestriction && gifter.LastYearGifteeId == receiver.Id) return false;

        return true;
    }

    /// <returns>One match per participant (everyone gives once and receives once), or null if impossible.</returns>
    public IReadOnlyList<SecretSantaMatch>? Generate(
        IReadOnlyList<SecretSantaParticipant> participants,
        bool spouseRestriction, bool lastYearRestriction)
    {
        if (participants.Select(p => p.Id).Distinct().Count() != participants.Count)
            throw new ArgumentException("Participant ids must be unique.", nameof(participants));
        if (participants.Count < 2) return null;

        bool Allowed(SecretSantaParticipant gifter, SecretSantaParticipant receiver) => IsAllowed(gifter, receiver, spouseRestriction, lastYearRestriction);

        // 1) Random permutations: uniform over all valid pairings.
        var giftees = participants.ToArray();
        for (int attempt = 0; attempt < _maxRandomAttempts; attempt++)
        {
            _random.Shuffle(giftees);
            bool valid = true;
            for (int i = 0; i < giftees.Length && valid; i++)
                valid = Allowed(participants[i], giftees[i]);

            if (valid)
                return participants.Select((g, i) => new SecretSantaMatch(g, giftees[i])).ToList();
        }

        // 2) Heavily restricted lists: exhaustive search (candidates shuffled to stay random).
        var assigned = new SecretSantaParticipant[participants.Count];
        var used = new HashSet<int>();
        return Search(0) ? participants.Select((g, i) => new SecretSantaMatch(g, assigned[i])).ToList() : null;

        bool Search(int index)
        {
            if (index == participants.Count) return true;
            var gifter = participants[index];
            var candidates = participants.Where(r => !used.Contains(r.Id) && Allowed(gifter, r)).ToArray();
            _random.Shuffle(candidates);
            foreach (var giftee in candidates)
            {
                assigned[index] = giftee;
                used.Add(giftee.Id);
                if (Search(index + 1)) return true;
                used.Remove(giftee.Id);
            }

            return false;
        }
    }
}
