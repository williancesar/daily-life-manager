using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Pgvector;

#nullable disable

namespace DailyLifeManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:execution_status", "success,failed,partial,in_progress")
                .Annotation("Npgsql:Enum:memory_type", "pattern,preference,feedback,insight,correction")
                .Annotation("Npgsql:Enum:o_auth_provider", "gmail,google_calendar,todoist,outlook,slack")
                .Annotation("Npgsql:Enum:plugin_status", "success,failed,timeout,skipped")
                .Annotation("Npgsql:Enum:task_priority", "critical,important,normal,optional")
                .Annotation("Npgsql:Enum:task_source", "email,calendar,goal,recurring,manual,ai_suggested")
                .Annotation("Npgsql:Enum:task_status", "created,skipped,failed,pending")
                .Annotation("Npgsql:PostgresExtension:pgcrypto", ",,")
                .Annotation("Npgsql:PostgresExtension:uuid-ossp", ",,")
                .Annotation("Npgsql:PostgresExtension:vector", ",,");

            migrationBuilder.CreateTable(
                name: "user_preferences",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    display_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    priority_rules = table.Column<string>(type: "jsonb", nullable: false),
                    working_hours = table.Column<string>(type: "jsonb", nullable: false),
                    timezone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    task_categories = table.Column<string>(type: "jsonb", nullable: false),
                    task_filters = table.Column<string>(type: "jsonb", nullable: false),
                    notification_preferences = table.Column<string>(type: "jsonb", nullable: false),
                    ai_interaction_style = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    max_tasks_per_day = table.Column<int>(type: "integer", nullable: false),
                    auto_prioritization = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    last_execution_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", rowVersion: true, nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_preferences", x => x.user_id);
                });

            migrationBuilder.CreateTable(
                name: "execution_history",
                columns: table => new
                {
                    execution_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    execution_timestamp = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    duration_ms = table.Column<int>(type: "integer", nullable: true),
                    total_tasks_generated = table.Column<int>(type: "integer", nullable: false),
                    important_tasks_count = table.Column<int>(type: "integer", nullable: false),
                    optional_tasks_count = table.Column<int>(type: "integer", nullable: false),
                    critical_tasks_count = table.Column<int>(type: "integer", nullable: false),
                    skipped_tasks_count = table.Column<int>(type: "integer", nullable: false),
                    errors_encountered = table.Column<string>(type: "jsonb", nullable: false),
                    error_count = table.Column<int>(type: "integer", nullable: false, computedColumnSql: "jsonb_array_length(errors_encountered)", stored: true),
                    agent_reasoning_summary = table.Column<string>(type: "text", nullable: true),
                    ai_model_used = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    prompt_tokens_used = table.Column<int>(type: "integer", nullable: true),
                    completion_tokens_used = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", rowVersion: true, nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_execution_history", x => x.execution_id);
                    table.ForeignKey(
                        name: "FK_execution_history_user_preferences_user_id",
                        column: x => x.user_id,
                        principalTable: "user_preferences",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "oauth_tokens",
                columns: table => new
                {
                    token_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<int>(type: "integer", nullable: false),
                    provider_user_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    access_token_encrypted = table.Column<byte[]>(type: "bytea", nullable: false),
                    refresh_token_encrypted = table.Column<byte[]>(type: "bytea", nullable: true),
                    token_expiry = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    scopes = table.Column<string>(type: "jsonb", nullable: false),
                    is_valid = table.Column<bool>(type: "boolean", nullable: false),
                    last_refreshed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    refresh_count = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", rowVersion: true, nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_oauth_tokens", x => x.token_id);
                    table.ForeignKey(
                        name: "FK_oauth_tokens_user_preferences_user_id",
                        column: x => x.user_id,
                        principalTable: "user_preferences",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "semantic_memory",
                columns: table => new
                {
                    memory_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    memory_type = table.Column<int>(type: "integer", nullable: false),
                    content = table.Column<string>(type: "text", nullable: false),
                    embedding = table.Column<Vector>(type: "vector(1536)", nullable: true),
                    metadata = table.Column<string>(type: "jsonb", nullable: false),
                    relevance_score = table.Column<float>(type: "real", nullable: false),
                    access_count = table.Column<int>(type: "integer", nullable: false),
                    last_accessed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", rowVersion: true, nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_semantic_memory", x => x.memory_id);
                    table.ForeignKey(
                        name: "FK_semantic_memory_user_preferences_user_id",
                        column: x => x.user_id,
                        principalTable: "user_preferences",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "generated_tasks",
                columns: table => new
                {
                    task_id = table.Column<Guid>(type: "uuid", nullable: false),
                    execution_id = table.Column<Guid>(type: "uuid", nullable: false),
                    task_title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    task_description = table.Column<string>(type: "text", nullable: true),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    source = table.Column<int>(type: "integer", nullable: false),
                    source_reference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    todoist_task_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    todoist_project_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    due_date = table.Column<DateOnly>(type: "date", nullable: true),
                    due_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    estimated_duration_minutes = table.Column<int>(type: "integer", nullable: true),
                    labels = table.Column<string>(type: "jsonb", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    status_reason = table.Column<string>(type: "text", nullable: true),
                    ai_confidence_score = table.Column<float>(type: "real", nullable: true),
                    ai_reasoning = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", rowVersion: true, nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_generated_tasks", x => x.task_id);
                    table.ForeignKey(
                        name: "FK_generated_tasks_execution_history_execution_id",
                        column: x => x.execution_id,
                        principalTable: "execution_history",
                        principalColumn: "execution_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "plugin_execution_logs",
                columns: table => new
                {
                    log_id = table.Column<Guid>(type: "uuid", nullable: false),
                    execution_id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    plugin_version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    duration_ms = table.Column<int>(type: "integer", nullable: true),
                    error_message = table.Column<string>(type: "text", nullable: true),
                    error_stack_trace = table.Column<string>(type: "text", nullable: true),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    max_retries = table.Column<int>(type: "integer", nullable: false),
                    response_summary = table.Column<string>(type: "text", nullable: true),
                    items_processed = table.Column<int>(type: "integer", nullable: false),
                    items_created = table.Column<int>(type: "integer", nullable: false),
                    items_updated = table.Column<int>(type: "integer", nullable: false),
                    items_failed = table.Column<int>(type: "integer", nullable: false),
                    request_parameters = table.Column<string>(type: "jsonb", nullable: true),
                    response_metadata = table.Column<string>(type: "jsonb", nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plugin_execution_logs", x => x.log_id);
                    table.ForeignKey(
                        name: "FK_plugin_execution_logs_execution_history_execution_id",
                        column: x => x.execution_id,
                        principalTable: "execution_history",
                        principalColumn: "execution_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_execution_history_execution_timestamp",
                table: "execution_history",
                column: "execution_timestamp",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_execution_history_status",
                table: "execution_history",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_execution_history_user_id",
                table: "execution_history",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_execution_history_user_id_execution_timestamp",
                table: "execution_history",
                columns: new[] { "user_id", "execution_timestamp" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_generated_tasks_created_at",
                table: "generated_tasks",
                column: "created_at",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_generated_tasks_due_date",
                table: "generated_tasks",
                column: "due_date");

            migrationBuilder.CreateIndex(
                name: "IX_generated_tasks_execution_id",
                table: "generated_tasks",
                column: "execution_id");

            migrationBuilder.CreateIndex(
                name: "IX_generated_tasks_priority",
                table: "generated_tasks",
                column: "priority");

            migrationBuilder.CreateIndex(
                name: "IX_generated_tasks_source",
                table: "generated_tasks",
                column: "source");

            migrationBuilder.CreateIndex(
                name: "IX_generated_tasks_status",
                table: "generated_tasks",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_generated_tasks_todoist_task_id",
                table: "generated_tasks",
                column: "todoist_task_id",
                filter: "todoist_task_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_oauth_tokens_provider",
                table: "oauth_tokens",
                column: "provider");

            migrationBuilder.CreateIndex(
                name: "IX_oauth_tokens_token_expiry",
                table: "oauth_tokens",
                column: "token_expiry",
                filter: "is_valid = true");

            migrationBuilder.CreateIndex(
                name: "IX_oauth_tokens_user_id",
                table: "oauth_tokens",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_oauth_tokens_user_id_provider",
                table: "oauth_tokens",
                columns: new[] { "user_id", "provider" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_plugin_execution_logs_created_at",
                table: "plugin_execution_logs",
                column: "created_at",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_plugin_execution_logs_execution_id",
                table: "plugin_execution_logs",
                column: "execution_id");

            migrationBuilder.CreateIndex(
                name: "IX_plugin_execution_logs_plugin_name",
                table: "plugin_execution_logs",
                column: "plugin_name");

            migrationBuilder.CreateIndex(
                name: "IX_plugin_execution_logs_status",
                table: "plugin_execution_logs",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_semantic_memory_embedding",
                table: "semantic_memory",
                column: "embedding")
                .Annotation("Npgsql:IndexMethod", "ivfflat")
                .Annotation("Npgsql:IndexOperators", new[] { "vector_cosine_ops" })
                .Annotation("Npgsql:StorageParameter:lists", 100);

            migrationBuilder.CreateIndex(
                name: "IX_semantic_memory_is_active",
                table: "semantic_memory",
                column: "is_active",
                filter: "is_active = true");

            migrationBuilder.CreateIndex(
                name: "IX_semantic_memory_memory_type",
                table: "semantic_memory",
                column: "memory_type");

            migrationBuilder.CreateIndex(
                name: "IX_semantic_memory_relevance_score",
                table: "semantic_memory",
                column: "relevance_score",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_semantic_memory_user_id",
                table: "semantic_memory",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_semantic_memory_user_id_memory_type",
                table: "semantic_memory",
                columns: new[] { "user_id", "memory_type" });

            migrationBuilder.CreateIndex(
                name: "IX_user_preferences_email",
                table: "user_preferences",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_preferences_is_active",
                table: "user_preferences",
                column: "is_active",
                filter: "is_active = true");

            migrationBuilder.CreateIndex(
                name: "IX_user_preferences_last_execution_at",
                table: "user_preferences",
                column: "last_execution_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "generated_tasks");

            migrationBuilder.DropTable(
                name: "oauth_tokens");

            migrationBuilder.DropTable(
                name: "plugin_execution_logs");

            migrationBuilder.DropTable(
                name: "semantic_memory");

            migrationBuilder.DropTable(
                name: "execution_history");

            migrationBuilder.DropTable(
                name: "user_preferences");
        }
    }
}
