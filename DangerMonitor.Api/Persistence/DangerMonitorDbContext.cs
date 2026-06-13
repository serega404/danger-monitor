using DangerMonitor.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace DangerMonitor.Api.Persistence;

public sealed class DangerMonitorDbContext(DbContextOptions<DangerMonitorDbContext> options) : DbContext(options)
{
    public DbSet<TelegramMessageEntity> TelegramMessages => Set<TelegramMessageEntity>();
    public DbSet<ClassificationResultEntity> ClassificationResults => Set<ClassificationResultEntity>();
    public DbSet<StateChangeEntity> StateChanges => Set<StateChangeEntity>();
    public DbSet<CurrentStateEntity> CurrentStates => Set<CurrentStateEntity>();
    public DbSet<ClassifierDisagreementEntity> ClassifierDisagreements => Set<ClassifierDisagreementEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TelegramMessageEntity>(entity =>
        {
            entity.HasIndex(x => new { x.SourceChannel, x.TelegramMessageId }).IsUnique();
            entity.Property(x => x.RawText).IsRequired();
            entity.Property(x => x.CleanText).IsRequired();
        });

        modelBuilder.Entity<ClassificationResultEntity>(entity =>
        {
            entity.Property(x => x.MessageKind).HasConversion<string>();
            entity.Property(x => x.ThreatType).HasConversion<string>();
            entity.Property(x => x.DangerLevel).HasConversion<string>();
            entity.Property(x => x.LocationScope).HasConversion<string>();
            entity.HasOne(x => x.TelegramMessage)
                .WithMany(x => x.Classifications)
                .HasForeignKey(x => x.TelegramMessageId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StateChangeEntity>(entity =>
        {
            entity.Property(x => x.ThreatType).HasConversion<string>();
            entity.Property(x => x.PreviousLevel).HasConversion<string>();
            entity.Property(x => x.NewLevel).HasConversion<string>();
        });

        modelBuilder.Entity<CurrentStateEntity>(entity =>
        {
            entity.HasKey(x => x.ThreatType);
            entity.Property(x => x.ThreatType).HasConversion<string>();
            entity.Property(x => x.DangerLevel).HasConversion<string>();
            entity.Property(x => x.LocationScope).HasConversion<string>();
            entity.HasData(
                new CurrentStateEntity { ThreatType = ThreatType.Drone, DangerLevel = DangerLevel.Clear, UpdatedAt = DateTimeOffset.UnixEpoch, Reason = "initial state" },
                new CurrentStateEntity { ThreatType = ThreatType.Missile, DangerLevel = DangerLevel.Clear, UpdatedAt = DateTimeOffset.UnixEpoch, Reason = "initial state" });
        });

        modelBuilder.Entity<ClassifierDisagreementEntity>(entity =>
        {
            entity.HasOne(x => x.TelegramMessage)
                .WithMany()
                .HasForeignKey(x => x.TelegramMessageId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
