public class Participant
{
    public int Id { get; set; }

    public string ParticipantCode { get; set; } = "";

    public string FullName { get; set; } = "";

    public string UserType { get; set; } = "Anonymous";

    // Kayıtlı kullanıcıya aitse dolu, anonim katılımcıda null.
    public int? UserId { get; set; }

    public User? User { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public List<TestSession> TestSessions { get; set; } = new();
}