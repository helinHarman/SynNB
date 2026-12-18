
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Net;
using SynNB.Api.Services.Auth;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly SynNBDbContext _db;
    private readonly AuthTokenService _tokens;
    private readonly PasswordHasher<User> _passwordHasher = new();

    public AuthController(SynNBDbContext db, AuthTokenService tokens)
    {
        _db = db;
        _tokens = tokens;
    }

    public record RegisterRequest(
        string FullName,
        string Username,
        string Email,
        string Password
    );

    public record LoginRequest(
        string Login,
        string Password
    );

    public record ForgotPasswordRequest(string Email);

    public record ResetPasswordRequest(
        string Token,
        string Password
    );
    public record UpdateProfileRequest(
    int Id,
    string FullName,
    string Username,
    string Email
);
public record ChangePasswordRequest(
    int Id,
    string CurrentPassword,
    string NewPassword,
    string ConfirmNewPassword
);

[HttpPut("change-password")]
public async Task<IActionResult> ChangePassword(
    [FromBody] ChangePasswordRequest request)
{
    if (request.Id <= 0 ||
        string.IsNullOrWhiteSpace(request.CurrentPassword) ||
        string.IsNullOrWhiteSpace(request.NewPassword) ||
        string.IsNullOrWhiteSpace(request.ConfirmNewPassword))
    {
        return BadRequest(new { message = "Tüm alanları doldur." });
    }

    if (request.NewPassword != request.ConfirmNewPassword)
    {
        return BadRequest(new { message = "Yeni şifreler eşleşmiyor." });
    }

    if (request.NewPassword.Length < 8)
    {
        return BadRequest(new {
            message = "Yeni şifre en az 8 karakter olmalı."
        });
    }

    if (request.CurrentPassword == request.NewPassword)
    {
        return BadRequest(new {
            message = "Yeni şifren eski şifrenle aynı olamaz."
        });
    }

    var user = await _db.Users
        .FirstOrDefaultAsync(u => u.Id == request.Id);

    if (user == null)
    {
        return NotFound(new { message = "Kullanıcı bulunamadı." });
    }

    var verification = _passwordHasher.VerifyHashedPassword(
        user,
        user.PasswordHash,
        request.CurrentPassword
    );

    if (verification == PasswordVerificationResult.Failed)
    {
        return BadRequest(new { message = "Eski şifre hatalı." });
    }

    user.PasswordHash = _passwordHasher.HashPassword(
        user,
        request.NewPassword
    );

    await _db.SaveChangesAsync();

    return Ok(new { message = "Şifre güncellendi." });
}

    // KAYIT OL
    [HttpPost("register")]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request)
    {
        var fullName = request.FullName?.Trim();
        var username = request.Username?.Trim();
        var email = request.Email?.Trim().ToLowerInvariant();
        var password = request.Password;

        if (string.IsNullOrWhiteSpace(fullName) ||
            fullName.Length > 100)
        {
            return BadRequest(new
            {
                message = "Ad soyad 1-100 karakter olmalıdır."
            });
        }

        if (string.IsNullOrWhiteSpace(username) ||
            username.Length > 21)
        {
            return BadRequest(new
            {
                message = "Kullanıcı adı 1-21 karakter olmalıdır."
            });
        }

        if (string.IsNullOrWhiteSpace(email) ||
            email.Length > 256 ||
            !new EmailAddressAttribute().IsValid(email))
        {
            return BadRequest(new
            {
                message = "Geçerli bir e-posta adresi gir."
            });
        }

        if (string.IsNullOrEmpty(password) ||
            password.Length < 8)
        {
            return BadRequest(new
            {
                message = "Parola en az 8 karakter olmalıdır."
            });
        }

        var normalizedUsername = username.ToLowerInvariant();

        if (await _db.Users.AnyAsync(u =>
            u.Email == email ||
            u.Username.ToLower() == normalizedUsername))
        {
            return Conflict(new
            {
                message = "Bu e-posta veya kullanıcı adı zaten kayıtlı."
            });
        }

        var user = new User
        {
            FullName = fullName,
            Username = username,
            Email = email,
            CreatedAtUtc = DateTime.UtcNow
        };

        user.PasswordHash = _passwordHasher.HashPassword(
            user,
            password
        );

        _db.Users.Add(user);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Conflict(new
            {
                message = "Bu e-posta veya kullanıcı adı zaten kayıtlı."
            });
        }

        return Created($"/api/auth/users/{user.Id}", new
        {
            success = true,
            user.Id,
            user.FullName,
            user.Username,
            user.Email,
            user.CreatedAtUtc
        });
    }

    // GİRİŞ YAP
    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request)
    {
        var login = request.Login?.Trim();
        var password = request.Password;

        if (string.IsNullOrWhiteSpace(login) ||
            string.IsNullOrEmpty(password))
        {
            return BadRequest(new
            {
                message = "E-posta/kullanıcı adı ve şifre zorunludur."
            });
        }

        var normalizedLogin = login.ToLowerInvariant();

        var user = await _db.Users.FirstOrDefaultAsync(u =>
            u.Email == normalizedLogin ||
            u.Username.ToLower() == normalizedLogin);

        if (user == null)
        {
            return Unauthorized(new
            {
                message = "E-posta/kullanıcı adı veya şifre hatalı."
            });
        }

        var verification = _passwordHasher.VerifyHashedPassword(
            user,
            user.PasswordHash,
            password
        );

        if (verification == PasswordVerificationResult.Failed)
        {
            return Unauthorized(new
            {
                message = "E-posta/kullanıcı adı veya şifre hatalı."
            });
        }

        var (token, expiresAtUtc) = _tokens.CreateToken(user);

        return Ok(new
        {
            success = true,
            user.Id,
            user.FullName,
            user.Username,
            user.Email,
            isResearcher = true,
            token,
            tokenExpiresAtUtc = expiresAtUtc
        });
    }

    // ŞİFRE SIFIRLAMA E-POSTASI GÖNDER
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequest request)
    {
        var email = request.Email?.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(email) ||
            !new EmailAddressAttribute().IsValid(email))
        {
            return BadRequest(new
            {
                message = "Geçerli bir e-posta adresi gir."
            });
        }

        var user = await _db.Users.FirstOrDefaultAsync(
            u => u.Email == email
        );

        if (user != null)
        {
            var oldTokens = await _db.PasswordResetTokens
                .Where(t => t.UserId == user.Id &&
                            t.UsedAtUtc == null)
                .ToListAsync();

            _db.PasswordResetTokens.RemoveRange(oldTokens);

            var tokenBytes = RandomNumberGenerator.GetBytes(32);

            var token = WebEncoders.Base64UrlEncode(tokenBytes);

            var tokenHash = Convert.ToHexString(
                SHA256.HashData(
                    Encoding.UTF8.GetBytes(token)
                )
            );

            var resetRecord = new PasswordResetToken
            {
                UserId = user.Id,
                TokenHash = tokenHash,
                CreatedAtUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(30)
            };

            _db.PasswordResetTokens.Add(resetRecord);
            await _db.SaveChangesAsync();

            // Railway'de Frontend__ResetPasswordUrl ile değiştirilebilir.
            var frontendUrl = HttpContext.RequestServices
                .GetRequiredService<IConfiguration>()["Frontend:ResetPasswordUrl"]
                ?? "https://synnb.vercel.app/reset-password";

            var resetUrl =
                $"{frontendUrl}?token={Uri.EscapeDataString(token)}";

            var body = $"""
                <p>Merhaba {WebUtility.HtmlEncode(user.FullName)},</p>
                <p>SynNB hesabının şifresini yenilemek için aşağıdaki bağlantıyı kullan:</p>
                <p><a href="{resetUrl}">Şifremi Yenile</a></p>
                <p>Bu bağlantı 30 dakika geçerlidir ve yalnızca bir kez kullanılabilir.</p>
                <p>Bu isteği sen yapmadıysan bu e-postayı dikkate alma.</p>
                """;

            try
            {
                var emailService = HttpContext.RequestServices
                    .GetRequiredService<EmailService>();

                await emailService.SendEmailAsync(
                    user.Email,
                    "SynNB - Şifre Sıfırlama",
                    body
                );
            }
            catch (Exception ex)
            {
                HttpContext.RequestServices
                    .GetRequiredService<ILogger<AuthController>>()
                    .LogError(ex, "Şifre sıfırlama e-postası gönderilemedi.");

                _db.PasswordResetTokens.Remove(resetRecord);
                await _db.SaveChangesAsync();

                return StatusCode(503, new
                {
                    message = "E-posta gönderilemedi. Daha sonra tekrar dene."
                });
            }
        }

        return Ok(new
        {
            message = "E-posta adresi kayıtlıysa şifre sıfırlama bağlantısı gönderildi."
        });
    }

    // YENİ ŞİFREYİ KAYDET
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return BadRequest(new
            {
                message = "Şifre sıfırlama bağlantısı geçersiz."
            });
        }

        if (string.IsNullOrEmpty(request.Password) ||
            request.Password.Length < 8)
        {
            return BadRequest(new
            {
                message = "Yeni şifre en az 8 karakter olmalıdır."
            });
        }

        var tokenHash = Convert.ToHexString(
            SHA256.HashData(
                Encoding.UTF8.GetBytes(request.Token)
            )
        );

        // Include(t => t.UserId) kullanılmıyor.
        var resetRecord = await _db.PasswordResetTokens
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash);

        if (resetRecord == null ||
            resetRecord.UsedAtUtc != null ||
            resetRecord.ExpiresAtUtc <= DateTime.UtcNow)
        {
            return BadRequest(new
            {
                message = "Şifre sıfırlama bağlantısının süresi dolmuş veya geçersiz."
            });
        }

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Id == resetRecord.UserId);

        if (user == null)
        {
            return BadRequest(new
            {
                message = "Kullanıcı bulunamadı."
            });
        }

        user.PasswordHash = _passwordHasher.HashPassword(
            user,
            request.Password
        );

        resetRecord.UsedAtUtc = DateTime.UtcNow;

        var otherTokens = await _db.PasswordResetTokens
            .Where(t => t.UserId == user.Id &&
                        t.Id != resetRecord.Id &&
                        t.UsedAtUtc == null)
            .ToListAsync();

        foreach (var otherToken in otherTokens)
        {
            otherToken.UsedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();

        return Ok(new
        {
            success = true,
            message = "Şifren başarıyla yenilendi. Yeni şifrenle giriş yapabilirsin."
        });
    }
    
