using LumenusErp.Components;
using LumenusErp.Components.Account;
using LumenusErp.Data;
using LumenusErp.Services;
using LumenusErp.Services.English;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using System.Text.Encodings.Web;
using System.Text.Unicode;

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);
// Add services to the container.
// Кириллица в <title>/мета-тегах как есть, а не &#x...; — сырой HTML читают AI-краулеры
builder.Services.AddSingleton(HtmlEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Latin1Supplement, UnicodeRanges.Cyrillic, UnicodeRanges.GeneralPunctuation));

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityUserAccessor>();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    })
    .AddIdentityCookies();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

// Фабрика нужна Blazor-компонентам (короткоживущий контекст на операцию); Identity и остальной
// код получают обычный scoped-контекст, созданный той же фабрикой.
builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString));
builder.Services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContext());

var keysPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(keysPath))
{
    builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(keysPath));
}

builder.Services.AddSingleton<MediaService>();
// English Studio: scoped — EnglishProfileService использует UserManager
builder.Services.AddScoped<EnglishProfileService>();
builder.Services.AddScoped<StudioService>();
builder.Services.AddSingleton<Classroom>();
builder.Services.AddScoped<StudioDemo>();
builder.Services.AddScoped<EnglishProgressService>();
builder.Services.AddScoped<EnglishLessonService>();
builder.Services.AddScoped<EnglishTestService>();
builder.Services.AddScoped<EnglishHomeworkService>();
builder.Services.AddScoped<EnglishLibraryService>();
builder.Services.AddScoped<EnglishScheduleService>();
builder.Services.AddScoped<EnglishMessageService>();

builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddIdentityCore<ApplicationUser>(options => options.SignIn.RequireConfirmedAccount = false)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddSingleton<PasswordResetMail>();
builder.Services.AddHostedService<BookingMail>();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/english/login";
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.Redirect(context.HttpContext.User.IsInRole(EnglishRoles.Parent) ? "/english/family" : "/english/home");
        return Task.CompletedTask;
    };
});
var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    await dbContext.Database.MigrateAsync();

    foreach (var role in new[] { EnglishRoles.Teacher, EnglishRoles.Student, EnglishRoles.Parent, StudioService.Admin })
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            var result = await roleManager.CreateAsync(new IdentityRole(role));
            if (!result.Succeeded) throw new InvalidOperationException($"Cannot create role {role}");
        }
    }
}

if (builder.Configuration["init-studio"] is { Length: > 0 } ownerId)
{
    await using var setup = app.Services.CreateAsyncScope();
    await setup.ServiceProvider.GetRequiredService<StudioDemo>().Initialize(ownerId);
    return;
}

app.UseExceptionHandler("/Error", createScopeForErrors: true);
if (!app.Configuration.GetValue<bool>("DisableHttpsRedirection"))
    app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapPost("/Account/Logout", async (SignInManager<ApplicationUser> signIn, HttpContext context,
    Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery) =>
{
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    await signIn.SignOutAsync();
    return Results.LocalRedirect("/");
});
app.MapGet("/api/status", () => Results.Ok(StudioStatus.Public));
app.MapMediaEndpoints();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
