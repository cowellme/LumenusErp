using LumenusErp.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text.Json;

namespace LumenusErp.Services.English;

public record DemoLogin(string Email, string Password, string Role, string Name, string Teacher);

public sealed class StudioDemo(ApplicationDbContext db, UserManager<ApplicationUser> users,
    IDataProtectionProvider protection, IConfiguration config)
{
    private readonly IDataProtector protector = protection.CreateProtector("EnglishStudio.DemoLogins.v1");
    private string PathName => Path.Combine(config["DataProtection:KeysPath"] ?? "keys", "studio-demo.bin");

    public async Task Initialize(string ownerId)
    {
        var owner = await users.FindByIdAsync(ownerId);
        if (owner == null || !await users.IsInRoleAsync(owner, EnglishRoles.Teacher))
            throw new InvalidOperationException("Specify an existing teacher ID.");
        await using var tx = await db.Database.BeginTransactionAsync();
        if (!await users.IsInRoleAsync(owner, StudioService.Admin))
            Check(await users.AddToRoleAsync(owner, StudioService.Admin));
        if (File.Exists(PathName))
        {
            await tx.CommitAsync();
            return;
        }

        string[] teachers = ["Анна Ветрова", "Марк Лесин", "София Орлова"];
        string[] students = ["Алиса", "Денис", "Полина", "Лев", "Маша", "Илья", "Ева", "Артём", "Ника", "Максим"];
        var credentials = new List<DemoLogin>();
        var ids = new List<string>();
        for (int i = 0; i < teachers.Length + students.Length; i++)
        {
            bool teacher = i < teachers.Length;
            int n = teacher ? i : i - teachers.Length;
            int group = n < 4 ? 0 : n < 7 ? 1 : 2;
            var role = teacher ? EnglishRoles.Teacher : EnglishRoles.Student;
            var name = teacher ? teachers[n] : students[n];
            var email = $"{role.ToLowerInvariant()}{n + 1:00}@studio.test";
            var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)) + "a8!";
            var user = new ApplicationUser { UserName = email, Email = email };
            Check(await users.CreateAsync(user, password));
            Check(await users.AddToRoleAsync(user, role));
            db.EnglishProfiles.Add(new EnglishProfile { UserId = user.Id, FirstName = name, LastName = "· Тест",
                TeacherId = teacher ? null : ids[group], CreatedAt = DateTime.UtcNow });
            if (teacher)
            {
                ids.Add(user.Id);
                await EnglishSeed.EnsureSeededForTeacherAsync(db, user.Id);
            }
            credentials.Add(new(email, password, role, name, teacher ? "" : teachers[group]));
        }
        await db.SaveChangesAsync();
        var temp = PathName + "." + Guid.NewGuid();
        await File.WriteAllBytesAsync(temp, protector.Protect(JsonSerializer.SerializeToUtf8Bytes(credentials)));
        File.Move(temp, PathName);
        try { await tx.CommitAsync(); }
        catch { File.Delete(PathName); throw; }
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(string.Join(", ", result.Errors.Select(x => x.Code)));
    }

    public async Task<List<DemoLogin>> ReadForAdmin(HttpContext context)
    {
        var user = await users.GetUserAsync(context.User);
        if (user == null || !await users.IsInRoleAsync(user, StudioService.Admin) || !File.Exists(PathName)) return [];
        var bytes = protector.Unprotect(await File.ReadAllBytesAsync(PathName));
        var entries = JsonSerializer.Deserialize<List<DemoLogin>>(bytes)!;
        var profiles = await db.EnglishProfiles.AsNoTracking().Include(p => p.User).ToListAsync();
        var names = profiles.ToDictionary(x => x.UserId, x => x.DisplayName);
        return entries.Select(e =>
        {
            var profile = profiles.FirstOrDefault(p => p.User?.Email == e.Email);
            return e with { Teacher = e.Role == EnglishRoles.Teacher ? "—" :
                names.GetValueOrDefault(profile?.TeacherId ?? "", "Не назначен") };
        }).ToList();
    }
}
