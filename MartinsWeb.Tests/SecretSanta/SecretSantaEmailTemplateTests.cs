using MartinsWeb.SecretSanta.Services;

namespace MartinsWeb.Tests.SecretSanta;

public class SecretSantaEmailTemplateTests
{
    [Fact]
    public void ReplacesGifterAndGiftee()
    {
        var text = SecretSantaEmailTemplate.Render("Sveiki {Gifter}, tev jāapdāvina {Giftee}!", "Anna", "Jānis");
        Assert.Equal("Sveiki Anna, tev jāapdāvina Jānis!", text);
    }

    [Fact]
    public void PlaceholdersAreCaseInsensitive_AndCanRepeat()
    {
        var text = SecretSantaEmailTemplate.Render("{gifter} {GIFTER} → {giftee} {Giftee}", "A", "B");
        Assert.Equal("A A → B B", text);
    }

    [Fact]
    public void NamesWithSpecialCharactersAreInsertedAsIs()
    {
        // "$0" would be treated as a regex back-reference by a naive Regex.Replace.
        var text = SecretSantaEmailTemplate.Render("{Gifter}|{Giftee}", "$0", "{Gifter}");
        Assert.Equal("$0|{Gifter}", text);
    }

    [Fact]
    public void DefaultBody_ContainsBothPlaceholders()
    {
        Assert.Contains(SecretSantaEmailTemplate.GifterPlaceholder, SecretSantaEmailTemplate.DefaultBody);
        Assert.Contains(SecretSantaEmailTemplate.GifteePlaceholder, SecretSantaEmailTemplate.DefaultBody);
    }
}
