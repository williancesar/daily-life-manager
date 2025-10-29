-- ============================================================================
-- Daily Life Manager - PostgreSQL Database Schema
-- Version: 1.0
-- Description: Comprehensive schema for agentic todo list manager with
--              Semantic Kernel and Claude AI integration
-- ============================================================================

-- Enable required extensions
CREATE EXTENSION IF NOT EXISTS "uuid-ossp";
CREATE EXTENSION IF NOT EXISTS "pgcrypto";
CREATE EXTENSION IF NOT EXISTS "vector";

-- ============================================================================
-- ENUM TYPES
-- ============================================================================

CREATE TYPE execution_status AS ENUM ('success', 'failed', 'partial', 'in_progress');
CREATE TYPE plugin_status AS ENUM ('success', 'failed', 'timeout', 'skipped');
CREATE TYPE task_priority AS ENUM ('critical', 'important', 'normal', 'optional');
CREATE TYPE task_status AS ENUM ('created', 'skipped', 'failed', 'pending');
CREATE TYPE memory_type AS ENUM ('pattern', 'preference', 'feedback', 'insight', 'correction');
CREATE TYPE oauth_provider AS ENUM ('gmail', 'google_calendar', 'todoist', 'outlook', 'slack');
CREATE TYPE task_source AS ENUM ('email', 'calendar', 'goal', 'recurring', 'manual', 'ai_suggested');

-- ============================================================================
-- TABLE: UserPreferences
-- Purpose: Stores user-specific configuration and preferences
-- ============================================================================

CREATE TABLE user_preferences (
    user_id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),

    -- User identification
    email VARCHAR(255) UNIQUE NOT NULL,
    display_name VARCHAR(100),

    -- Configuration
    priority_rules JSONB NOT NULL DEFAULT '{}',
    working_hours JSONB NOT NULL DEFAULT '{"start": "09:00", "end": "17:00", "days": ["mon","tue","wed","thu","fri"]}',
    timezone VARCHAR(50) NOT NULL DEFAULT 'UTC',
    task_categories JSONB NOT NULL DEFAULT '[]',
    task_filters JSONB NOT NULL DEFAULT '{}',

    -- Notification preferences
    notification_preferences JSONB NOT NULL DEFAULT '{
        "email": {"enabled": true, "frequency": "daily"},
        "push": {"enabled": false},
        "summary": {"enabled": true, "time": "08:00"}
    }',

    -- AI preferences
    ai_interaction_style VARCHAR(50) DEFAULT 'balanced', -- concise, balanced, detailed
    max_tasks_per_day INTEGER DEFAULT 10 CHECK (max_tasks_per_day BETWEEN 1 AND 50),
    auto_prioritization BOOLEAN DEFAULT true,

    -- Metadata
    is_active BOOLEAN DEFAULT true,
    last_execution_at TIMESTAMP WITH TIME ZONE,
    created_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,

    -- Constraints
    CONSTRAINT valid_email CHECK (email ~* '^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Z]{2,}$'),
    CONSTRAINT valid_timezone CHECK (timezone IN (SELECT name FROM pg_timezone_names))
);

-- Indexes for UserPreferences
CREATE INDEX idx_user_preferences_email ON user_preferences(email);
CREATE INDEX idx_user_preferences_active ON user_preferences(is_active) WHERE is_active = true;
CREATE INDEX idx_user_preferences_last_execution ON user_preferences(last_execution_at);
CREATE INDEX idx_user_preferences_priority_rules ON user_preferences USING GIN(priority_rules);
CREATE INDEX idx_user_preferences_categories ON user_preferences USING GIN(task_categories);

-- ============================================================================
-- TABLE: ExecutionHistory
-- Purpose: Tracks each execution of the task generation process
-- ============================================================================

