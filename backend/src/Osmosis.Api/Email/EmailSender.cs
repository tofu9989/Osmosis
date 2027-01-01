using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Osmosis.Api.Email;

public class EmailOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public SecureSocketOptions Security { get; set; } = SecureSocketOptions.StartTls;

    /// <summary>The one server that may receive mail without encryption, such as a local test inbox.</summary>
    public string PlaintextHost { get; set; } = "";

    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "Osmosis <no-reply@osmosis.local>";

    /// <summary>When no host is set, messages are written here as .eml files instead of being sent.</summary>
    public string PickupDirectory { get; set; } = "";

    public bool IsConfigured => Host.Length > 0 || PickupDirectory.Length > 0;

    public bool IsPlaintext => Host.Length > 0 && Host.Equals(PlaintextHost, StringComparison.OrdinalIgnoreCase);

    /// <summary>The automatic modes do not count, because an attacker can make them fall back to plain text.</summary>
    public bool IsSecure =>
        Host.Length == 0 || IsPlaintext || Security is SecureSocketOptions.StartTls or SecureSocketOptions.SslOnConnect;
}

public interface IEmailSender
{
    Task SendAsync(MimeMessage message, CancellationToken ct);
}

public class EmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(MimeMessage message, CancellationToken ct)
    {
        var settings = options.Value;
        message.From.Add(MailboxAddress.Parse(settings.From));

        if (settings.Host.Length == 0)
        {
            Directory.CreateDirectory(settings.PickupDirectory);
            await message.WriteToAsync(
                Path.Combine(settings.PickupDirectory, $"{Guid.CreateVersion7():N}.eml"), ct);
            return;
        }

        using var smtp = new SmtpClient { Timeout = 30_000 };
        await smtp.ConnectAsync(
            settings.Host, settings.Port, settings.IsPlaintext ? SecureSocketOptions.None : settings.Security, ct);
        if (settings.User.Length > 0)
        {
            await smtp.AuthenticateAsync(settings.User, settings.Password, ct);
        }
        await smtp.SendAsync(new SmtpSendRequest(message), ct);
        await smtp.DisconnectAsync(true, ct);
    }
}