[HttpPut("profile")]
public async Task<IActionResult> UpdateProfile(
    [FromBody] UpdateProfileRequest request)
{
    var fullName = request.FullName?.Trim();
    var username = request.Username?.Trim();
    var email = request.Email?.Trim().ToLowerInvariant();

    if (request.Id <= 0)
    {
        return BadRequest(new
        {
            message = "Kullanıcı kimliği geçersiz."
        });
    }

    if (string.IsNullOrWhiteSpace(fullName) ||
        fullName.Length > 100)
    {
        return BadRequest(new
        {
            message = "Ad soyad 1-100 karakter olmalıdır."
        });
    }

    if (string.IsNullOrWhiteSpace(username) ||
        username.Length > 21)
    {
        return BadRequest(new
        {
            message = "Kullanıcı adı 1-21 karakter olmalıdır."
        });
    }

    if (string.IsNullOrWhiteSpace(email) ||
        email.Length > 256 ||
        !new EmailAddressAttribute().IsValid(email))
    {
        return BadRequest(new
        {
            message = "Geçerli bir e-posta adresi gir."
        });
    }

    var user = await _db.Users.FirstOrDefaultAsync(
        u => u.Id == request.Id
    );

    if (user == null)
    {
        return NotFound(new
        {
            message = "Kullanıcı bulunamadı."
        });
    }

    var normalizedUsername = username.ToLowerInvariant();

    var duplicate = await _db.Users.AnyAsync(u =>
        u.Id != user.Id &&
        (u.Email == email ||
         u.Username.ToLower() == normalizedUsername)
    );

    if (duplicate)
    {
        return Conflict(new
        {
            message = "Bu e-posta veya kullanıcı adı başka bir hesapta kullanılıyor."
        });
    }

    user.FullName = fullName;
    user.Username = username;
    user.Email = email;

    try
    {
        await _db.SaveChangesAsync();
    }
    catch (DbUpdateException)
    {
        return Conflict(new
        {
            message = "Profil kaydedilemedi. E-posta veya kullanıcı adı zaten kullanılıyor olabilir."
        });
    }

    return Ok(new
    {
        success = true,
        id = user.Id,
        fullName = user.FullName,
        username = user.Username,
        email = user.Email
    });
}

}
