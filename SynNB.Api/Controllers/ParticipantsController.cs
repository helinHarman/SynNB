
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

[ApiController]
[Route("api/participants")]
public class ParticipantsController : ControllerBase
{
    private readonly SynNBDbContext _db;

    public ParticipantsController(SynNBDbContext db)
    {
        _db = db;
    }

    public record CreateParticipantRequest(string FullName);

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateParticipantRequest request)
    {
        var fullName = request.FullName?.Trim();

        if (string.IsNullOrWhiteSpace(fullName) || fullName.Length > 100)
        {
            return BadRequest(new
            {
                success = false,
                message = "Ad soyad 1-100 karakter olmalıdır."
            });
        }

        var codes = await _db.Participants
            .Select(p => p.ParticipantCode)
            .ToListAsync();

        var maxNumber = codes
            .Select(code =>
            {
                if (code.Length > 1 &&
                    code[0] == 'P' &&
                    int.TryParse(code.Substring(1), out var number))
                {
                    return number;
                }

                return 0;
            })
            .DefaultIfEmpty(0)
            .Max();

        var participant = new Participant
        {
            FullName = fullName,
            ParticipantCode = $"P{maxNumber + 1:D3}",
            UserType = "Anonymous"
        };

        _db.Participants.Add(participant);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Conflict(new
            {
                success = false,
                message = "Katılımcı kodu oluşturulurken çakışma oluştu. Lütfen tekrar deneyin."
            });
        }

        return Created($"/api/participants/{participant.Id}", new
        {
            success = true,
            participant.Id,
            participant.FullName,
            participant.ParticipantCode,
            participant.UserType,
            participant.CreatedAtUtc
        });
    }
    public record CreateUserParticipantRequest(
    int UserId,
    string FullName
);

[HttpPost("for-user")]
public async Task<IActionResult> CreateForUser(
    [FromBody] CreateUserParticipantRequest request)
{
    if (request.UserId <= 0)
    {
        return BadRequest(new
        {
            success = false,
            message = "Geçerli kullanıcı ID'si gerekli."
        });
    }

    var user = await _db.Users
        .FirstOrDefaultAsync(u => u.Id == request.UserId);

    if (user == null)
    {
        return NotFound(new
        {
            success = false,
            message = "Kullanıcı bulunamadı."
        });
    }

    var existing = await _db.Participants
        .FirstOrDefaultAsync(p => p.UserId == user.Id);

    if (existing != null)
    {
        // Profil adı değişmişse güncel adı kullan.
        existing.FullName = user.FullName;
        existing.UserType = "Registered";

        await _db.SaveChangesAsync();

        return Ok(new
        {
            success = true,
            existing.Id,
            existing.UserId,
            existing.FullName,
            existing.ParticipantCode,
            existing.UserType
        });
    }

    var participant = new Participant
    {
        UserId = user.Id,
        FullName = user.FullName,
        UserType = "Registered",
        ParticipantCode = $"P{Guid.NewGuid():N}"[..10]
    };

    _db.Participants.Add(participant);
    await _db.SaveChangesAsync();

    return Created(
        $"/api/participants/{participant.Id}",
        new
        {
            success = true,
            participant.Id,
            participant.UserId,
            participant.FullName,
            participant.ParticipantCode,
            participant.UserType
        });
}
}
