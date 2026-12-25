namespace AppCore.Infrastructure.Persistence.Migrations.ApplicationDb;

internal static class DataStudioSql
{
    public const string CreateFunctions = """
        CREATE OR REPLACE FUNCTION dh_try_numeric_text(s text, loc text DEFAULT 'auto')
        RETURNS numeric LANGUAGE plpgsql IMMUTABLE AS $$
        DECLARE
            neg boolean := false;
            pct boolean := false;
            last_dot int;
            last_comma int;
            res numeric;
        BEGIN
            IF s IS NULL THEN RETURN NULL; END IF;
            s := btrim(s);
            IF s = '' THEN RETURN NULL; END IF;
            IF s ~ '^\(.*\)$' THEN neg := true; s := substr(s, 2, length(s) - 2); END IF;
            IF right(s, 1) = '%' THEN pct := true; END IF;
            s := regexp_replace(s, '[^0-9.,\-]', '', 'g');
            IF s = '' THEN RETURN NULL; END IF;

            IF loc = 'vi' THEN
                s := replace(replace(s, '.', ''), ',', '.');
            ELSIF loc = 'en' THEN
                s := replace(s, ',', '');
            ELSE
                last_dot := length(s) - strpos(reverse(s), '.') + 1;
                last_comma := length(s) - strpos(reverse(s), ',') + 1;
                IF strpos(s, '.') > 0 AND strpos(s, ',') > 0 THEN
                    IF last_comma > last_dot THEN
                        s := replace(replace(s, '.', ''), ',', '.');
                    ELSE
                        s := replace(s, ',', '');
                    END IF;
                ELSIF strpos(s, ',') > 0 THEN
                    IF s ~ '^-?\d{1,3}(,\d{3})+$' THEN s := replace(s, ',', '');
                    ELSE s := replace(s, ',', '.'); END IF;
                ELSIF s ~ '^-?\d{1,3}(\.\d{3}){2,}$' THEN
                    s := replace(s, '.', '');
                END IF;
            END IF;

            IF s !~ '^-?\d+(\.\d+)?$' THEN RETURN NULL; END IF;
            res := s::numeric;
            IF pct THEN res := res / 100; END IF;
            IF neg THEN res := -res; END IF;
            RETURN res;
        EXCEPTION WHEN others THEN
            RETURN NULL;
        END $$;

        CREATE OR REPLACE FUNCTION dh_try_numeric(v jsonb, loc text DEFAULT 'auto')
        RETURNS numeric LANGUAGE plpgsql IMMUTABLE AS $$
        BEGIN
            IF v IS NULL THEN RETURN NULL; END IF;
            CASE jsonb_typeof(v)
                WHEN 'number' THEN RETURN (v #>> '{}')::numeric;
                WHEN 'string' THEN RETURN dh_try_numeric_text(v #>> '{}', loc);
                WHEN 'boolean' THEN RETURN CASE WHEN (v #>> '{}')::boolean THEN 1 ELSE 0 END;
                ELSE RETURN NULL;
            END CASE;
        EXCEPTION WHEN others THEN
            RETURN NULL;
        END $$;

        CREATE OR REPLACE FUNCTION dh_try_bool(v jsonb)
        RETURNS boolean LANGUAGE plpgsql IMMUTABLE AS $$
        DECLARE s text;
        BEGIN
            IF v IS NULL THEN RETURN NULL; END IF;
            CASE jsonb_typeof(v)
                WHEN 'boolean' THEN RETURN (v #>> '{}')::boolean;
                WHEN 'number' THEN RETURN (v #>> '{}')::numeric <> 0;
                WHEN 'string' THEN
                    s := lower(btrim(v #>> '{}'));
                    IF s IN ('true', 't', '1', 'yes', 'y', 'có', 'co', 'x', '✓', 'checked', 'on') THEN RETURN true; END IF;
                    IF s IN ('false', 'f', '0', 'no', 'n', 'không', 'khong', '', 'off', 'unchecked') THEN RETURN false; END IF;
                    RETURN NULL;
                ELSE RETURN NULL;
            END CASE;
        EXCEPTION WHEN others THEN
            RETURN NULL;
        END $$;

        CREATE OR REPLACE FUNCTION dh_try_timestamptz(v jsonb, fmt text DEFAULT 'auto', tz text DEFAULT 'Asia/Ho_Chi_Minh')
        RETURNS timestamptz LANGUAGE plpgsql STABLE AS $$
        DECLARE
            s text;
            n numeric;
            m text[];
        BEGIN
            IF v IS NULL OR jsonb_typeof(v) NOT IN ('number', 'string') THEN RETURN NULL; END IF;
            s := btrim(v #>> '{}');
            IF s = '' THEN RETURN NULL; END IF;

            IF jsonb_typeof(v) = 'number' OR (fmt = 'auto' AND s ~ '^\d{10,13}$') OR fmt IN ('epoch_s', 'epoch_ms') THEN
                n := s::numeric;
                IF fmt = 'epoch_ms' OR (fmt <> 'epoch_s' AND abs(n) >= 100000000000) THEN
                    RETURN to_timestamp(n / 1000);
                END IF;
                RETURN to_timestamp(n);
            END IF;

            IF fmt = 'auto' THEN
                IF s ~ '^\d{4}-\d{2}-\d{2}' THEN
                    IF s ~ '(Z|[+-]\d{2}:?\d{2})$' THEN RETURN s::timestamptz; END IF;
                    RETURN s::timestamp AT TIME ZONE tz;
                END IF;
                m := regexp_match(s, '^(\d{1,2})/(\d{1,2})/(\d{4})(?:[ T](\d{1,2}):(\d{2})(?::(\d{2}))?)?$');
                IF m IS NOT NULL THEN
                    RETURN make_timestamp(m[3]::int, m[2]::int, m[1]::int,
                        coalesce(m[4], '0')::int, coalesce(m[5], '0')::int, coalesce(m[6], '0')::double precision)
                        AT TIME ZONE tz;
                END IF;
                m := regexp_match(s, '^(\d{4})/(\d{1,2})/(\d{1,2})(?:[ T](\d{1,2}):(\d{2})(?::(\d{2}))?)?$');
                IF m IS NOT NULL THEN
                    RETURN make_timestamp(m[1]::int, m[2]::int, m[3]::int,
                        coalesce(m[4], '0')::int, coalesce(m[5], '0')::int, coalesce(m[6], '0')::double precision)
                        AT TIME ZONE tz;
                END IF;
                RETURN NULL;
            END IF;

            RETURN to_timestamp(s, fmt)::timestamp AT TIME ZONE tz;
        EXCEPTION WHEN others THEN
            RETURN NULL;
        END $$;

        CREATE OR REPLACE FUNCTION dh_try_date(v jsonb, fmt text DEFAULT 'auto', tz text DEFAULT 'Asia/Ho_Chi_Minh')
        RETURNS date LANGUAGE plpgsql STABLE AS $$
        BEGIN
            RETURN (dh_try_timestamptz(v, fmt, tz) AT TIME ZONE tz)::date;
        EXCEPTION WHEN others THEN
            RETURN NULL;
        END $$;

        CREATE OR REPLACE FUNCTION dh_try_text(v jsonb)
        RETURNS text LANGUAGE plpgsql IMMUTABLE AS $$
        BEGIN
            IF v IS NULL OR jsonb_typeof(v) = 'null' THEN RETURN NULL; END IF;
            CASE jsonb_typeof(v)
                WHEN 'string', 'number', 'boolean' THEN RETURN v #>> '{}';
                WHEN 'object' THEN RETURN coalesce(v ->> 'text', v ->> 'name', v ->> 'link', v ->> 'id', v::text);
                WHEN 'array' THEN
                    RETURN (
                        SELECT string_agg(
                            CASE jsonb_typeof(e)
                                WHEN 'object' THEN coalesce(e ->> 'text', e ->> 'name', e ->> 'link', e ->> 'id', e::text)
                                ELSE e #>> '{}'
                            END, ', ')
                        FROM jsonb_array_elements(v) AS e);
                ELSE RETURN NULL;
            END CASE;
        EXCEPTION WHEN others THEN
            RETURN NULL;
        END $$;
        """;

    public const string DropFunctions = """
        DROP FUNCTION IF EXISTS dh_try_text(jsonb);
        DROP FUNCTION IF EXISTS dh_try_date(jsonb, text, text);
        DROP FUNCTION IF EXISTS dh_try_timestamptz(jsonb, text, text);
        DROP FUNCTION IF EXISTS dh_try_bool(jsonb);
        DROP FUNCTION IF EXISTS dh_try_numeric(jsonb, text);
        DROP FUNCTION IF EXISTS dh_try_numeric_text(text, text);
        """;
}
