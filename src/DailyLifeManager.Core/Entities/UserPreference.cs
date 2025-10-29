using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;

namespace DailyLifeManager.Core.Entities;

[Table("user_preferences")]
public class UserPreference
{
    [Key]
    [Column("user_id")]
    public Guid UserId { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(255)]
    [Column("email")]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [MaxLength(100)]
    [Column("display_name")]
    public string? DisplayName { get; set; }

    [Required]
    [Column("priority_rules", TypeName = "jsonb")]
    public JsonDocument PriorityRules { get; set; } = JsonDocument.Parse("{}");

    [Required]
    [Column("working_hours", TypeName = "jsonb")]
    public JsonDocument WorkingHours { get; set; } = JsonDocument.Parse(@"{""start"": ""09:00"", ""end"": ""17:00"", ""days"": [""mon"",""tue"",""wed"",""thu"",""fri""]}");

    [Required]
    [MaxLength(50)]
    [Column("timezone")]
    public string Timezone { get; set; } = "UTC";

    [Required]
    [Column("task_categories", TypeName = "jsonb")]
    public JsonDocument TaskCategories { get; set; } = JsonDocument.Parse("[]");

    [Required]
    [Column("task_filters", TypeName = "jsonb")]
    public JsonDocument TaskFilters { get; set; } = JsonDocument.Parse("{}");

    [Required]
    [Column("notification_preferences", TypeName = "jsonb")]
    public JsonDocument NotificationPreferences { get; set; } = JsonDocument.Parse(@"{
        ""email"": {""enabled"": true, ""frequency"": ""daily""},
        ""push"": {""enabled"": false},
        ""summary"": {""enabled"": true, ""time"": ""08:00""}
    }");

    [MaxLength(50)]
    [Column("ai_interaction_style")]
    public string AiInteractionStyle { get; set; } = "balanced";

    [Column("max_tasks_per_day")]
    [Range(1, 50)]
    public int MaxTasksPerDay { get; set; } = 10;

    [Column("auto_prioritization")]
    public bool AutoPrioritization { get; set; } = true;

    [Column("is_active")]
    public bool IsActive { get; set; } = true;

    [Column("last_execution_at")]
    public DateTimeOffset? LastExecutionAt { get; set; }

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    [Column("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    // Navigation properties
    public virtual ICollection<ExecutionHistory> ExecutionHistories { get; set; } = new List<ExecutionHistory>();
    public virtual ICollection<SemanticMemory> SemanticMemories { get; set; } = new List<SemanticMemory>();
    public virtual ICollection<OAuthToken> OAuthTokens { get; set; } = new List<OAuthToken>();
}
