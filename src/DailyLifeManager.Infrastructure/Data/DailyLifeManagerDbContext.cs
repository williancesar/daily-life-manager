using System.Text.Json;
using DailyLifeManager.Core.Entities;
using DailyLifeManager.Core.Models.Auth;
using Microsoft.EntityFrameworkCore;
using Pgvector.EntityFrameworkCore;
using TaskStatus = DailyLifeManager.Core.Entities.TaskStatus;

namespace DailyLifeManager.Infrastructure.Data;

public class DailyLifeManagerDbContext : DbContext
{
    public DailyLifeManagerDbContext(DbContextOptions<DailyLifeManagerDbContext> options)
        : base(options)
    {
    }

    // DbSets
    public DbSet<UserPreference> UserPreferences { get; set; } = null!;
    public DbSet<ExecutionHistory> ExecutionHistories { get; set; } = null!;
    public DbSet<SemanticMemory> SemanticMemories { get; set; } = null!;
    public DbSet<OAuthToken> OAuthTokens { get; set; } = null!;
    public DbSet<PluginExecutionLog> PluginExecutionLogs { get; set; } = null!;
    public DbSet<GeneratedTask> GeneratedTasks { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Install extensions
        modelBuilder.HasPostgresExtension("uuid-ossp");
        modelBuilder.HasPostgresExtension("pgcrypto");
        modelBuilder.HasPostgresExtension("vector");

        // Configure enums to be stored as strings
        modelBuilder.HasPostgresEnum<ExecutionStatus>();
        modelBuilder.HasPostgresEnum<PluginStatus>();
        modelBuilder.HasPostgresEnum<TaskPriority>();
        modelBuilder.HasPostgresEnum<TaskStatus>();
        modelBuilder.HasPostgresEnum<MemoryType>();
        modelBuilder.HasPostgresEnum<OAuthProvider>();
        modelBuilder.HasPostgresEnum<TaskSource>();

        // UserPreferences configuration
        modelBuilder.Entity<UserPreference>(entity =>
        {
            entity.HasIndex(e => e.Email).IsUnique();
            entity.HasIndex(e => e.IsActive).HasFilter("is_active = true");
            entity.HasIndex(e => e.LastExecutionAt);

            // Configure JSON columns
            entity.Property(e => e.PriorityRules)
                .HasConversion(
                    v => v.RootElement.GetRawText(),
                    v => JsonDocument.Parse(v, default))
                .HasColumnType("jsonb");

            entity.Property(e => e.WorkingHours)
                .HasConversion(
                    v => v.RootElement.GetRawText(),
                    v => JsonDocument.Parse(v, default))
                .HasColumnType("jsonb");

            entity.Property(e => e.TaskCategories)
                .HasConversion(
                    v => v.RootElement.GetRawText(),
                    v => JsonDocument.Parse(v, default))
                .HasColumnType("jsonb");

            entity.Property(e => e.TaskFilters)
                .HasConversion(
                    v => v.RootElement.GetRawText(),
                    v => JsonDocument.Parse(v, default))
                .HasColumnType("jsonb");

            entity.Property(e => e.NotificationPreferences)
                .HasConversion(
                    v => v.RootElement.GetRawText(),
                    v => JsonDocument.Parse(v, default))
                .HasColumnType("jsonb");

            // Default values
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        });

        // ExecutionHistory configuration
        modelBuilder.Entity<ExecutionHistory>(entity =>
        {
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.ExecutionTimestamp).IsDescending();
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => new { e.UserId, e.ExecutionTimestamp }).IsDescending();

            entity.Property(e => e.ErrorsEncountered)
                .HasConversion(
                    v => v.RootElement.GetRawText(),
                    v => JsonDocument.Parse(v, default))
                .HasColumnType("jsonb");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

            // Computed column for error count
            entity.Property(e => e.ErrorCount)
                .HasComputedColumnSql("jsonb_array_length(errors_encountered)", stored: true);

            entity.HasOne(e => e.User)
                .WithMany(u => u.ExecutionHistories)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // SemanticMemory configuration with pgvector
        modelBuilder.Entity<SemanticMemory>(entity =>
        {
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.MemoryType);
            entity.HasIndex(e => e.RelevanceScore).IsDescending();
            entity.HasIndex(e => new { e.UserId, e.MemoryType });
            entity.HasIndex(e => e.IsActive).HasFilter("is_active = true");

            // Configure vector column
            entity.Property(e => e.Embedding)
                .HasColumnType("vector(1536)"); // Adjust dimension as needed

            // Configure vector similarity index
            entity.HasIndex(e => e.Embedding)
                .HasMethod("ivfflat")
                .HasOperators("vector_cosine_ops")
                .HasStorageParameter("lists", 100);

            entity.Property(e => e.Metadata)
                .HasConversion(
                    v => v.RootElement.GetRawText(),
                    v => JsonDocument.Parse(v, default))
                .HasColumnType("jsonb");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(e => e.User)
                .WithMany(u => u.SemanticMemories)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // OAuthToken configuration
        modelBuilder.Entity<OAuthToken>(entity =>
        {
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.Provider);
            entity.HasIndex(e => new { e.UserId, e.Provider }).IsUnique();
            entity.HasIndex(e => e.TokenExpiry).HasFilter("is_valid = true");

            entity.Property(e => e.Scopes)
                .HasConversion(
                    v => v.RootElement.GetRawText(),
                    v => JsonDocument.Parse(v, default))
                .HasColumnType("jsonb");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(e => e.User)
                .WithMany(u => u.OAuthTokens)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // PluginExecutionLog configuration with partitioning
        modelBuilder.Entity<PluginExecutionLog>(entity =>
        {
            entity.HasIndex(e => e.ExecutionId);
            entity.HasIndex(e => e.PluginName);
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.CreatedAt).IsDescending();

            entity.Property(e => e.RequestParameters)
                .HasConversion(
                    v => v == null ? null : v.RootElement.GetRawText(),
                    v => v == null ? null : JsonDocument.Parse(v, default))
                .HasColumnType("jsonb");

            entity.Property(e => e.ResponseMetadata)
                .HasConversion(
                    v => v == null ? null : v.RootElement.GetRawText(),
                    v => v == null ? null : JsonDocument.Parse(v, default))
                .HasColumnType("jsonb");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(e => e.Execution)
                .WithMany(eh => eh.PluginExecutionLogs)
                .HasForeignKey(e => e.ExecutionId)
                .OnDelete(DeleteBehavior.Cascade);

            // Note: Table partitioning by range on 'created_at' should be configured
            // in SQL migrations, as EF Core doesn't support partition configuration in fluent API
            entity.ToTable("plugin_execution_logs");
        });

        // GeneratedTask configuration with partitioning
        modelBuilder.Entity<GeneratedTask>(entity =>
        {
            entity.HasIndex(e => e.ExecutionId);
            entity.HasIndex(e => e.Priority);
            entity.HasIndex(e => e.Source);
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.DueDate);
            entity.HasIndex(e => e.CreatedAt).IsDescending();
            entity.HasIndex(e => e.TodoistTaskId).HasFilter("todoist_task_id IS NOT NULL");

            entity.Property(e => e.Labels)
                .HasConversion(
                    v => v.RootElement.GetRawText(),
                    v => JsonDocument.Parse(v, default))
                .HasColumnType("jsonb");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(e => e.Execution)
                .WithMany(eh => eh.GeneratedTasks)
                .HasForeignKey(e => e.ExecutionId)
                .OnDelete(DeleteBehavior.Cascade);

            // Note: Table partitioning by range on 'created_at' should be configured
            // in SQL migrations, as EF Core doesn't support partition configuration in fluent API
            entity.ToTable("generated_tasks");
        });

        // Configure automatic updated_at trigger for all entities
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (entityType.FindProperty("UpdatedAt") != null)
            {
                modelBuilder.Entity(entityType.ClrType)
                    .Property("UpdatedAt")
                    .ValueGeneratedOnAddOrUpdate()
                    .IsConcurrencyToken();
            }
        }
    }

    // Override SaveChanges to automatically update UpdatedAt
    public override int SaveChanges()
    {
        UpdateTimestamps();
        return base.SaveChanges();
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        UpdateTimestamps();
        return await base.SaveChangesAsync(cancellationToken);
    }

    private void UpdateTimestamps()
    {
        var entries = ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Modified);

        foreach (var entry in entries)
        {
            if (entry.Entity is UserPreference userPref)
                userPref.UpdatedAt = DateTimeOffset.UtcNow;
            else if (entry.Entity is ExecutionHistory execHistory)
                execHistory.UpdatedAt = DateTimeOffset.UtcNow;
            else if (entry.Entity is SemanticMemory semanticMemory)
                semanticMemory.UpdatedAt = DateTimeOffset.UtcNow;
            else if (entry.Entity is OAuthToken oauthToken)
                oauthToken.UpdatedAt = DateTimeOffset.UtcNow;
            else if (entry.Entity is GeneratedTask generatedTask)
                generatedTask.UpdatedAt = DateTimeOffset.UtcNow;
        }
    }
}
