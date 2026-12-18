using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace SynNB.Api.Services.Auth;

// Giriş yapan kullanıcıya imzalı bir erişim belirteci (JWT) üretir.
// Giriş yapmış her hesap araştırmacı paneline erişebilir.
public class AuthTokenService
{
    public const string ResearcherPolicy = "Researcher";
    public const string Issuer = "SynNB.Api";
    public const string Audience = "SynNB.Frontend";

    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(8);

    private readonly IConfiguration _configuration;

    public AuthTokenService(IConfiguration configuration, SymmetricSecurityKey signingKey)
    {
        _configuration = configuration;
        SigningKey = signingKey;
    }

    public SymmetricSecurityKey SigningKey { get; }

    // Auth:JwtSecret ayarlanmamışsa geçici rastgele anahtar kullanılır;
    // bu durumda API yeniden başlatıldığında tüm oturumlar düşer.
    public static SymmetricSecurityKey CreateSigningKey(IConfiguration configuration, ILogger logger)
    {
        var secret = configuration["Auth:JwtSecret"];

        if (string.IsNullOrWhiteSpace(secret) || secret.Length < 32)
        {
            logger.LogWarning(
                "Auth:JwtSecret ayarlanmamış veya 32 karakterden kısa. Geçici anahtar kullanılıyor; " +
                "API yeniden başlatıldığında araştırmacıların tekrar giriş yapması gerekir.");

            return new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(64));
        }

        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
    }

    public (string Token, DateTime ExpiresAtUtc) CreateToken(User user)
    {
        var expires = DateTime.UtcNow.Add(Lifetime);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email)
        };

        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            expires: expires,
            signingCredentials: new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
