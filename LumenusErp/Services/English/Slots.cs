using LumenusErp.Data;
using Microsoft.EntityFrameworkCore;

namespace LumenusErp.Services.English;
public partial class EnglishScheduleService
{
    public async Task<List<StudioSlot>> Available(string id, bool teacher)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var owner = teacher ? id : await EnglishProfileService.TeacherOfAsync(db,id);
        return await db.Slots.AsNoTracking().Where(x => x.TeacherId == owner && x.Start > DateTime.UtcNow &&
            (teacher || x.StudentId == null || x.StudentId == id)).OrderBy(x => x.Start).ToListAsync();
    }

    private static Task Lock(ApplicationDbContext db, string id) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"EnglishProfiles\" WHERE \"UserId\" = {id} FOR UPDATE");

    public async Task<EnglishResult> Publish(string teacher, DateTime local, int minutes, TimeZoneInfo zone)
    {
        if (minutes is < 10 or > 240 || zone.IsInvalidTime(local) || zone.IsAmbiguousTime(local))
            return new("Выберите корректное время и длительность 10–240 минут.");
        var start = EnglishRoles.ToUtc(local,zone);
        if (start <= DateTime.UtcNow || start > DateTime.UtcNow.AddYears(1)) return new("Выберите будущее время в пределах года.");
        var end = start.AddMinutes(minutes);
        await using var db = await dbFactory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        await Lock(db,teacher);
        if (await db.Slots.AnyAsync(x => x.TeacherId == teacher && x.Start < end && x.End > start) ||
            await Busy(db,teacher,start,end)) return new("Это время уже занято.");
        db.Slots.Add(new StudioSlot { Id = Guid.NewGuid(), TeacherId = teacher, Start = start, End = end });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return EnglishResult.Success;
    }

    private static Task<bool> Busy(ApplicationDbContext db,string user,DateTime start,DateTime end) =>
        db.EnglishEvents.AnyAsync(e => e.OwnerId == user && e.StartsAt < end && e.StartsAt.AddMinutes(e.DurationMinutes) > start);

    public async Task<EnglishResult> Change(string user, bool teacher, Guid? oldId, Guid? newId, string? expected)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        await Lock(db,user);
        var owner = teacher ? user : await EnglishProfileService.TeacherOfAsync(db,user);
        if (owner == null) return new("Преподаватель не назначен.");
        if (!teacher) await Lock(db,owner);
        var slots = await db.Slots.Where(x => x.TeacherId == owner && x.Start > DateTime.UtcNow &&
            (x.Id == oldId || x.Id == newId)).ToListAsync();
        var old = slots.Find(x => x.Id == oldId);
        var next = slots.Find(x => x.Id == newId);
        var student = teacher ? expected : user;
        if ((oldId != null && (old == null || old.StudentId != student)) ||
            (newId != null && (next == null || next.StudentId != null || student == null)) ||
            oldId == newId) return new("Расписание изменилось. Обновите список.");
        if (next != null && await Busy(db,student!,next.Start,next.End)) return new("В это время есть личное событие.");
        if (old != null)
        {
            if (teacher && student == null) db.Slots.Remove(old);
            else old.StudentId = null;
        }
        if (next != null) next.StudentId = student;
        if (student != null)
        {
            foreach (var recipient in new[] { student, owner })
            {
                var profile = await db.EnglishProfiles.Where(p => p.UserId == recipient).Select(p => new { p.TimeZone, p.EmailUpdates, p.User!.Email }).SingleAsync();
                var zone = EnglishRoles.FindTimeZone(profile.TimeZone);
                string When(StudioSlot s) => EnglishRoles.ToLocal(s.Start,zone).ToString("dd.MM.yyyy HH:mm");
                var text = old == null ? $"Запись на занятие {When(next!)}" : next == null ?
                    $"Отмена занятия {When(old)}" : $"Перенос занятия с {When(old)} на {When(next)}";
                db.Notices.Add(new StudioNotice { Id = Guid.NewGuid(), Created = DateTime.UtcNow, Recipient = recipient, Text = text,
                    Attempts = profile.EmailUpdates && profile.Email != null && !profile.Email.EndsWith(".test", StringComparison.OrdinalIgnoreCase) ? 0 : 3 });
            }
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return EnglishResult.Success;
    }
}
