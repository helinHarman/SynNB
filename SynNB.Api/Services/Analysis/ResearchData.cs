using Microsoft.EntityFrameworkCore;

namespace SynNB.Api.Services.Analysis;

public static class TestTypes
{
    public const string Standard = "Standard";
    public const string Spatial = "Spatial";
    public const string Gamified = "Gamified";
    public const string SpatialGamified = "Spatial Gamified";

    // Analizlerde ve arayüzde kullanılan sabit sıra.
    public static readonly string[] All = { Standard, Spatial, Gamified, SpatialGamified };

    public static readonly int[] Levels = { 1, 2, 3 };

    // "spatial-gamified", "Spatial_Gamified", " spatial gamified " gibi yazımları tek biçime çevirir.
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var key = string.Join(' ', value
            .Replace('-', ' ')
            .Replace('_', ' ')
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));

        return All.FirstOrDefault(t => string.Equals(t, key, StringComparison.OrdinalIgnoreCase));
    }
}

public record SessionRecord(
    int SessionId,
    int ParticipantId,
    string ParticipantCode,
    string TestType,
    int NBackLevel,
    int TotalTrials,
    int CorrectCount,
    int ErrorCount,
    int UnansweredCount,
    double? AccuracyPercent,
    double? AverageReactionTimeMs,
    double? AverageCorrectReactionTimeMs,
    long? TotalDurationMs,
    DateTime StartedAtUtc,
    DateTime? CompletedAtUtc,
    IReadOnlyList<string> DataNotes,
    double? AverageEstimatedDelayMs = null);

// Deneme düzeyinde kayıt (gecikme sekmesi ve deneme dışa aktarımı için).
public record TrialRecord(
    SessionRecord Session,
    int TrialNumber,
    string Stimulus,
    bool IsTarget,
    string? Response,
    bool? IsCorrect,
    double? ReactionTimeMs,
    double? EstimatedDelayMs,
    DateTime CreatedAtUtc);

public record SessionFilter(
    string? TestType = null,
    int? NBackLevel = null,
    DateTime? From = null,
    DateTime? To = null,
    string? Participant = null);

// Veritabanından tamamlanmış oturumları okur ve doğruluk / tepki süresini
// TrialResults kayıtlarından yeniden hesaplar.
public class ResearchDataLoader
{
    private readonly SynNBDbContext _db;

    public ResearchDataLoader(SynNBDbContext db)
    {
        _db = db;
    }

    public async Task<Dictionary<int, string>> GetParticipantCodesAsync(CancellationToken ct = default)
    {
        // Kodlar tüm katılımcılar üzerinden üretilir; filtre değişince kod değişmez.
        var ids = await _db.Participants
            .AsNoTracking()
            .OrderBy(p => p.Id)
            .Select(p => p.Id)
            .ToListAsync(ct);

        return ids
            .Select((id, index) => (id, code: $"P{index + 1:D3}"))
            .ToDictionary(x => x.id, x => x.code);
    }

