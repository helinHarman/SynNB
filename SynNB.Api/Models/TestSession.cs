    public class TestSession
    {
        public int Id { get; set; }

        public int ParticipantId { get; set; }

        public Participant Participant { get; set; } = null!;

        public long? TotalDurationMs { get; set; }

        public int? UserId { get; set; }
    public User? User { get; set; }

        public string TestType { get; set; } = "";

        public int NBackLevel { get; set; } = 1;

        public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;

        public DateTime? CompletedAtUtc { get; set; }

        public int TotalTrials { get; set; }

        public int CorrectCount { get; set; }

        public int ErrorCount { get; set; }

        public double? AccuracyPercent { get; set; }

        public double? AverageReactionTimeMs { get; set; }

        public List<TrialResult> TrialResults { get; set; } = new();
    }