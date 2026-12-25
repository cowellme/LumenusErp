using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.Extensions.Caching.Memory;

namespace LumenusErp.Services.English;

public sealed class PasswordResetMail(IConfiguration config, ILogger<PasswordResetMail> logger) : IDisposable
{
    private readonly MemoryCache cooldown = new(new MemoryCacheOptions { SizeLimit = 2000 });
    private readonly string? host = config["Mail:Host"];
    private readonly string? from = config["Mail:From"];
    private readonly string? origin = config["Mail:PublicOrigin"];

    public bool Enabled => !string.IsNullOrWhiteSpace(host) && !string.IsNullOrWhiteSpace(from)
        && Uri.TryCreate(origin, UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps;

    public async Task SendAsync(string userId, string email, string code)
    {
        if (!Enabled) return;
        lock (cooldown)
        {
            if (cooldown.TryGetValue(userId, out _)) return;
            cooldown.Set(userId, true, new MemoryCacheEntryOptions().SetSize(1)
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(2)));
        }

        // Never derive a password reset URL from the incoming Host header.
        var link = new Uri(new Uri(origin!), "/Account/ResetPassword?code=" + code);
        await Deliver(email, "Смена пароля English Studio", $"Чтобы изменить пароль, откройте ссылку:\n{link}\n\nЕсли вы не запрашивали смену пароля, проигнорируйте письмо.");
    }

    public async Task<bool> Deliver(string email, string subject, string body)
    {
        if (!Enabled) return false;
        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(from!, "English Studio"),
                Subject = subject,
                BodyEncoding = Encoding.UTF8,
                Body = body
            };
            message.To.Add(new MailAddress(email));
            using var smtp = new SmtpClient(host!, config.GetValue("Mail:Port", 587)) { EnableSsl = true };
            if (!string.IsNullOrEmpty(config["Mail:User"]))
                smtp.Credentials = new NetworkCredential(config["Mail:User"], config["Mail:Password"]);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await smtp.SendMailAsync(message, timeout.Token);
            return true;
        }
        catch (Exception ex) when (ex is SmtpException or OperationCanceledException or FormatException or InvalidOperationException)
        {
            logger.LogError("Mail delivery failed ({Reason})", ex.GetType().Name);
            return false;
        }
    }

    public void Dispose() => cooldown.Dispose();
}
