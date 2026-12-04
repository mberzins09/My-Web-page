using MartinsWeb.SecretSanta.Models;
using MartinsWeb.SecretSanta.Services;
using static MartinsWeb.Tests.SecretSanta.TestData;

namespace MartinsWeb.Tests.SecretSanta;

public class SecretSantaPairingGeneratorTests
{
    private const int Runs = 500;

    private static void AssertValidAssignment(
        IReadOnlyList<SecretSantaParticipant> participants, IReadOnlyList<SecretSantaMatch>? matches)
    {
        Assert.NotNull(matches);
        Assert.Equal(participants.Count, matches.Count);
        // Everyone gives exactly once and receives exactly once.
        Assert.Equal(participants.Select(p => p.Id).Order(), matches.Select(m => m.Gifter.Id).Order());
        Assert.Equal(participants.Select(p => p.Id).Order(), matches.Select(m => m.Giftee.Id).Order());
        Assert.All(matches, m => Assert.NotEqual(m.Gifter.Id, m.Giftee.Id));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void EveryoneGivesAndReceivesExactlyOnce(bool spouse, bool lastYear)
    {
        var family = Family();
        var generator = new SecretSantaPairingGenerator(new Random(1));

        for (int i = 0; i < Runs; i++)
            AssertValidAssignment(family, generator.Generate(family, spouse, lastYear));
    }

    [Fact]
    public void SpouseRestriction_NobodyGetsTheirSpouse()
    {
        var family = Family();
        var generator = new SecretSantaPairingGenerator(new Random(2));

        for (int i = 0; i < Runs; i++)
        {
            var matches = generator.Generate(family, spouseRestriction: true, lastYearRestriction: false)!;
            Assert.All(matches, m => Assert.NotEqual(m.Gifter.SpouseId, m.Giftee.Id));
        }
    }

    [Fact]
    public void LastYearRestriction_NobodyGetsLastYearsGiftee()
    {
        var family = Family();
        var generator = new SecretSantaPairingGenerator(new Random(3));

        for (int i = 0; i < Runs; i++)
        {
            var matches = generator.Generate(family, spouseRestriction: false, lastYearRestriction: true)!;
            Assert.All(matches, m => Assert.NotEqual(m.Gifter.LastYearGifteeId, m.Giftee.Id));
        }
    }

    [Fact]
    public void WithoutRestrictions_SpousesAndLastYearGifteesCanStillBeDrawn()
    {
        var family = Family();
        var generator = new SecretSantaPairingGenerator(new Random(4));
        var all = Enumerable.Range(0, Runs).SelectMany(_ => generator.Generate(family, false, false)!).ToList();

        Assert.Contains(all, m => m.Gifter.SpouseId == m.Giftee.Id);
        Assert.Contains(all, m => m.Gifter.LastYearGifteeId == m.Giftee.Id);
    }

    [Fact]
    public void ImpossibleRestrictions_ReturnNull()
    {
        // A and B are a couple, C is single: A and B can only give to C, so no valid pairing exists.
        List<SecretSantaParticipant> people = [P(1, "A", spouse: 2), P(2, "B", spouse: 1), P(3, "C")];

        Assert.Null(new SecretSantaPairingGenerator(new Random(5)).Generate(people, spouseRestriction: true, lastYearRestriction: false));
    }

    [Fact]
    public void TwoPeople_GiveToEachOther()
    {
        List<SecretSantaParticipant> people = [P(1, "A"), P(2, "B")];
        var matches = new SecretSantaPairingGenerator(new Random(6)).Generate(people, false, false)!;

        Assert.Contains(matches, m => m.Gifter.Id == 1 && m.Giftee.Id == 2);
        Assert.Contains(matches, m => m.Gifter.Id == 2 && m.Giftee.Id == 1);
    }

    [Fact]
    public void FewerThanTwoPeople_ReturnNull()
    {
        var generator = new SecretSantaPairingGenerator(new Random(7));
        Assert.Null(generator.Generate([], false, false));
        Assert.Null(generator.Generate([P(1, "A")], false, false));
    }

    [Fact]
    public void DuplicateIds_Throw()
    {
        var generator = new SecretSantaPairingGenerator(new Random(8));
        Assert.Throws<ArgumentException>(() => generator.Generate([P(1, "A"), P(1, "B")], false, false));
    }

    [Fact]
    public void ExhaustiveSearchFallback_FindsValidPairing()
    {
        // maxRandomAttempts: 0 skips the random phase so only the backtracking search runs.
        var family = Family();
        var generator = new SecretSantaPairingGenerator(new Random(9), maxRandomAttempts: 0);

        for (int i = 0; i < 50; i++)
        {
            var matches = generator.Generate(family, spouseRestriction: true, lastYearRestriction: true);
            AssertValidAssignment(family, matches);
            Assert.All(matches!, m => Assert.True(SecretSantaPairingGenerator.IsAllowed(m.Gifter, m.Giftee, true, true)));
        }
    }

    [Fact]
    public void SameSeed_GivesSameResult()
    {
        var family = Family();
        var a = new SecretSantaPairingGenerator(new Random(42)).Generate(family, true, true)!;
        var b = new SecretSantaPairingGenerator(new Random(42)).Generate(family, true, true)!;

        Assert.Equal(a.Select(m => (m.Gifter.Id, m.Giftee.Id)), b.Select(m => (m.Gifter.Id, m.Giftee.Id)));
    }

    [Fact]
    public void ValidPairingsAreEquallyLikely()
    {
        // 3 people, no restrictions: only two valid circles exist (1→2→3→1 and 1→3→2→1).
        List<SecretSantaParticipant> people = [P(1, "A"), P(2, "B"), P(3, "C")];
        var generator = new SecretSantaPairingGenerator(new Random(10));

        int firstCircle = Enumerable.Range(0, 2000)
            .Count(_ => generator.Generate(people, false, false)!.Single(m => m.Gifter.Id == 1).Giftee.Id == 2);

        Assert.InRange(firstCircle, 850, 1150); // ~50 %
    }
}