CREATE TABLE execution_history (
    execution_id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    user_id UUID NOT NULL,

    -- Execution details
    execution_timestamp TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,
    status execution_status NOT NULL DEFAULT 'in_progress',
    duration_ms INTEGER CHECK (duration_ms >= 0),

    -- Task statistics
    total_tasks_generated INTEGER DEFAULT 0 CHECK (total_tasks_generated >= 0),
    important_tasks_count INTEGER DEFAULT 0 CHECK (important_tasks_count >= 0),
    optional_tasks_count INTEGER DEFAULT 0 CHECK (optional_tasks_count >= 0),
    critical_tasks_count INTEGER DEFAULT 0 CHECK (critical_tasks_count >= 0),
    skipped_tasks_count INTEGER DEFAULT 0 CHECK (skipped_tasks_count >= 0),

    -- Error tracking
    errors_encountered JSONB DEFAULT '[]',
    error_count INTEGER GENERATED ALWAYS AS (jsonb_array_length(errors_encountered)) STORED,

    -- AI reasoning
    agent_reasoning_summary TEXT,
    ai_model_used VARCHAR(50),
    prompt_tokens_used INTEGER,
    completion_tokens_used INTEGER,

    -- Metadata
    created_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,

    -- Foreign key constraints
    CONSTRAINT fk_execution_user FOREIGN KEY (user_id)
        REFERENCES user_preferences(user_id) ON DELETE CASCADE
);

-- Indexes for ExecutionHistory
CREATE INDEX idx_execution_history_user_id ON execution_history(user_id);
CREATE INDEX idx_execution_history_timestamp ON execution_history(execution_timestamp DESC);
CREATE INDEX idx_execution_history_status ON execution_history(status);
CREATE INDEX idx_execution_history_user_timestamp ON execution_history(user_id, execution_timestamp DESC);
CREATE INDEX idx_execution_history_errors ON execution_history(error_count) WHERE error_count > 0;

-- ============================================================================
-- TABLE: SemanticMemory (with pgvector)
-- Purpose: Stores embeddings for semantic search and memory patterns
-- ============================================================================

CREATE TABLE semantic_memory (
    memory_id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    user_id UUID NOT NULL,

    -- Memory content
    memory_type memory_type NOT NULL,
    content TEXT NOT NULL,
    embedding vector(1536), -- OpenAI ada-002 dimension, adjust as needed

    -- Metadata and scoring
    metadata JSONB DEFAULT '{}',
    relevance_score FLOAT DEFAULT 1.0 CHECK (relevance_score BETWEEN 0 AND 1),
    access_count INTEGER DEFAULT 0,
    last_accessed_at TIMESTAMP WITH TIME ZONE,

    -- Versioning
    version INTEGER DEFAULT 1,
    is_active BOOLEAN DEFAULT true,

    -- Timestamps
    created_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,
    expires_at TIMESTAMP WITH TIME ZONE,

    -- Foreign key constraints
    CONSTRAINT fk_memory_user FOREIGN KEY (user_id)
        REFERENCES user_preferences(user_id) ON DELETE CASCADE
);

-- Indexes for SemanticMemory
CREATE INDEX idx_semantic_memory_user_id ON semantic_memory(user_id);
CREATE INDEX idx_semantic_memory_type ON semantic_memory(memory_type);
CREATE INDEX idx_semantic_memory_relevance ON semantic_memory(relevance_score DESC);
CREATE INDEX idx_semantic_memory_user_type ON semantic_memory(user_id, memory_type);
CREATE INDEX idx_semantic_memory_active ON semantic_memory(is_active) WHERE is_active = true;
CREATE INDEX idx_semantic_memory_metadata ON semantic_memory USING GIN(metadata);

-- Vector similarity search index (using IVFFlat for better performance at scale)
CREATE INDEX idx_semantic_memory_embedding ON semantic_memory
    USING ivfflat (embedding vector_cosine_ops)
    WITH (lists = 100); -- Adjust lists parameter based on data size

-- ============================================================================
-- TABLE: OAuthTokens (with encryption)
-- Purpose: Securely stores OAuth tokens for external service integrations
-- ============================================================================

