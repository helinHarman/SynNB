
public class TrialResult
{
    public int Id { get; set; }

    public int TestSessionId { get; set; }

    public TestSession TestSession { get; set; } = null!;

    public int TrialNumber { get; set; }

    public string Stimulus { get; set; } = "";

    public bool IsTarget { get; set; }

    public bool? IsCorrect { get; set; }

    public string? Response { get; set; }

    public double? ReactionTimeMs { get; set; }

    public DateTime CreatedAtUtc { get; set; } =
        DateTime.UtcNow;
}
