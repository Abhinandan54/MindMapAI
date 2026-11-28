using Microsoft.AspNetCore.Authentication.Cookies;
using MindMapAI.Services;

var builder = WebApplication.CreateBuilder(args);

// ── MVC & Antiforgery ──────────────────────────────────────────────────────────
builder.Services.AddControllersWithViews();
builder.Services.AddAntiforgery(opt =>
{
    opt.HeaderName = "RequestVerificationToken";
});

// ── Authentication & Roles ────────────────────────────────────────────────────
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(opt =>
    {
        opt.LoginPath = "/Account/Login";
        opt.AccessDeniedPath = "/Account/AccessDenied";
        opt.ExpireTimeSpan = TimeSpan.FromDays(7);
        opt.SlidingExpiration = true;
    });

// ── HttpClient for AI calls ───────────────────────────────────────────────────
builder.Services.AddHttpClient("MindMapAI", client =>
{
    client.Timeout = TimeSpan.FromSeconds(90);  // Gemini can be slow on first call
});

// ── App services ──────────────────────────────────────────────────────────────
builder.Services.AddSingleton<QuestionnaireService>();
builder.Services.AddSingleton<AssessmentScoringService>();
builder.Services.AddSingleton<HistoryService>();
builder.Services.AddSingleton<MindMapGeneratorService>();
builder.Services.AddSingleton<UserService>();
builder.Services.AddSingleton<ResourceService>();
builder.Services.AddSingleton<ReferralService>();
builder.Services.AddSingleton<TranslationService>();
builder.Services.AddScoped<MindMapAIService>();

// ── Session (for in-flight assessment state) ──────────────────────────────────
builder.Services.AddSession(opt =>
{
    opt.IdleTimeout        = TimeSpan.FromMinutes(60);
    opt.Cookie.HttpOnly    = true;
    opt.Cookie.IsEssential = true;
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
