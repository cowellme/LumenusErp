using LumenusErp.Data;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace LumenusErp.Services.English;

public record StudioPerson(string Id, string Name, string Email, string? TeacherId, int Balance, int Attended, int Missed);
public record StudioOverview(List<StudioPerson> Students, List<StudioPerson> Teachers, int OpenBookings);
public record StudioAccount(string Name, bool Editable, List<StudioEntry> History)
{
    public int Balance => History.Where(x => x.VoidedAt == null).Sum(x => x.Delta);
}

public class StudioService(IDbContextFactory<ApplicationDbContext> factory, AuthenticationStateProvider auth,
    IServiceScopeFactory scopes)
{
    public const string Admin = "StudioAdmin";
    private async Task<string> Caller()
    {
        var user = (await auth.GetAuthenticationStateAsync()).User;
        return user.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
    }

    private static IQueryable<string> Members(ApplicationDbContext db, string role) =>
        from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
        where r.Name == role select ur.UserId;

    private async Task RequireAdmin(ApplicationDbContext db)
    {
        if (!await Members(db, Admin).ContainsAsync(await Caller())) throw new UnauthorizedAccessException();
    }

    public async Task<(Dictionary<string,string>,List<FamilyLink>)> Families()
    {
        await using var db = await factory.CreateDbContextAsync();
        await RequireAdmin(db);
        var ids = Members(db,EnglishRoles.Parent);
        return (await db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id,u => u.Email!),
            await db.Families.AsNoTracking().ToListAsync());
    }

    public async Task<EnglishResult> Link(string parent, string student, bool add)
    {
        await using var db = await factory.CreateDbContextAsync();
        await RequireAdmin(db);
        if (!await Members(db,EnglishRoles.Parent).ContainsAsync(parent) ||
            !await Members(db,EnglishRoles.Student).ContainsAsync(student)) return new("Проверьте роли.");
        if (add)
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO \"Families\" (\"ParentId\",\"StudentId\") VALUES ({parent},{student}) ON CONFLICT DO NOTHING");
        else await db.Families.Where(f => f.ParentId == parent && f.StudentId == student).ExecuteDeleteAsync();
        return EnglishResult.Success;
    }

    public async Task<StudioOverview> Overview()
    {
        await using var db = await factory.CreateDbContextAsync();
        await RequireAdmin(db);
        var teachers = await Members(db, EnglishRoles.Teacher).ToListAsync();
        var students = await Members(db, EnglishRoles.Student).ToListAsync();
        var stats = await db.StudioEntries.Where(x => x.VoidedAt == null).GroupBy(x => x.StudentId)
            .Select(g => new { Id = g.Key, Balance = g.Sum(x => x.Delta),
                Attended = g.Count(x => x.Kind == "attended"), Missed = g.Count(x => x.Kind == "missed") })
            .ToDictionaryAsync(x => x.Id);
        var profiles = await db.EnglishProfiles.AsNoTracking().Include(p => p.User).ToListAsync();
        var people = profiles.Select(p =>
        {
            var s = stats.GetValueOrDefault(p.UserId);
            return new StudioPerson(p.UserId, p.DisplayName, p.User?.Email ?? "", p.TeacherId,
                s?.Balance ?? 0, s?.Attended ?? 0, s?.Missed ?? 0);
        }).OrderBy(p => p.Name).ToList();
        return new(people.Where(p => students.Contains(p.Id)).ToList(),
            people.Where(p => teachers.Contains(p.Id)).ToList(), await db.EnglishBookings.CountAsync(b => !b.Handled));
    }

    public async Task<EnglishResult> Assign(string id, string? previous, string? next)
    {
        await using var db = await factory.CreateDbContextAsync();
        await RequireAdmin(db);
        if (!await Members(db, EnglishRoles.Student).ContainsAsync(id) ||
            next != null && !await Members(db, EnglishRoles.Teacher).ContainsAsync(next)) return new("Проверьте выбранные аккаунты.");
        if (previous == next) return EnglishResult.Success;
        await using var tx = await db.Database.BeginTransactionAsync();
        if (await db.EnglishProfiles.Where(p => p.UserId == id && p.TeacherId == previous)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.TeacherId, next)) != 1)
            return new("Преподаватель уже изменён. Обновите страницу.");
        await db.Slots.Where(x => x.StudentId == id && x.Start > DateTime.UtcNow).ExecuteUpdateAsync(s => s.SetProperty(x => x.StudentId, (string?)null));
        await db.EnglishGroupMembers.Where(m => m.StudentId == id).ExecuteDeleteAsync();
        await tx.CommitAsync();
        return EnglishResult.Success;
    }

    public async Task<EnglishResult> Create(string name, string email, string password, string role)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await RequireAdmin(db);
        if (!EnglishRoles.All.Contains(role) || string.IsNullOrWhiteSpace(name) || password.Length < 10)
            return new("Укажите имя и пароль от 10 символов.");
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { Email = email.Trim(), UserName = email.Trim() };
        await using var tx = await db.Database.BeginTransactionAsync();
        var result = await users.CreateAsync(user, password);
        if (result.Succeeded) result = await users.AddToRoleAsync(user, role);
        if (!result.Succeeded) return new(string.Join(" ", result.Errors.Select(e => e.Description)));
        db.EnglishProfiles.Add(new EnglishProfile { UserId = user.Id, FirstName = EnglishRoles.Clip(name, 100), CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return EnglishResult.Success;
    }

    private static async Task<bool> CanEdit(ApplicationDbContext db, string actor, string id) =>
        await Members(db, EnglishRoles.Student).ContainsAsync(id) &&
        (await Members(db, Admin).ContainsAsync(actor) ||
        await Members(db, EnglishRoles.Teacher).ContainsAsync(actor) && await EnglishProfileService.IsStudentOfAsync(db, actor, id));

    public async Task<StudioAccount?> Account(string id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await Caller();
        var editable = await CanEdit(db, actor, id);
        if (!editable && actor != id) return null;
        var profile = await db.EnglishProfiles.AsNoTracking().Include(p => p.User).SingleOrDefaultAsync(p => p.UserId == id);
        if (profile == null) return null;
        return new(profile.DisplayName, editable, await db.StudioEntries.AsNoTracking().Where(x => x.StudentId == id)
            .OrderByDescending(x => x.Day).ThenByDescending(x => x.CreatedAt).ToListAsync());
    }

    public async Task<EnglishResult> Record(string id, Guid operation, string kind, int count, DateOnly day, string note, Guid? undo)
    {
        var actor = await Caller();
        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        // Serialize balance changes and teacher transfers on the same student row.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"EnglishProfiles\" WHERE \"UserId\" = {id} FOR UPDATE");
        if (!await CanEdit(db, actor, id)) return new("Нет доступа к ученику.");
        var history = db.StudioEntries.Where(x => x.StudentId == id && x.VoidedAt == null);
        var balance = await history.SumAsync(x => x.Delta);
        if (undo is Guid entryId)
        {
            var entry = await history.SingleOrDefaultAsync(x => x.Id == entryId);
            if (entry == null) return new("Запись уже отменена.");
            if (balance < entry.Delta) return new("Часть абонемента уже использована.");
            entry.VoidedAt = DateTime.UtcNow;
            entry.VoidedBy = actor;
        }
        else
        {
            if (await db.StudioEntries.AnyAsync(x => x.Id == operation)) return EnglishResult.Success;
            if (kind is not ("pack" or "attended" or "missed" or "cancelled") || kind == "pack" && count is < 1 or > 500)
                return new("Проверьте тип операции и количество занятий (1–500).");
            var zone = await db.EnglishProfiles.Where(x => x.UserId == actor).Select(x => x.TimeZone).SingleAsync();
            if (day == default || day > DateOnly.FromDateTime(EnglishRoles.ToLocal(DateTime.UtcNow, EnglishRoles.FindTimeZone(zone))))
                return new("Укажите сегодняшнюю или прошедшую дату.");
            var delta = kind == "pack" ? count : kind == "attended" ? -1 : 0;
            if (balance + delta < 0) return new("На балансе нет занятий. Добавьте абонемент.");
            db.StudioEntries.Add(new StudioEntry { Id = operation, AuthorId = actor, StudentId = id,
                Day = day, Kind = kind, Delta = delta, Note = EnglishRoles.Clip(note, 300), CreatedAt = DateTime.UtcNow });
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return EnglishResult.Success;
    }
}
