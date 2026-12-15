
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Net;
using System.Net.Sockets;

var builder = WebApplication.CreateBuilder(args);

// API tüm ağ arayüzlerinden 5128 portunda dinlesin.
builder.WebHost.UseUrls("http://0.0.0.0:5128");

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("SynNBFrontend", policy =>
    {
        policy
            .SetIsOriginAllowed(origin =>
            {
                if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri))
                    return false;

                if (uri.Scheme != "http")
                    return false;

                if (uri.IsLoopback)
                    return true;

                return IPAddress.TryParse(uri.Host, out var ip)
                    && ip.AddressFamily == AddressFamily.InterNetwork
                    && !IPAddress.IsLoopback(ip);
            })
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// PostgreSQL / Supabase bağlantısı
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Veritabanı bağlantısı bulunamadı. ConnectionStrings ayarını kontrol edin.");
}

var normalizedConnectionString =
    NormalizeConnectionString(connectionString);

builder.Services.AddDbContext<SynNBDbContext>(options =>
    options.UseNpgsql(normalizedConnectionString));

builder.Services.AddControllers();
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

    if (userInfo.Length < 2 || string.IsNullOrWhiteSpace(userInfo[1]))
    {
        throw new InvalidOperationException(
            "Supabase bağlantı URL'sinde kullanıcı adı veya şifre eksik.");
    }

    var database = uri.AbsolutePath.TrimStart('/');

    if (string.IsNullOrWhiteSpace(database))
    {
        database = "postgres";
    }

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
