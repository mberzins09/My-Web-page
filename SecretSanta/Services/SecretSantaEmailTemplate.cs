using System.Text.RegularExpressions;

namespace MartinsWeb.SecretSanta.Services;

/// <summary>Fills {Gifter} / {Giftee} placeholders in the email subject and body.</summary>
public static class SecretSantaEmailTemplate
{
    public const string GifterPlaceholder = "{Gifter}";
    public const string GifteePlaceholder = "{Giftee}";

    public const string DefaultSubject = "Secret Santa Dāvanas!";

    public const string DefaultBody =
        "Sveiki {Gifter},\n\n" +
        "Tev šogad jāapdāvina {Giftee}!\n\n" +
        "Apdāvināšanas summa: no 20€ līdz 30€. Bet, ja sirds vēlas vairāk, tad uz priekšu.\n\n" +
        "Dāvanas!\nDāvanas!\nDāvanas!";

    /// <summary>Placeholders are case-insensitive, so {gifter} and {GIFTEE} work too.</summary>
    public static string Render(string template, string gifterName, string gifteeName)
    {
        var result = Regex.Replace(template, Regex.Escape(GifterPlaceholder), _ => gifterName, RegexOptions.IgnoreCase);
        return Regex.Replace(result, Regex.Escape(GifteePlaceholder), _ => gifteeName, RegexOptions.IgnoreCase);
    }
}