    public async Task<List<SessionRecord>> LoadCompletedSessionsAsync(
        SessionFilter filter,
        CancellationToken ct = default)
    {
        var codes = await GetParticipantCodesAsync(ct);

        var query = _db.TestSessions
            .AsNoTracking()
            .Where(s => s.CompletedAtUtc.HasValue);

        if (filter.NBackLevel.HasValue)
        {
            query = query.Where(s => s.NBackLevel == filter.NBackLevel.Value);
        }

        if (filter.From.HasValue)
        {
            var start = DateTime.SpecifyKind(filter.From.Value.Date, DateTimeKind.Utc);
            query = query.Where(s => s.StartedAtUtc >= start);
        }

        if (filter.To.HasValue)
        {
            var endExclusive = DateTime.SpecifyKind(filter.To.Value.Date.AddDays(1), DateTimeKind.Utc);
            query = query.Where(s => s.StartedAtUtc < endExclusive);
        }

        var sessions = await query
            .Select(s => new
            {
                s.Id,
                s.ParticipantId,
                s.TestType,
                s.NBackLevel,
                s.TotalTrials,
                s.CorrectCount,
                s.ErrorCount,
                s.TotalDurationMs,
                s.StartedAtUtc,
                s.CompletedAtUtc
            })
            .ToListAsync(ct);

        var sessionIds = sessions.Select(s => s.Id).ToList();

        var trials = await _db.TrialResults
            .AsNoTracking()
            .Where(t => sessionIds.Contains(t.TestSessionId))
            .Select(t => new
            {
                t.Id,
                t.TestSessionId,
                t.TrialNumber,
                t.IsCorrect,
                t.ReactionTimeMs,
                t.CreatedAtUtc
            })
            .ToListAsync(ct);

        var trialsBySession = trials
            .GroupBy(t => t.TestSessionId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var normalizedTestType = TestTypes.Normalize(filter.TestType);
        var participantSearch = filter.Participant?.Trim();

        var records = new List<SessionRecord>();

        foreach (var s in sessions)
        {
            var notes = new List<string>();
            var testType = TestTypes.Normalize(s.TestType);

            if (testType == null)
            {
                // Bilinmeyen test türü analizlere katılmaz.
                continue;
            }

            if (testType != s.TestType)
            {
                notes.Add($"Test type \"{s.TestType}\" normalised to \"{testType}\".");
            }

            if (normalizedTestType != null && testType != normalizedTestType)
            {
                continue;
            }

            var code = codes.TryGetValue(s.ParticipantId, out var c) ? c : "Anonim";

            if (!string.IsNullOrEmpty(participantSearch) &&
                !code.Contains(participantSearch, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var raw = trialsBySession.TryGetValue(s.Id, out var list) ? list : new();

            // Kayıt hatasında "tekrar dene" aynı denemeyi ikinci kez yazabilir:
            // her deneme numarası için ilk kayıt kullanılır.
            var unique = raw
                .GroupBy(t => t.TrialNumber)
                .Select(g => g.OrderBy(t => t.Id).First())
                .ToList();

            if (unique.Count < raw.Count)
            {
                notes.Add($"{raw.Count - unique.Count} duplicate trial record(s) removed (first record per trial kept).");
            }

            var total = unique.Count;
            var correct = unique.Count(t => t.IsCorrect == true);
            var error = unique.Count(t => t.IsCorrect == false);
            var unanswered = total - correct - error;

            var rts = unique
                .Where(t => t.ReactionTimeMs.HasValue && t.ReactionTimeMs.Value >= 0)
                .Select(t => t.ReactionTimeMs!.Value)
                .ToList();

            var correctRts = unique
                .Where(t => t.IsCorrect == true && t.ReactionTimeMs.HasValue && t.ReactionTimeMs.Value >= 0)
                .Select(t => t.ReactionTimeMs!.Value)
                .ToList();

            if (total == 0)
            {
                notes.Add("No trial records; session excluded from analyses.");
            }
            else if (total != s.TotalTrials || correct != s.CorrectCount || error != s.ErrorCount)
            {
                notes.Add(
                    $"Stored session summary ({s.CorrectCount}/{s.TotalTrials}) differs from trial records " +
                    $"({correct}/{total}); trial records were used.");
            }

            records.Add(new SessionRecord(
                s.Id,
                s.ParticipantId,
                code,
                testType,
                s.NBackLevel,
                total,
                correct,
                error,
                unanswered,
                total > 0 ? Math.Round(correct * 100.0 / total, 2) : null,
                rts.Count > 0 ? rts.Average() : null,
                correctRts.Count > 0 ? correctRts.Average() : null,
                s.TotalDurationMs is >= 0 ? s.TotalDurationMs : null,
                DateTime.SpecifyKind(s.StartedAtUtc, DateTimeKind.Utc),
                s.CompletedAtUtc.HasValue
                    ? DateTime.SpecifyKind(s.CompletedAtUtc.Value, DateTimeKind.Utc)
                    : null,
                notes,
                DelayAnalysis
                    .EstimateDelays(unique.Select(t => (t.TrialNumber, t.CreatedAtUtc, t.ReactionTimeMs)))
                    .Values
                    .Average(d => (double?)d)));
        }

        return records
            .OrderByDescending(r => r.StartedAtUtc)
            .ToList();
    }

    public async Task<List<TrialRecord>> LoadTrialsAsync(
        SessionFilter filter,
        CancellationToken ct = default)
    {
        var sessions = await LoadCompletedSessionsAsync(filter, ct);
        var sessionIds = sessions.Select(s => s.SessionId).ToList();

        var rows = await _db.TrialResults
            .AsNoTracking()
            .Where(t => sessionIds.Contains(t.TestSessionId))
            .ToListAsync(ct);

        var bySession = rows.ToLookup(t => t.TestSessionId);
        var records = new List<TrialRecord>();

        foreach (var session in sessions)
        {
            // Oturum özetiyle aynı kural: her deneme numarası için ilk kayıt.
            var trials = bySession[session.SessionId]
                .GroupBy(t => t.TrialNumber)
                .Select(g => g.OrderBy(t => t.Id).First())
                .OrderBy(t => t.TrialNumber)
                .ToList();

            var delays = DelayAnalysis.EstimateDelays(
                trials.Select(t => (t.TrialNumber, t.CreatedAtUtc, t.ReactionTimeMs)));

            records.AddRange(trials.Select(t => new TrialRecord(
                session,
                t.TrialNumber,
                t.Stimulus,
                t.IsTarget,
                t.Response,
                t.IsCorrect,
                t.ReactionTimeMs,
                delays.TryGetValue(t.TrialNumber, out var delay) ? delay : null,
                DateTime.SpecifyKind(t.CreatedAtUtc, DateTimeKind.Utc))));
        }

        return records;
    }
}
