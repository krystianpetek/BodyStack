using System.Text.Json;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Domain.Meals;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace BodyStack.Server.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityUserContext<Account, Guid>(options)
{
    public DbSet<Connection> Connections => Set<Connection>();
    public DbSet<EatenDay> EatenDays => Set<EatenDay>();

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
    }
}
