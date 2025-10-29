using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DailyLifeManager.Infrastructure.Data;

/// <summary>
/// Design-time factory for DailyLifeManagerDbContext.
/// Used by EF Core tools for migrations.
/// </summary>
public class DailyLifeManagerDbContextFactory : IDesignTimeDbContextFactory<DailyLifeManagerDbContext>
{
    public DailyLifeManagerDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<DailyLifeManagerDbContext>();

        // Use a default connection string for migrations
        // This will be overridden at runtime by the actual configuration
        var connectionString = "Host=localhost;Port=5432;Database=dailylifemanager;Username=dailylifemanager;Password=dev_password_change_in_production";

        optionsBuilder.UseNpgsql(connectionString, npgsqlOptions =>
        {
            npgsqlOptions.UseVector();
            npgsqlOptions.MigrationsHistoryTable("__EFMigrationsHistory", "public");
        });

        return new DailyLifeManagerDbContext(optionsBuilder.Options);
    }
}
