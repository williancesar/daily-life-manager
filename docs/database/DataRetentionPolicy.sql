-- ============================================================================
-- Data Retention Policy Implementation
-- ============================================================================

-- Function to clean up old plugin execution logs (90 days retention)
CREATE OR REPLACE FUNCTION cleanup_old_plugin_logs()
RETURNS INTEGER AS $$
DECLARE
    deleted_count INTEGER;
BEGIN
    DELETE FROM plugin_execution_logs
    WHERE created_at < CURRENT_DATE - INTERVAL '90 days';

    GET DIAGNOSTICS deleted_count = ROW_COUNT;

    RAISE NOTICE 'Deleted % old plugin execution logs', deleted_count;
    RETURN deleted_count;
END;
$$ LANGUAGE plpgsql;

-- Function to archive old execution history (1 year retention)
CREATE OR REPLACE FUNCTION archive_old_executions()
RETURNS INTEGER AS $$
DECLARE
    archived_count INTEGER;
BEGIN
    -- First, create archive table if it doesn't exist
    CREATE TABLE IF NOT EXISTS execution_history_archive (LIKE execution_history INCLUDING ALL);

    -- Insert old records into archive
    INSERT INTO execution_history_archive
    SELECT * FROM execution_history
    WHERE created_at < CURRENT_DATE - INTERVAL '1 year'
    ON CONFLICT DO NOTHING;

    -- Delete archived records from main table
    DELETE FROM execution_history
    WHERE created_at < CURRENT_DATE - INTERVAL '1 year';

    GET DIAGNOSTICS archived_count = ROW_COUNT;

    RAISE NOTICE 'Archived % execution history records', archived_count;
    RETURN archived_count;
END;
$$ LANGUAGE plpgsql;

-- Function to clean up expired OAuth tokens
CREATE OR REPLACE FUNCTION cleanup_expired_tokens()
RETURNS INTEGER AS $$
DECLARE
    deleted_count INTEGER;
BEGIN
    DELETE FROM oauth_tokens
    WHERE is_valid = false
      AND updated_at < CURRENT_DATE - INTERVAL '30 days';

    GET DIAGNOSTICS deleted_count = ROW_COUNT;

    RAISE NOTICE 'Deleted % expired OAuth tokens', deleted_count;
    RETURN deleted_count;
END;
$$ LANGUAGE plpgsql;

-- Function to expire low-relevance semantic memories
CREATE OR REPLACE FUNCTION expire_low_relevance_memories()
RETURNS INTEGER AS $$
DECLARE
    expired_count INTEGER;
BEGIN
    UPDATE semantic_memory
    SET is_active = false,
        updated_at = CURRENT_TIMESTAMP
    WHERE relevance_score < 0.3
      AND last_accessed_at < CURRENT_DATE - INTERVAL '6 months'
      AND is_active = true;

    GET DIAGNOSTICS expired_count = ROW_COUNT;

    RAISE NOTICE 'Expired % low-relevance memories', expired_count;
    RETURN expired_count;
END;
$$ LANGUAGE plpgsql;

-- Function to archive old generated tasks (6 months retention)
CREATE OR REPLACE FUNCTION archive_old_tasks()
RETURNS INTEGER AS $$
DECLARE
    archived_count INTEGER;
BEGIN
    -- Create archive table if it doesn't exist
    CREATE TABLE IF NOT EXISTS generated_tasks_archive (LIKE generated_tasks INCLUDING ALL);

    -- Insert old records into archive
    INSERT INTO generated_tasks_archive
    SELECT * FROM generated_tasks
    WHERE created_at < CURRENT_DATE - INTERVAL '6 months'
    ON CONFLICT DO NOTHING;

    -- Delete archived records from main table
    DELETE FROM generated_tasks
    WHERE created_at < CURRENT_DATE - INTERVAL '6 months';

    GET DIAGNOSTICS archived_count = ROW_COUNT;

    RAISE NOTICE 'Archived % generated tasks', archived_count;
    RETURN archived_count;
END;
$$ LANGUAGE plpgsql;

-- Master cleanup function that runs all retention policies
CREATE OR REPLACE FUNCTION run_all_retention_policies()
RETURNS TABLE (
    policy_name TEXT,
    records_affected INTEGER
) AS $$
BEGIN
    RETURN QUERY
    SELECT 'Plugin Logs Cleanup'::TEXT, cleanup_old_plugin_logs();

    RETURN QUERY
    SELECT 'Execution History Archive'::TEXT, archive_old_executions();

    RETURN QUERY
    SELECT 'Expired Tokens Cleanup'::TEXT, cleanup_expired_tokens();

    RETURN QUERY
    SELECT 'Low Relevance Memories Expiry'::TEXT, expire_low_relevance_memories();

    RETURN QUERY
    SELECT 'Generated Tasks Archive'::TEXT, archive_old_tasks();

    -- Vacuum analyze affected tables for performance
    VACUUM ANALYZE plugin_execution_logs;
    VACUUM ANALYZE execution_history;
    VACUUM ANALYZE oauth_tokens;
    VACUUM ANALYZE semantic_memory;
    VACUUM ANALYZE generated_tasks;
END;
$$ LANGUAGE plpgsql;

-- ============================================================================
-- Scheduled Jobs (using pg_cron extension)
-- ============================================================================

-- If using pg_cron, uncomment and adjust these:
/*
-- Install pg_cron extension
CREATE EXTENSION IF NOT EXISTS pg_cron;

-- Schedule daily cleanup at 3 AM
SELECT cron.schedule('daily-retention-cleanup', '0 3 * * *', 'SELECT run_all_retention_policies();');

-- Schedule partition maintenance weekly
SELECT cron.schedule('weekly-partition-maintenance', '0 2 * * 0', 'SELECT create_monthly_partitions();');

-- View scheduled jobs
SELECT * FROM cron.job;

-- Remove a job if needed
-- SELECT cron.unschedule('daily-retention-cleanup');
*/

-- ============================================================================
-- Manual Execution Commands
-- ============================================================================

-- To manually run all retention policies:
-- SELECT * FROM run_all_retention_policies();

-- To run individual policies:
-- SELECT cleanup_old_plugin_logs();
-- SELECT archive_old_executions();
-- SELECT cleanup_expired_tokens();
-- SELECT expire_low_relevance_memories();
-- SELECT archive_old_tasks();