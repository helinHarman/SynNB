using System.Text.RegularExpressions;

using Microsoft.EntityFrameworkCore;
using Npgsql;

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
            .AllowAnyMethod();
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
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("SynNBFrontend");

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