CREATE TABLE oauth_tokens (
    token_id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    user_id UUID NOT NULL,

    -- Provider information
    provider oauth_provider NOT NULL,
    provider_user_id VARCHAR(255),

    -- Encrypted tokens (use pgcrypto for encryption)
    access_token_encrypted BYTEA NOT NULL,
    refresh_token_encrypted BYTEA,

    -- Token metadata
    token_expiry TIMESTAMP WITH TIME ZONE,
    scopes JSONB DEFAULT '[]',

    -- Status tracking
    is_valid BOOLEAN DEFAULT true,
    last_refreshed_at TIMESTAMP WITH TIME ZONE,
    refresh_count INTEGER DEFAULT 0,
    last_error TEXT,

    -- Timestamps
    created_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,

    -- Constraints
    CONSTRAINT fk_oauth_user FOREIGN KEY (user_id)
        REFERENCES user_preferences(user_id) ON DELETE CASCADE,
    CONSTRAINT unique_user_provider UNIQUE (user_id, provider)
);

-- Indexes for OAuthTokens
CREATE INDEX idx_oauth_tokens_user_id ON oauth_tokens(user_id);
CREATE INDEX idx_oauth_tokens_provider ON oauth_tokens(provider);
CREATE INDEX idx_oauth_tokens_expiry ON oauth_tokens(token_expiry) WHERE is_valid = true;
CREATE INDEX idx_oauth_tokens_valid ON oauth_tokens(is_valid, token_expiry);

-- ============================================================================
-- TABLE: PluginExecutionLogs
-- Purpose: Detailed logging of plugin executions for debugging and monitoring
-- ============================================================================

CREATE TABLE plugin_execution_logs (
    log_id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    execution_id UUID NOT NULL,

    -- Plugin information
    plugin_name VARCHAR(100) NOT NULL,
    plugin_version VARCHAR(20),

    -- Execution details
    status plugin_status NOT NULL,
    duration_ms INTEGER CHECK (duration_ms >= 0),

    -- Error handling
    error_message TEXT,
    error_stack_trace TEXT,
    retry_count INTEGER DEFAULT 0 CHECK (retry_count >= 0),
    max_retries INTEGER DEFAULT 3,

    -- Response data
    response_summary TEXT,
    items_processed INTEGER DEFAULT 0,
    items_created INTEGER DEFAULT 0,
    items_updated INTEGER DEFAULT 0,
    items_failed INTEGER DEFAULT 0,

    -- Request context
    request_parameters JSONB,
    response_metadata JSONB,

    -- Timestamps
    started_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,
    completed_at TIMESTAMP WITH TIME ZONE,
    created_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,

    -- Foreign key constraints
    CONSTRAINT fk_plugin_execution FOREIGN KEY (execution_id)
        REFERENCES execution_history(execution_id) ON DELETE CASCADE
) PARTITION BY RANGE (created_at);

-- Create monthly partitions for plugin logs (example for 2024-2025)
CREATE TABLE plugin_execution_logs_2024_01 PARTITION OF plugin_execution_logs
    FOR VALUES FROM ('2024-01-01') TO ('2024-02-01');
CREATE TABLE plugin_execution_logs_2024_02 PARTITION OF plugin_execution_logs
    FOR VALUES FROM ('2024-02-01') TO ('2024-03-01');
-- Continue creating partitions as needed...

-- Indexes for PluginExecutionLogs
CREATE INDEX idx_plugin_logs_execution_id ON plugin_execution_logs(execution_id);
CREATE INDEX idx_plugin_logs_plugin_name ON plugin_execution_logs(plugin_name);
CREATE INDEX idx_plugin_logs_status ON plugin_execution_logs(status);
CREATE INDEX idx_plugin_logs_created_at ON plugin_execution_logs(created_at DESC);
CREATE INDEX idx_plugin_logs_errors ON plugin_execution_logs(error_message)
    WHERE error_message IS NOT NULL;

-- ============================================================================
-- TABLE: GeneratedTasks (Audit Trail)
-- Purpose: Complete audit trail of all generated tasks
-- ============================================================================

