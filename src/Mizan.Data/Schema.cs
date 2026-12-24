namespace Mizan.Data;

/// <summary>One forward-only schema step. Version N is applied once and recorded in PRAGMA user_version.</summary>
internal sealed record Migration(int Version, string Description, string[] Statements);

internal static class Schema
{
    // Defaults use UTC+3 (company time), never the PC's own time zone. The program always writes explicit times as well.
    const string Now = "(strftime('%Y-%m-%dT%H:%M:%S','now','+3 hours'))";

    /// <summary>
    /// To change the schema later: append a Migration with the next version number.
    /// NEVER edit a released migration - databases that already ran it will not run it again.
    /// A brand-new installation starts with version 1 and NO data except the company row: no users (the first start asks for
    /// the administrator), no customers, no tickets.
    /// </summary>
    public static readonly Migration[] Migrations =
    {
        new(1, "clean installation: master data, users, tickets", new[]
        {
            // ---- company + users
            @"CREATE TABLE company_settings (
                id                 INTEGER PRIMARY KEY CHECK (id = 1),
                company_name       TEXT NOT NULL,
                location           TEXT NOT NULL,
                phone_numbers      TEXT NOT NULL,
                weighing_fee_cents INTEGER NOT NULL DEFAULT 0 CHECK (weighing_fee_cents >= 0),
                first_ticket_nr    INTEGER NOT NULL DEFAULT 1 CHECK (first_ticket_nr >= 1),
                updated_at         TEXT)",

            // (the generic placeholder row of a brand-new installation; the Super-Admin or the Agent types the real details in Master data > Company.
            //  Databases created by earlier versions keep the details they already have.)
            "INSERT INTO company_settings (id, company_name, location, phone_numbers) VALUES (1, 'MY COMPANY', 'CITY, COUNTRY', '-')",

            @"CREATE TABLE users (
                id            INTEGER PRIMARY KEY AUTOINCREMENT,
                username      TEXT NOT NULL UNIQUE COLLATE NOCASE,
                full_name     TEXT NOT NULL,
                role          TEXT NOT NULL DEFAULT 'OPERATOR' CHECK (role IN ('ADMIN','OPERATOR')),
                password_hash TEXT NOT NULL,
                is_active     INTEGER NOT NULL DEFAULT 1 CHECK (is_active IN (0,1)),
                created_at    TEXT NOT NULL DEFAULT " + Now + ")",

            // ---- master data
            @"CREATE TABLE customers (
                id         INTEGER PRIMARY KEY AUTOINCREMENT,
                name       TEXT NOT NULL UNIQUE COLLATE NOCASE,
                phone      TEXT,
                tin_number TEXT,
                address    TEXT,
                is_active  INTEGER NOT NULL DEFAULT 1 CHECK (is_active IN (0,1)),
                created_at TEXT NOT NULL DEFAULT " + Now + ")",

