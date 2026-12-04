using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace MartinsWeb.Common.Services;

/// <summary>Sends a plain-text email. Swapped for a fake in tests so nothing is really sent.</summary>
public interface IEmailSender
{
    Task SendAsync(string toAddress, string subject, string body, CancellationToken ct = default);
}

/// <summary>
/// "Smtp" configuration section. The password must NOT be committed (the repo is public):
/// put it in appsettings.Secrets.json (git-ignored), user-secrets or the Smtp__Password env var.
/// For Gmail use an app password: https://myaccount.google.com/apppasswords
/// </summary>
public class SmtpOptions
{
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    /// <summary>Defaults to Username when empty.</summary>
    public string? FromAddress { get; set; }
    public string? FromName { get; set; }
}

public class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    public async Task SendAsync(string toAddress, string subject, string body, CancellationToken ct = default)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.Username) || string.IsNullOrWhiteSpace(o.Password))
            throw new InvalidOperationException(
                "SMTP is not configured: set Smtp:Username and Smtp:Password (see appsettings.Secrets.example.json).");

        using var client = new SmtpClient(o.Host, o.Port)
        {
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            EnableSsl = o.EnableSsl,
            Credentials = new NetworkCredential(o.Username, o.Password)
        };

        using var message = new MailMessage
        {
            From = new MailAddress(string.IsNullOrWhiteSpace(o.FromAddress) ? o.Username : o.FromAddress, o.FromName),
            Subject = subject,
            Body = body,
            IsBodyHtml = false
        };
        message.To.Add(toAddress);

        await client.SendMailAsync(message, ct);
    }
}