CREATE TABLE generated_tasks (
    task_id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    execution_id UUID NOT NULL,

    -- Task details
    task_title VARCHAR(500) NOT NULL,
    task_description TEXT,
    priority task_priority NOT NULL DEFAULT 'normal',

    -- Source tracking
    source task_source NOT NULL,
    source_reference VARCHAR(500), -- Email ID, Calendar event ID, etc.

    -- External references
    todoist_task_id VARCHAR(100),
    todoist_project_id VARCHAR(100),

    -- Task metadata
    due_date DATE,
    due_time TIME,
    estimated_duration_minutes INTEGER CHECK (estimated_duration_minutes > 0),
    labels JSONB DEFAULT '[]',

    -- Status tracking
    status task_status NOT NULL DEFAULT 'pending',
    status_reason TEXT,

    -- AI reasoning
    ai_confidence_score FLOAT CHECK (ai_confidence_score BETWEEN 0 AND 1),
    ai_reasoning TEXT,

    -- Timestamps
    created_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT CURRENT_TIMESTAMP,
    completed_at TIMESTAMP WITH TIME ZONE,

    -- Foreign key constraints
    CONSTRAINT fk_task_execution FOREIGN KEY (execution_id)
        REFERENCES execution_history(execution_id) ON DELETE CASCADE
) PARTITION BY RANGE (created_at);

-- Create monthly partitions for tasks (example)
CREATE TABLE generated_tasks_2024_01 PARTITION OF generated_tasks
    FOR VALUES FROM ('2024-01-01') TO ('2024-02-01');
CREATE TABLE generated_tasks_2024_02 PARTITION OF generated_tasks
    FOR VALUES FROM ('2024-02-01') TO ('2024-03-01');
-- Continue creating partitions as needed...

-- Indexes for GeneratedTasks
CREATE INDEX idx_generated_tasks_execution_id ON generated_tasks(execution_id);
CREATE INDEX idx_generated_tasks_priority ON generated_tasks(priority);
CREATE INDEX idx_generated_tasks_source ON generated_tasks(source);
CREATE INDEX idx_generated_tasks_status ON generated_tasks(status);
CREATE INDEX idx_generated_tasks_due_date ON generated_tasks(due_date);
CREATE INDEX idx_generated_tasks_created_at ON generated_tasks(created_at DESC);
CREATE INDEX idx_generated_tasks_todoist_id ON generated_tasks(todoist_task_id)
    WHERE todoist_task_id IS NOT NULL;
CREATE INDEX idx_generated_tasks_labels ON generated_tasks USING GIN(labels);

-- ============================================================================
-- AUDIT TRIGGER FUNCTION
-- ============================================================================

CREATE OR REPLACE FUNCTION update_updated_at_column()
RETURNS TRIGGER AS $$
BEGIN
    NEW.updated_at = CURRENT_TIMESTAMP;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

-- Apply audit trigger to tables with updated_at
CREATE TRIGGER update_user_preferences_updated_at
    BEFORE UPDATE ON user_preferences
    FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();

CREATE TRIGGER update_execution_history_updated_at
    BEFORE UPDATE ON execution_history
    FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();

CREATE TRIGGER update_semantic_memory_updated_at
    BEFORE UPDATE ON semantic_memory
    FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();

CREATE TRIGGER update_oauth_tokens_updated_at
    BEFORE UPDATE ON oauth_tokens
    FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();

CREATE TRIGGER update_generated_tasks_updated_at
    BEFORE UPDATE ON generated_tasks
    FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();

-- ============================================================================
-- HELPER FUNCTIONS
-- ============================================================================

-- Function to encrypt OAuth tokens
CREATE OR REPLACE FUNCTION encrypt_token(token TEXT, key TEXT)
RETURNS BYTEA AS $$
BEGIN
    RETURN pgp_sym_encrypt(token, key);
END;
$$ LANGUAGE plpgsql SECURITY DEFINER;

-- Function to decrypt OAuth tokens
CREATE OR REPLACE FUNCTION decrypt_token(encrypted_token BYTEA, key TEXT)
RETURNS TEXT AS $$
BEGIN
    RETURN pgp_sym_decrypt(encrypted_token, key);
END;
$$ LANGUAGE plpgsql SECURITY DEFINER;

