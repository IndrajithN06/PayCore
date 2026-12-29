namespace PayCore.Infrastructure.Persistence;

/// <summary>
/// Keeps these tables out of reach of Supabase's browser-facing Data API. The
/// private schema is not exposed by it, its roles are given nothing, and row
/// level security with no policy denies any other non-owner.
/// <para>
/// This is not tenant isolation: the API enforces that in its own queries, and
/// the database owner bypasses row level security.
/// </para>
/// </summary>
public static class DatabaseSecurity
{
    public const string LockDown = """
        REVOKE ALL ON SCHEMA paycore FROM PUBLIC;

        ALTER TABLE paycore.merchants ENABLE ROW LEVEL SECURITY;
        ALTER TABLE paycore.merchant_users ENABLE ROW LEVEL SECURITY;
        ALTER TABLE paycore.payments ENABLE ROW LEVEL SECURITY;
        ALTER TABLE paycore.capture_attempts ENABLE ROW LEVEL SECURITY;
        ALTER TABLE paycore.release_attempts ENABLE ROW LEVEL SECURITY;
        ALTER TABLE paycore.capture_lookups ENABLE ROW LEVEL SECURITY;
        ALTER TABLE paycore.__ef_migrations ENABLE ROW LEVEL SECURITY;

        DO $$
        DECLARE browser_role text;
        BEGIN
            FOREACH browser_role IN ARRAY ARRAY['anon', 'authenticated'] LOOP
                IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = browser_role) THEN
                    EXECUTE format('REVOKE ALL ON SCHEMA paycore FROM %I', browser_role);
                    EXECUTE format('REVOKE ALL ON ALL TABLES IN SCHEMA paycore FROM %I', browser_role);
                END IF;
            END LOOP;
        END $$;
        """;
}
