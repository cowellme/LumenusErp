using LumenusErp.Data;
using Microsoft.EntityFrameworkCore;

namespace LumenusErp.Services.English;

public class BookingMail(IDbContextFactory<ApplicationDbContext> factory, PasswordResetMail mail,
    ILogger<BookingMail> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!mail.Enabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var db = await factory.CreateDbContextAsync(stoppingToken);
                var since = DateTime.UtcNow.AddHours(-1);
                var pending = await (from n in db.Notices
                    join p in db.EnglishProfiles on n.Recipient equals p.UserId
                    where p.EmailUpdates && !n.Sent && n.Attempts < 3 && n.Created > since
                    orderby n.Created
                    select new { Notice = n, p.User!.Email }).Take(20).ToListAsync(stoppingToken);
                foreach (var row in pending)
                {
                    if (row.Email == null || row.Email.EndsWith(".test", StringComparison.OrdinalIgnoreCase)) continue;
                    row.Notice.Attempts++;
                    row.Notice.Sent = await mail.Deliver(row.Email, "English Studio · изменение расписания",
                        row.Notice.Text + "\n\nПроверьте календарь в кабинете. Отключить письма можно в профиле.");
                    await db.SaveChangesAsync(stoppingToken);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError("Schedule mail failed: {Type}", ex.GetType().Name);
            }
        }
    }
}
