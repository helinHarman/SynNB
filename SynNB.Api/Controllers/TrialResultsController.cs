using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

[ApiController]
[Route("api/trial-results")]
public class TrialResultsController : ControllerBase
{
    private readonly SynNBDbContext _db;

    public TrialResultsController(SynNBDbContext db)
    {
        _db = db;
    }

    public record CreateTrialResultRequest(
        int TestSessionId,
        int TrialNumber,
        string Stimulus,
        bool IsTarget,
        bool? IsCorrect,
        string? Response,
        double? ReactionTimeMs
    );

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateTrialResultRequest request)
    {
        if (request.TestSessionId <= 0)
        {
            return BadRequest(new
            {
                success = false,
                message = "Geçerli bir test oturumu ID'si girilmelidir."
            });
        }

        if (request.TrialNumber <= 0)
        {
            return BadRequest(new
            {
                success = false,
                message = "Deneme numarası pozitif olmalıdır."
            });
        }

        if (string.IsNullOrWhiteSpace(request.Stimulus) ||
            request.Stimulus.Length > 100)
        {
            return BadRequest(new
            {
                success = false,
                message = "Uyaran boş olamaz ve en fazla 100 karakter olmalıdır."
            });
        }

        if (request.ReactionTimeMs < 0)
        {
            return BadRequest(new
            {
                success = false,
                message = "Tepki süresi negatif olamaz."
            });
        }

        var sessionExists = await _db.TestSessions
            .AnyAsync(s => s.Id == request.TestSessionId);

        if (!sessionExists)
        {
            return NotFound(new
            {
                success = false,
                message = "Test oturumu bulunamadı."
            });
        }

        var result = new TrialResult
        {
            TestSessionId = request.TestSessionId,
            TrialNumber = request.TrialNumber,
            Stimulus = request.Stimulus.Trim(),
            IsTarget = request.IsTarget,
            IsCorrect = request.IsCorrect,
            Response = request.Response,
            ReactionTimeMs = request.ReactionTimeMs,
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.TrialResults.Add(result);
        await _db.SaveChangesAsync();

        return Created(
            $"/api/trial-results/{result.Id}",
            new
            {
                success = true,
                result.Id,
                result.TestSessionId,
                result.TrialNumber,
                result.Stimulus,
                result.IsTarget,
                result.IsCorrect,
                result.Response,
                result.ReactionTimeMs,
                result.CreatedAtUtc
            });
    }
}