using LumenusErp.Data;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace LumenusErp.Services;

/// <summary>GET /media/{id}: отдача загруженных картинок с проверкой доступа по доступу к урокам English Studio.</summary>
public static class MediaEndpoints
{
    public static void MapMediaEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/english/materials/{id:guid}/download", async (Guid id, HttpContext ctx,
            IDbContextFactory<ApplicationDbContext> factory, CancellationToken ct) =>
        {
            var userId = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Results.Unauthorized();
            await using var db = await factory.CreateDbContextAsync(ct);
            var material = await db.EnglishMaterials.AsNoTracking().FirstOrDefaultAsync(m =>
                m.Id == id && (m.TeacherId == userId || db.EnglishProfiles.Any(p =>
                    p.UserId == userId && p.TeacherId == m.TeacherId && p.AllowDownloads)), ct);
            if (material is null || material.Content.Length == 0) return Results.NotFound();

            var text = material.Title + "\n\n" + material.Content;
            if (material.Url.Length > 0) text += "\n\n" + material.Url;
            ctx.Response.Headers.CacheControl = "private, no-store";
            return Results.File(System.Text.Encoding.UTF8.GetBytes(text), "text/plain; charset=utf-8",
                $"material-{id}.txt");
        }).RequireAuthorization();

        app.MapGet("/media/{id:guid}", async (Guid id, HttpContext ctx, IDbContextFactory<ApplicationDbContext> factory, MediaService media) =>
        {
            await using var db = await factory.CreateDbContextAsync();
            var file = await db.MediaFiles.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id);
            if (file is null)
            {
                return Results.NotFound();
            }

            var allowed = await CanSeeLessonPhotoAsync(db, id, ctx.User);
            var path = media.PathOf(file);
            if (!allowed || !File.Exists(path))
            {
                // 404, а не 401/403: не раскрываем существование закрытых файлов
                return Results.NotFound();
            }

            var headers = ctx.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
            headers.CacheControl = "private, no-store";
            return Results.File(path, file.ContentType);
        });
    }

    /// <summary>Фото урока видят автор урока и его ученики (урок опубликован).</summary>
    private static async Task<bool> CanSeeLessonPhotoAsync(ApplicationDbContext db, Guid mediaId, ClaimsPrincipal user)
    {
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return false;
        }
        return await db.EnglishLessons.AnyAsync(l => l.PhotoMediaId == mediaId
            && (l.TeacherId == userId || (l.Published && db.EnglishProfiles.Any(p => p.UserId == userId && p.TeacherId == l.TeacherId && p.AllowRecordings))));
    }
}