            @"CREATE TABLE materials (
                id         INTEGER PRIMARY KEY AUTOINCREMENT,
                code       TEXT UNIQUE COLLATE NOCASE,
                name       TEXT NOT NULL UNIQUE COLLATE NOCASE,
                unit       TEXT NOT NULL DEFAULT 'kg',
                is_active  INTEGER NOT NULL DEFAULT 1 CHECK (is_active IN (0,1)),
                created_at TEXT NOT NULL DEFAULT " + Now + ")",

            @"CREATE TABLE vehicles (
                id                  INTEGER PRIMARY KEY AUTOINCREMENT,
                license_plate       TEXT NOT NULL UNIQUE COLLATE NOCASE,
                default_customer_id INTEGER REFERENCES customers(id) ON DELETE SET NULL,
                last_known_tare_kg  REAL,
                notes               TEXT,
                created_at          TEXT NOT NULL DEFAULT " + Now + ")",

            @"CREATE TABLE locations (
                id   INTEGER PRIMARY KEY AUTOINCREMENT,
                name TEXT NOT NULL UNIQUE COLLATE NOCASE)",

            // ---- tickets
            @"CREATE TABLE weighing_tickets (
                id        INTEGER PRIMARY KEY AUTOINCREMENT,
                ticket_nr INTEGER NOT NULL UNIQUE,

                vehicle_id   INTEGER NOT NULL REFERENCES vehicles(id),
                customer_id  INTEGER REFERENCES customers(id),
                material_id  INTEGER REFERENCES materials(id),
                operator_id  INTEGER NOT NULL REFERENCES users(id),
                come_from_id INTEGER REFERENCES locations(id),
                go_from_id   INTEGER REFERENCES locations(id),

                license_plate_snapshot TEXT NOT NULL,
                trailer_plate_snapshot TEXT,
                customer_name_snapshot TEXT,
                material_name_snapshot TEXT,
                come_from_text         TEXT,
                go_from_text           TEXT,
                explanation            TEXT,

                first_weight_kg  REAL NOT NULL CHECK (first_weight_kg > 0),
                first_alibi_nr   INTEGER,
                first_is_manual  INTEGER NOT NULL DEFAULT 0 CHECK (first_is_manual IN (0,1)),
                enter_datetime   TEXT NOT NULL,

                second_weight_kg REAL CHECK (second_weight_kg IS NULL OR second_weight_kg > 0),
                second_alibi_nr  INTEGER,
                second_is_manual INTEGER NOT NULL DEFAULT 0 CHECK (second_is_manual IN (0,1)),
                exit_datetime    TEXT,

                net_weight_kg      REAL,
                weighing_fee_cents INTEGER NOT NULL DEFAULT 0,
                transaction_type   TEXT CHECK (transaction_type IS NULL OR transaction_type IN ('INBOUND','OUTBOUND')),
                status             TEXT NOT NULL DEFAULT 'OPEN' CHECK (status IN ('OPEN','COMPLETED','VOIDED')),
                raw_serial_payload TEXT,
                created_at         TEXT NOT NULL DEFAULT " + Now + @",
                updated_at         TEXT,

                CHECK (status <> 'COMPLETED' OR (second_weight_kg IS NOT NULL AND exit_datetime IS NOT NULL
                                                 AND net_weight_kg IS NOT NULL AND transaction_type IS NOT NULL)),

                -- customer and material can never be empty on a completed ticket or on any manual entry
                CHECK ((status <> 'COMPLETED' AND first_is_manual = 0 AND second_is_manual = 0)
                       OR (trim(COALESCE(customer_name_snapshot, '')) <> '' AND trim(COALESCE(material_name_snapshot, '')) <> '')))",

            // ---- indexes
            "CREATE INDEX ix_vehicles_default_customer ON vehicles(default_customer_id)",
            "CREATE INDEX ix_tickets_status    ON weighing_tickets(status)",
            "CREATE INDEX ix_tickets_vehicle   ON weighing_tickets(vehicle_id)",
            "CREATE INDEX ix_tickets_customer  ON weighing_tickets(customer_id)",
            "CREATE INDEX ix_tickets_material  ON weighing_tickets(material_id)",
            "CREATE INDEX ix_tickets_operator  ON weighing_tickets(operator_id)",
            "CREATE INDEX ix_tickets_come_from ON weighing_tickets(come_from_id)",
            "CREATE INDEX ix_tickets_go_from   ON weighing_tickets(go_from_id)",
            "CREATE INDEX ix_tickets_enter     ON weighing_tickets(enter_datetime)",
            "CREATE INDEX ix_tickets_exit      ON weighing_tickets(exit_datetime)",
            "CREATE INDEX ix_tickets_plate     ON weighing_tickets(license_plate_snapshot)",
            // a truck can only be inside the yard once
            "CREATE UNIQUE INDEX ux_tickets_one_open_per_vehicle ON weighing_tickets(vehicle_id) WHERE status = 'OPEN'",

            // ---- audit protection enforced by the database itself
            @"CREATE TRIGGER trg_tickets_no_delete BEFORE DELETE ON weighing_tickets
              BEGIN SELECT RAISE(ABORT, 'Tickets cannot be deleted - void the ticket instead.'); END",

            @"CREATE TRIGGER trg_tickets_voided_readonly BEFORE UPDATE ON weighing_tickets
              WHEN OLD.status = 'VOIDED'
              BEGIN SELECT RAISE(ABORT, 'A voided ticket is read-only.'); END",

            @"CREATE TRIGGER trg_tickets_no_reopen BEFORE UPDATE ON weighing_tickets
              WHEN OLD.status = 'COMPLETED' AND NEW.status = 'OPEN'
              BEGIN SELECT RAISE(ABORT, 'A completed ticket cannot be re-opened.'); END",

            @"CREATE TRIGGER trg_tickets_core_immutable BEFORE UPDATE ON weighing_tickets
              WHEN NEW.ticket_nr IS NOT OLD.ticket_nr
                OR NEW.vehicle_id IS NOT OLD.vehicle_id
                OR NEW.operator_id IS NOT OLD.operator_id
                OR NEW.license_plate_snapshot IS NOT OLD.license_plate_snapshot
                OR NEW.first_weight_kg IS NOT OLD.first_weight_kg
                OR NEW.first_alibi_nr IS NOT OLD.first_alibi_nr
                OR NEW.first_is_manual IS NOT OLD.first_is_manual
                OR NEW.enter_datetime IS NOT OLD.enter_datetime
              BEGIN SELECT RAISE(ABORT, 'Ticket number, vehicle, operator and 1st weighing can never change.'); END",

            @"CREATE TRIGGER trg_tickets_2nd_locked BEFORE UPDATE ON weighing_tickets
              WHEN OLD.status = 'COMPLETED'
               AND (NEW.second_weight_kg    IS NOT OLD.second_weight_kg
                 OR NEW.second_alibi_nr     IS NOT OLD.second_alibi_nr
                 OR NEW.second_is_manual    IS NOT OLD.second_is_manual
                 OR NEW.exit_datetime       IS NOT OLD.exit_datetime
                 OR NEW.net_weight_kg       IS NOT OLD.net_weight_kg
                 OR NEW.weighing_fee_cents  IS NOT OLD.weighing_fee_cents
                 OR NEW.transaction_type    IS NOT OLD.transaction_type)
              BEGIN SELECT RAISE(ABORT, 'The 2nd weighing of a completed ticket can never change.'); END",

            @"CREATE TRIGGER trg_tickets_void_needs_reason BEFORE UPDATE ON weighing_tickets
              WHEN NEW.status = 'VOIDED' AND (NEW.explanation IS NULL OR trim(NEW.explanation) = '')
              BEGIN SELECT RAISE(ABORT, 'A void reason is required.'); END",
        }),

        // Agent and Super-Admin accounts, and the operator of the 2nd weighing.
        // SQLite cannot change a CHECK constraint, so the users table is rebuilt (SqliteStore.Migrate switches foreign keys
        // off while this runs and verifies them afterwards).
        new(2, "agent + super-admin roles; operator of the 2nd weighing", new[]
        {
            @"CREATE TABLE users_new (
                id            INTEGER PRIMARY KEY AUTOINCREMENT,
                username      TEXT NOT NULL UNIQUE COLLATE NOCASE,
                full_name     TEXT NOT NULL,
                role          TEXT NOT NULL DEFAULT 'OPERATOR' CHECK (role IN ('AGENT','SUPERADMIN','ADMIN','OPERATOR')),
                password_hash TEXT NOT NULL,
                is_active     INTEGER NOT NULL DEFAULT 1 CHECK (is_active IN (0,1)),
                created_at    TEXT NOT NULL DEFAULT " + Now + ")",
            "INSERT INTO users_new (id, username, full_name, role, password_hash, is_active, created_at) SELECT id, username, full_name, role, password_hash, is_active, created_at FROM users",
            "DROP TABLE users",
            "ALTER TABLE users_new RENAME TO users",

            "ALTER TABLE weighing_tickets ADD COLUMN second_operator_id INTEGER REFERENCES users(id)",
            // tickets completed before this version: the one operator did both weighings
            "UPDATE weighing_tickets SET second_operator_id = operator_id WHERE status = 'COMPLETED'",
            "CREATE INDEX ix_tickets_second_operator ON weighing_tickets(second_operator_id)",

            @"CREATE TRIGGER trg_tickets_2nd_operator_locked BEFORE UPDATE ON weighing_tickets
              WHEN OLD.status = 'COMPLETED' AND NEW.second_operator_id IS NOT OLD.second_operator_id
              BEGIN SELECT RAISE(ABORT, 'The operator of the 2nd weighing can never change.'); END",
        }),

        // The weighing fee depends on the kind of truck; and what the administrators do is written to an activity log.
        new(3, "truck types with their own fees; activity log", new[]
        {
            "ALTER TABLE weighing_tickets ADD COLUMN truck_type TEXT CHECK (truck_type IS NULL OR truck_type IN ('ISUZU','ISUZU_FSR','CONTAINER','SINO_TRAILER','OTHER'))",

            // the fee of each truck type with an icon; "other" keeps using company_settings.weighing_fee_cents.
            // An updated installation starts with every type paying what the single fee used to be.
            @"CREATE TABLE truck_fees (
                truck_type TEXT PRIMARY KEY CHECK (truck_type IN ('ISUZU','ISUZU_FSR','CONTAINER','SINO_TRAILER')),
                fee_cents  INTEGER NOT NULL DEFAULT 0 CHECK (fee_cents >= 0),
                updated_at TEXT)",
            "INSERT INTO truck_fees (truck_type, fee_cents) SELECT 'ISUZU',        weighing_fee_cents FROM company_settings WHERE id = 1",
            "INSERT INTO truck_fees (truck_type, fee_cents) SELECT 'ISUZU_FSR',    weighing_fee_cents FROM company_settings WHERE id = 1",
            "INSERT INTO truck_fees (truck_type, fee_cents) SELECT 'CONTAINER',    weighing_fee_cents FROM company_settings WHERE id = 1",
            "INSERT INTO truck_fees (truck_type, fee_cents) SELECT 'SINO_TRAILER', weighing_fee_cents FROM company_settings WHERE id = 1",

            // the fee was charged for this truck type, so the type is as final as the fee (same rule as the 2nd weighing)
            @"CREATE TRIGGER trg_tickets_truck_type_locked BEFORE UPDATE ON weighing_tickets
              WHEN OLD.status = 'COMPLETED' AND NEW.truck_type IS NOT OLD.truck_type
              BEGIN SELECT RAISE(ABORT, 'The truck type of a completed ticket can never change.'); END",

            @"CREATE TABLE activity_log (
                id        INTEGER PRIMARY KEY AUTOINCREMENT,
                at        TEXT NOT NULL,
                user_id   INTEGER,
                username  TEXT NOT NULL,
                full_name TEXT NOT NULL,
                role      TEXT NOT NULL,
                action    TEXT NOT NULL,
                subject   TEXT,
                args      TEXT)",
            "CREATE INDEX ix_activity_at ON activity_log(at)",
            @"CREATE TRIGGER trg_activity_no_update BEFORE UPDATE ON activity_log
              BEGIN SELECT RAISE(ABORT, 'The activity log can never change.'); END",
            @"CREATE TRIGGER trg_activity_no_delete BEFORE DELETE ON activity_log
              BEGIN SELECT RAISE(ABORT, 'The activity log can never change.'); END",
        }),

        // Speed on years of tickets: "newest completed tickets" (a status plus the newest-first order) is answered from this one index
        // without sorting every completed ticket. It also serves every "status = ..." lookup the old single-column index served.
        new(4, "status + ticket number index", new[]
        {
            "DROP INDEX IF EXISTS ix_tickets_status",
            "CREATE INDEX ix_tickets_status_nr ON weighing_tickets(status, ticket_nr)"
        }),

        // The company's own logo, printed at the top of every receipt. Set in Master data > Company by the Super-Admin or the Agent.
        // Kept as base64 text (a JPEG, at most about 1 MB) so the row stays readable with any SQLite tool.
        new(5, "company logo on receipts", new[]
        {
            "ALTER TABLE company_settings ADD COLUMN logo_jpeg_b64 TEXT"
        })
    };

    public static int LatestVersion => Migrations[^1].Version;
}