-- Function to search similar memories using pgvector
CREATE OR REPLACE FUNCTION search_similar_memories(
    p_user_id UUID,
    p_query_embedding vector,
    p_limit INTEGER DEFAULT 10,
    p_threshold FLOAT DEFAULT 0.7
)
RETURNS TABLE (
    memory_id UUID,
    content TEXT,
    memory_type memory_type,
    similarity FLOAT
) AS $$
BEGIN
    RETURN QUERY
    SELECT
        sm.memory_id,
        sm.content,
        sm.memory_type,
        1 - (sm.embedding <=> p_query_embedding) AS similarity
    FROM semantic_memory sm
    WHERE sm.user_id = p_user_id
        AND sm.is_active = true
        AND 1 - (sm.embedding <=> p_query_embedding) >= p_threshold
    ORDER BY sm.embedding <=> p_query_embedding
    LIMIT p_limit;
END;
$$ LANGUAGE plpgsql;

-- Function to get task statistics for a user
CREATE OR REPLACE FUNCTION get_user_task_statistics(
    p_user_id UUID,
    p_start_date DATE DEFAULT CURRENT_DATE - INTERVAL '30 days',
    p_end_date DATE DEFAULT CURRENT_DATE
)
RETURNS TABLE (
    total_tasks BIGINT,
    completed_tasks BIGINT,
    failed_tasks BIGINT,
    avg_tasks_per_day NUMERIC,
    most_common_source task_source,
    priority_distribution JSONB
) AS $$
BEGIN
    RETURN QUERY
    SELECT
        COUNT(*) AS total_tasks,
        COUNT(*) FILTER (WHERE gt.status = 'created') AS completed_tasks,
        COUNT(*) FILTER (WHERE gt.status = 'failed') AS failed_tasks,
        ROUND(COUNT(*)::NUMERIC / NULLIF(DATE_PART('day', p_end_date - p_start_date), 0), 2) AS avg_tasks_per_day,
        MODE() WITHIN GROUP (ORDER BY gt.source) AS most_common_source,
        jsonb_object_agg(gt.priority, task_count) AS priority_distribution
    FROM generated_tasks gt
    JOIN execution_history eh ON gt.execution_id = eh.execution_id
    WHERE eh.user_id = p_user_id
        AND gt.created_at::DATE BETWEEN p_start_date AND p_end_date
    GROUP BY (
        SELECT jsonb_object_agg(priority, cnt)
        FROM (
            SELECT priority, COUNT(*) as cnt
            FROM generated_tasks
            GROUP BY priority
        ) sub
    );
END;
$$ LANGUAGE plpgsql;

-- ============================================================================
-- MAINTENANCE FUNCTIONS
-- ============================================================================

-- Function to auto-create monthly partitions
CREATE OR REPLACE FUNCTION create_monthly_partitions()
RETURNS void AS $$
DECLARE
    start_date DATE;
    end_date DATE;
    partition_name TEXT;
BEGIN
    -- Create partitions for next 3 months
    FOR i IN 0..2 LOOP
        start_date := DATE_TRUNC('month', CURRENT_DATE + (i || ' months')::INTERVAL);
        end_date := DATE_TRUNC('month', start_date + INTERVAL '1 month');

        -- For plugin_execution_logs
        partition_name := 'plugin_execution_logs_' || TO_CHAR(start_date, 'YYYY_MM');
        IF NOT EXISTS (
            SELECT 1 FROM pg_tables
            WHERE tablename = partition_name
        ) THEN
            EXECUTE format('CREATE TABLE %I PARTITION OF plugin_execution_logs FOR VALUES FROM (%L) TO (%L)',
                partition_name, start_date, end_date);
        END IF;

        -- For generated_tasks
        partition_name := 'generated_tasks_' || TO_CHAR(start_date, 'YYYY_MM');
        IF NOT EXISTS (
            SELECT 1 FROM pg_tables
            WHERE tablename = partition_name
        ) THEN
            EXECUTE format('CREATE TABLE %I PARTITION OF generated_tasks FOR VALUES FROM (%L) TO (%L)',
                partition_name, start_date, end_date);
        END IF;
    END LOOP;
END;
$$ LANGUAGE plpgsql;

-- Schedule partition creation (run monthly)
-- Note: You'll need to set up a cron job or pg_cron to run this regularly

-- ============================================================================
-- VIEWS FOR COMMON QUERIES
-- ============================================================================

