using System.Text.Json;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Imports;
using BodyStack.Server.Domain.Intervals;
using BodyStack.Server.Domain.Meals;
using BodyStack.Server.Domain.Races;
using BodyStack.Server.Domain.Watch;
using BodyStack.Server.Domain.Weights;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace BodyStack.Server.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityUserContext<Account, Guid>(options)
{
    public DbSet<Connection> Connections => Set<Connection>();
    public DbSet<EatenDay> EatenDays => Set<EatenDay>();
    public DbSet<SleepRecord> Sleep => Set<SleepRecord>();
    public DbSet<WorkoutRecord> Workouts => Set<WorkoutRecord>();
    public DbSet<WatchExport> WatchExports => Set<WatchExport>();
    public DbSet<WatchMonth> WatchMonths => Set<WatchMonth>();
    public DbSet<WeightRecord> Weights => Set<WeightRecord>();
    public DbSet<HistoryImport> HistoryImports => Set<HistoryImport>();
    public DbSet<Race> Races => Set<Race>();
    public DbSet<IntervalsFetch> IntervalsFetches => Set<IntervalsFetch>();
    public DbSet<IntervalsDay> IntervalsDays => Set<IntervalsDay>();
    public DbSet<IntervalsWorkout> IntervalsWorkouts => Set<IntervalsWorkout>();
    public DbSet<PlannedRace> PlannedRaces => Set<PlannedRace>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Account>(account =>
        {
            account.ToTable("Accounts");
            account.Property(x => x.TimeZoneId).HasMaxLength(64);
        });

        modelBuilder.Entity<Connection>(connection =>
        {
            connection.HasKey(x => new { x.AccountId, x.Service });
            connection.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
            connection.Property(x => x.Service).HasConversion<string>().HasMaxLength(16);
        });

        modelBuilder.Entity<EatenDay>(day =>
        {
            day.HasKey(x => new { x.AccountId, x.Date });
            day.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
            day.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            day.Property(x => x.Meals)
                .HasColumnType("jsonb")
                .HasConversion(
                    meals => JsonSerializer.Serialize(meals, JsonSerializerOptions.Default),
                    json => JsonSerializer.Deserialize<List<Meal>>(json, JsonSerializerOptions.Default)!,
                    // Meals are always replaced as a whole, never edited in place.
                    new ValueComparer<IReadOnlyList<Meal>>(
                        (a, b) => ReferenceEquals(a, b),
                        meals => meals.Count,
                        meals => meals));
        });

        modelBuilder.Entity<SleepRecord>(sleep =>
        {
            sleep.HasKey(x => new { x.AccountId, x.StartedAt, x.IsNap });
            sleep.HasIndex(x => new { x.AccountId, x.Date });
            sleep.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WorkoutRecord>(workout =>
        {
            workout.HasKey(x => new { x.AccountId, x.Id });
            workout.HasIndex(x => new { x.AccountId, x.Date });
            workout.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
            workout.Property(x => x.Type).HasMaxLength(32);
            workout.Property(x => x.LocalStart).HasColumnType("timestamp without time zone");
            workout.Property(x => x.LocalEnd).HasColumnType("timestamp without time zone");
        });

        modelBuilder.Entity<WeightRecord>(weight =>
        {
            weight.HasKey(x => new { x.AccountId, x.Date, x.Source });
            weight.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
            weight.Property(x => x.Kilograms).HasPrecision(5, 2);
            weight.Property(x => x.Source).HasConversion<string>().HasMaxLength(16);
        });

        modelBuilder.Entity<HistoryImport>(import =>
        {
            import.HasKey(x => x.AccountId);
            import.HasOne<Account>().WithOne().HasForeignKey<HistoryImport>(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
            import.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            import.Property(x => x.ErrorCode).HasMaxLength(64);
        });

        modelBuilder.Entity<Race>(race =>
        {
            race.HasKey(x => new { x.AccountId, x.Id });
            race.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
            race.Property(x => x.Name).HasMaxLength(Race.MaxNameLength);
            race.OwnsOne(x => x.Plan);
        });

        modelBuilder.Entity<WatchExport>(export =>
        {
            export.HasKey(x => x.AccountId);
            export.HasOne<Account>().WithOne().HasForeignKey<WatchExport>(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
            export.Property(x => x.Gender).HasMaxLength(32);
        });

        modelBuilder.Entity<WatchMonth>(month =>
        {
            month.HasKey(x => new { x.AccountId, x.Month });
            month.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IntervalsFetch>(fetch =>
        {
            fetch.HasKey(x => new { x.AccountId, x.Kind });
            fetch.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
            fetch.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        });

        modelBuilder.Entity<IntervalsDay>(day =>
        {
            day.HasKey(x => new { x.AccountId, x.Date });
            day.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
            day.Property(x => x.Protein).HasPrecision(6, 1);
            day.Property(x => x.Fat).HasPrecision(6, 1);
            day.Property(x => x.Carbohydrate).HasPrecision(6, 1);
        });

        modelBuilder.Entity<IntervalsWorkout>(workout =>
        {
            workout.HasKey(x => new { x.AccountId, x.Id });
            workout.HasIndex(x => new { x.AccountId, x.Date });
            workout.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
            workout.Property(x => x.Id).HasMaxLength(IntervalsWorkout.MaxIdLength);
            workout.Property(x => x.Type).HasMaxLength(32);
        });

        modelBuilder.Entity<PlannedRace>(race =>
        {
            race.HasKey(x => new { x.AccountId, x.Id });
            race.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
            race.Property(x => x.Id).HasMaxLength(IntervalsWorkout.MaxIdLength);
            race.Property(x => x.Name).HasMaxLength(Race.MaxNameLength);
        });
    }
}
