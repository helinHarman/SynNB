
using Microsoft.EntityFrameworkCore;

public class SynNBDbContext : DbContext
{
    public SynNBDbContext(
        DbContextOptions<SynNBDbContext> options)
        : base(options)
    {
    }

    public DbSet<Participant> Participants => Set<Participant>();

    public DbSet<PasswordResetToken> PasswordResetTokens
    => Set<PasswordResetToken>();

    public DbSet<User> Users => Set<User>();

    public DbSet<TestSession> TestSessions => Set<TestSession>();

    public DbSet<TrialResult> TrialResults => Set<TrialResult>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<User>()
            .Property(u => u.FullName)
            .HasMaxLength(100)
            .IsRequired();

        
        modelBuilder.Entity<User>()
            .Property(u => u.Username)
            .HasMaxLength(21)
            .IsRequired();

        modelBuilder.Entity<User>()
            .HasIndex(u => u.Username)
            .IsUnique();

        modelBuilder.Entity<User>()
            .Property(u => u.Email)
            .HasMaxLength(256)
            .IsRequired();

        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();


        modelBuilder.Entity<User>()
            .Property(u => u.PasswordHash)
            .IsRequired();

        modelBuilder.Entity<Participant>()
            .HasIndex(p => p.ParticipantCode)
            .IsUnique();

        modelBuilder.Entity<Participant>()
            .Property(p => p.ParticipantCode)
            .HasMaxLength(50)
            .IsRequired();

        modelBuilder.Entity<TestSession>()
            .Property(s => s.TestType)
            .HasMaxLength(30)
            .IsRequired();

        modelBuilder.Entity<TrialResult>()
            .Property(t => t.Stimulus)
            .HasMaxLength(100)
            .IsRequired();

        modelBuilder.Entity<Participant>()
            .HasMany(p => p.TestSessions)
            .WithOne(s => s.Participant)
            .HasForeignKey(s => s.ParticipantId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<TestSession>()
            .HasMany(s => s.TrialResults)
            .WithOne(t => t.TestSession)
            .HasForeignKey(t => t.TestSessionId)
            .OnDelete(DeleteBehavior.Cascade);
    
            modelBuilder.Entity<PasswordResetToken>()
            .Property(t => t.TokenHash)
            .HasMaxLength(64)
            .IsRequired();

        modelBuilder.Entity<PasswordResetToken>()
            .HasIndex(t => t.TokenHash)
            .IsUnique();

        modelBuilder.Entity<PasswordResetToken>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Participant>()
    .HasOne(p => p.User)
    .WithMany()
    .HasForeignKey(p => p.UserId)
    .OnDelete(DeleteBehavior.SetNull);

modelBuilder.Entity<Participant>()
    .HasIndex(p => p.UserId);
    modelBuilder.Entity<TestSession>()
    .HasOne(s => s.User)
    .WithMany()
    .HasForeignKey(s => s.UserId)
    .OnDelete(DeleteBehavior.SetNull);

modelBuilder.Entity<TestSession>()
    .HasIndex(s => s.UserId);
}

}