-- View for recent executions with statistics
CREATE OR REPLACE VIEW v_recent_executions AS
SELECT
    eh.execution_id,
    eh.user_id,
    up.email,
    up.display_name,
    eh.execution_timestamp,
    eh.status,
    eh.duration_ms,
    eh.total_tasks_generated,
    eh.important_tasks_count,
    eh.optional_tasks_count,
    eh.error_count,
    COUNT(DISTINCT pel.plugin_name) AS plugins_used,
    COUNT(pel.log_id) FILTER (WHERE pel.status = 'failed') AS failed_plugins
FROM execution_history eh
JOIN user_preferences up ON eh.user_id = up.user_id
LEFT JOIN plugin_execution_logs pel ON eh.execution_id = pel.execution_id
WHERE eh.execution_timestamp >= CURRENT_DATE - INTERVAL '7 days'
GROUP BY eh.execution_id, up.email, up.display_name;

-- View for token status
CREATE OR REPLACE VIEW v_oauth_token_status AS
SELECT
    ot.user_id,
    up.email,
    ot.provider,
    ot.is_valid,
    ot.token_expiry,
    CASE
        WHEN ot.token_expiry IS NULL THEN 'no_expiry'
        WHEN ot.token_expiry < CURRENT_TIMESTAMP THEN 'expired'
        WHEN ot.token_expiry < CURRENT_TIMESTAMP + INTERVAL '1 day' THEN 'expiring_soon'
        ELSE 'valid'
    END AS token_status,
    ot.last_refreshed_at,
    ot.refresh_count
FROM oauth_tokens ot
JOIN user_preferences up ON ot.user_id = up.user_id;

-- ============================================================================
-- ROW LEVEL SECURITY (RLS) - Optional but recommended
-- ============================================================================

-- Enable RLS on sensitive tables
ALTER TABLE user_preferences ENABLE ROW LEVEL SECURITY;
ALTER TABLE oauth_tokens ENABLE ROW LEVEL SECURITY;
ALTER TABLE semantic_memory ENABLE ROW LEVEL SECURITY;

-- Create policies (adjust based on your authentication method)
-- Example: Users can only access their own data
CREATE POLICY user_preferences_isolation ON user_preferences
    FOR ALL USING (user_id = current_setting('app.current_user_id')::UUID);

CREATE POLICY oauth_tokens_isolation ON oauth_tokens
    FOR ALL USING (user_id = current_setting('app.current_user_id')::UUID);

CREATE POLICY semantic_memory_isolation ON semantic_memory
    FOR ALL USING (user_id = current_setting('app.current_user_id')::UUID);

-- ============================================================================
-- GRANTS (Adjust based on your application's database users)
-- ============================================================================

-- Create application role
CREATE ROLE dailylife_app;

-- Grant permissions
GRANT USAGE ON SCHEMA public TO dailylife_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO dailylife_app;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO dailylife_app;
GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA public TO dailylife_app;

-- ============================================================================
-- DATA RETENTION POLICIES (as comments - implement with pg_cron or similar)
-- ============================================================================

/*
-- Recommended retention policies:

1. ExecutionHistory: Keep for 1 year, archive older
2. PluginExecutionLogs: Keep for 90 days (due to high volume)
3. GeneratedTasks: Keep for 6 months active, archive older
4. SemanticMemory: Keep indefinitely but expire low-relevance after 6 months
5. OAuthTokens: Keep only valid tokens, delete expired after 30 days

-- Example cleanup queries (run via scheduled job):

-- Remove old plugin logs
DELETE FROM plugin_execution_logs
WHERE created_at < CURRENT_DATE - INTERVAL '90 days';

-- Archive old execution history
INSERT INTO execution_history_archive
SELECT * FROM execution_history
WHERE created_at < CURRENT_DATE - INTERVAL '1 year';

DELETE FROM execution_history
WHERE created_at < CURRENT_DATE - INTERVAL '1 year';

-- Clean up expired tokens
DELETE FROM oauth_tokens
WHERE is_valid = false
  AND updated_at < CURRENT_DATE - INTERVAL '30 days';

-- Expire low-relevance memories
UPDATE semantic_memory
SET is_active = false
WHERE relevance_score < 0.3
  AND last_accessed_at < CURRENT_DATE - INTERVAL '6 months';
*/

-- ============================================================================
-- END OF SCHEMA
-- ============================================================================