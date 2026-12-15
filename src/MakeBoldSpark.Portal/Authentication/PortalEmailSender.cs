using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Identity.UI.Services;
using MimeKit;

namespace WebSpark.Portal.Authentication;

/// <summary>Identity delivery uses backend configuration; tokens and message bodies are never logged.</summary>
public sealed class PortalEmailSender(IConfiguration configuration) : IEmailSender
{
    public async Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        var settings = configuration.GetSection("Identity:Email");
        var host = settings["SmtpHost"] ?? throw new InvalidOperationException("Identity email delivery is not configured.");
        var from = settings["From"] ?? throw new InvalidOperationException("Identity email sender is not configured.");
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(from));
        message.To.Add(MailboxAddress.Parse(email));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = htmlMessage }.ToMessageBody();
        using var client = new SmtpClient();
        await client.ConnectAsync(host, settings.GetValue("Port", 587), SecureSocketOptions.StartTls);
        if (!string.IsNullOrWhiteSpace(settings["Username"]))
            await client.AuthenticateAsync(settings["Username"]!, settings["Password"] ?? string.Empty);
        await client.SendAsync(new MailKit.SendRequest(message));
        await client.DisconnectAsync(true);
    }
}
