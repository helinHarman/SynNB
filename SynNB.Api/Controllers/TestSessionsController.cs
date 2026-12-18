
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

public record CompleteTestSessionRequest(long TotalDurationMs);

[ApiController]
[Route("api/test-sessions")]
public class TestSessionsController : ControllerBase
{
    private readonly SynNBDbContext _db;

    public TestSessionsController(SynNBDbContext db)
    {
        _db = db;
    }

    public record CreateTestSessionRequest(
        int ParticipantId,
        string TestType,
        int NBackLevel
    );
    

    // Yeni test oturumu oluştur.
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateTestSessionRequest request)
    {
        if (request.ParticipantId <= 0)
        {
            return BadRequest(new
            {
                message = "Geçersiz katılımcı."
            });
        }

        if (request.NBackLevel < 1 || request.NBackLevel > 3)
        {
            return BadRequest(new
            {
                message = "N-Back seviyesi 1 ile 3 arasında olmalı."
            });
        }

        var testType = request.TestType?.Trim();

        var allowedTypes = new[]
        {
            "Standard",
            "Spatial",
            "Spatial Gamified",
            "Gamified"
        };

        if (string.IsNullOrWhiteSpace(testType) ||
            !allowedTypes.Contains(testType))
        {
            return BadRequest(new
            {
                message = "Geçersiz test türü."
            });
        }

        var participant = await _db.Participants
            .FirstOrDefaultAsync(
                p => p.Id == request.ParticipantId
            );

        if (participant == null)
        {
            return NotFound(new
            {
                message = "Katılımcı bulunamadı."
            });
        }

        var session = new TestSession
        {
            ParticipantId = participant.Id,
            UserId = participant.UserId,
            TestType = testType,
            NBackLevel = request.NBackLevel,
            StartedAtUtc = DateTime.UtcNow
        };

        _db.TestSessions.Add(session);

        await _db.SaveChangesAsync();

        return Created(
            $"/api/test-sessions/{session.Id}",
            new
            {
                success = true,
                session.Id,
                session.ParticipantId,
                session.UserId,
                session.TestType,
                session.NBackLevel,
                session.StartedAtUtc
            }
        );
    }

    // Test oturumunu tamamla ve sonuçları hesapla.
    [HttpPut("{id:int}/complete")]
    public async Task<IActionResult> Complete(int id, [FromBody] CompleteTestSessionRequest request)
    {
        var session = await _db.TestSessions
            .FirstOrDefaultAsync(s => s.Id == id);

        if (session == null)
        {
            return NotFound(new
            {
                message = "Test oturumu bulunamadı."
            });
        }

        if (session.CompletedAtUtc.HasValue)
        {
            return BadRequest(new
            {
                message = "Bu test zaten tamamlanmış."
            });
        }

        var results = _db.TrialResults
            .Where(r => r.TestSessionId == id);

        var totalTrials = await results.CountAsync();

        var correctCount = await results
            .CountAsync(r => r.IsCorrect == true);

        var errorCount = await results
            .CountAsync(r => r.IsCorrect == false);

        var accuracyPercent = totalTrials > 0
            ? Math.Round(
                correctCount * 100.0 / totalTrials,
                2
            )
            : 0;

        var averageReactionTime = await results
            .Where(r =>
                r.ReactionTimeMs.HasValue &&
                r.ReactionTimeMs.Value >= 0
            )
            .AverageAsync(r => (double?)r.ReactionTimeMs);

        
        // Frontend'den gelen toplam test süresi.
        if (request == null || request.TotalDurationMs < 0)
        {
            return BadRequest(new
            {
                message = "Geçersiz test süresi."
            });
        }

        var completedAt = DateTime.UtcNow;

        // Oturum, seviye seçiminde (öğretici ve örnek denemelerden önce) açılır.
        // Bu yüzden sunucu saatiyle ölçülen süre öğretici ekranını da içerir.
        // Test süresi olarak frontend'in ölçtüğü süre (ilk puanlanan denemeden
        // son cevaba kadar) kullanılır. Değer yoksa veya sunucunun ölçtüğü toplam
        // süreden uzunsa (hatalı/değiştirilmiş istek) sunucu süresine dönülür.
        var serverElapsedMs = (long)(completedAt - session.StartedAtUtc).TotalMilliseconds;
        const long clockToleranceMs = 5_000;

        var durationMs =
            request.TotalDurationMs > 0 &&
            request.TotalDurationMs <= serverElapsedMs + clockToleranceMs
                ? request.TotalDurationMs
                : serverElapsedMs;

        session.TotalTrials = totalTrials;
        session.CorrectCount = correctCount;
        session.ErrorCount = errorCount;
        session.AccuracyPercent = accuracyPercent;
        session.AverageReactionTimeMs = averageReactionTime;
        session.TotalDurationMs = durationMs;
        session.CompletedAtUtc = completedAt;

        await _db.SaveChangesAsync();

        return Ok(new
        {
            success = true,
            session.Id,
            session.ParticipantId,
            session.UserId,
            session.TotalTrials,
            session.CorrectCount,
            session.ErrorCount,
            session.AccuracyPercent,
            session.AverageReactionTimeMs,
            session.TotalDurationMs,
            session.StartedAtUtc,
            session.CompletedAtUtc
        });
    }

    // Kullanıcının tamamlanmış test geçmişini ve performans özetini getir.
    [HttpGet("user/{userId:int}/history")]
    public async Task<IActionResult> GetUserHistory(int userId)
    {
        if (userId <= 0)
        {
            return BadRequest(new
            {
                message = "Geçersiz kullanıcı kimliği."
            });
        }

        var sessions = await _db.TestSessions
            .AsNoTracking()
            .Where(s =>
                s.UserId == userId &&
                s.CompletedAtUtc.HasValue
            )
            .OrderByDescending(s => s.StartedAtUtc)
            .Select(s => new
            {
                id = s.Id,
                participantId = s.ParticipantId,
                userId = s.UserId,
                testType = s.TestType,
                nBackLevel = s.NBackLevel,
                totalTrials = s.TotalTrials,
                correctCount = s.CorrectCount,
                errorCount = s.ErrorCount,
                accuracyPercent = s.AccuracyPercent,
                averageReactionTimeMs = s.AverageReactionTimeMs,
                totalDurationMs = s.TotalDurationMs,
                startedAtUtc = s.StartedAtUtc,
                completedAtUtc = s.CompletedAtUtc
            })
            .ToListAsync();

        var reactionTimes = sessions
            .Where(s => s.averageReactionTimeMs.HasValue)
            .Select(s => s.averageReactionTimeMs!.Value)
            .ToList();

        var summary = new
        {
            totalTests = sessions.Count,

            averageAccuracyPercent = sessions.Count > 0
                ? Math.Round(
                    sessions.Average(
                        s => s.accuracyPercent ?? 0
                    ),
                    2
                )
                : 0,

            averageReactionTimeMs = reactionTimes.Count > 0
                ? Math.Round(
                    reactionTimes.Average(),
                    2
                )
                : (double?)null,

            totalTrials = sessions.Sum(s => s.totalTrials)
        };

        return Ok(new
        {
            history = sessions,
            summary
        });
    }
}
