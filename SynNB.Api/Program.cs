using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using SynNB.Api.Services.Analysis;
using SynNB.Api.Services.Auth;

var builder = WebApplication.CreateBuilder(args);

// Railway port ayarı
var port = Environment.GetEnvironmentVariable("PORT") ?? "5128";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

// CORS ayarları
// Cors:AllowedOrigins        -> tam eşleşen adresler (ör. http://localhost:5173)
// Cors:AllowedOriginPatterns -> '*' joker karakterli adresler
//                               (ör. Vercel önizleme adresleri her deploy'da değişir)
var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? Array.Empty<string>();

var allowedOriginPatterns = (builder.Configuration
    .GetSection("Cors:AllowedOriginPatterns")
    .Get<string[]>() ?? Array.Empty<string>())
    .Where(p => !string.IsNullOrWhiteSpace(p))
    .Select(p => new Regex(
        "^" + Regex.Escape(p.Trim().TrimEnd('/')).Replace("\\*", "[a-z0-9-]*") + "$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
    .ToArray();

var exactOrigins = new HashSet<string>(
    allowedOrigins
        .Where(o => !string.IsNullOrWhiteSpace(o))
        .Select(o => o.Trim().TrimEnd('/')),
    StringComparer.OrdinalIgnoreCase);

builder.Services.AddCors(options =>
{
    options.AddPolicy("SynNBFrontend", policy =>
    {
        policy
            .SetIsOriginAllowed(origin =>
                exactOrigins.Contains(origin) ||
                allowedOriginPatterns.Any(r => r.IsMatch(origin)))
            .AllowAnyHeader()
            .AllowAnyMethod()
            // Dışa aktarılan dosyanın adını frontend'in okuyabilmesi için.
            .WithExposedHeaders("Content-Disposition");
    });
});

// Supabase PostgreSQL bağlantısı
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Veritabanı bağlantısı bulunamadı.");
}

var normalizedConnectionString =
    NormalizeConnectionString(connectionString);

builder.Services.AddDbContext<SynNBDbContext>(options =>
    options.UseNpgsql(normalizedConnectionString));

builder.Services.AddControllers();
builder.Services.AddHttpClient();
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<ResearchDataLoader>();
builder.Services.AddScoped<ResearchAnalysisService>();

// Kimlik doğrulama: giriş sonrası verilen JWT ile araştırmacı endpoint'leri korunur.
// Giriş yapmış her hesap panele erişebilir; anonim istekler 401 alır.
// Auth:JwtSecret          -> en az 32 karakterlik gizli anahtar (Railway: Auth__JwtSecret)
using var startupLoggerFactory = LoggerFactory.Create(logging => logging.AddConsole());
var signingKey = AuthTokenService.CreateSigningKey(
    builder.Configuration,
    startupLoggerFactory.CreateLogger("SynNB.Auth"));

builder.Services.AddSingleton(signingKey);
builder.Services.AddSingleton<AuthTokenService>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = AuthTokenService.Issuer,
            ValidateAudience = true,
            ValidAudience = AuthTokenService.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AuthTokenService.ResearcherPolicy, policy =>
        policy.RequireAuthenticatedUser());
});
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("SynNBFrontend");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

static string NormalizeConnectionString(string connectionString)
{
    if (!connectionString.StartsWith(
            "postgresql://", StringComparison.OrdinalIgnoreCase) &&
        !connectionString.StartsWith(
            "postgres://", StringComparison.OrdinalIgnoreCase))
    {
        return connectionString;
    }

    var uri = new Uri(connectionString);
    var userInfo = uri.UserInfo.Split(':', 2);

    if (userInfo.Length < 2 ||
        string.IsNullOrWhiteSpace(userInfo[1]))
    {
        throw new InvalidOperationException(
            "Supabase bağlantı bilgileri eksik.");
    }

    var database = uri.AbsolutePath.TrimStart('/');

    if (string.IsNullOrWhiteSpace(database))
        database = "postgres";

    var dbBuilder = new NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.Port > 0 ? uri.Port : 5432,
        Database = database,
        Username = Uri.UnescapeDataString(userInfo[0]),
        Password = Uri.UnescapeDataString(userInfo[1]),
        SslMode = SslMode.Require,
        Timeout = 15,
        CommandTimeout = 30
    };

    return dbBuilder.ConnectionString;
}
