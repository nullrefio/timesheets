using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027121228_Steps28To30")]
public partial class Steps28To30 : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "bill_total",
            table: "timesheet",
            type: "numeric(12,2)",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "paid_minutes",
            table: "timesheet",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<decimal>(
            name: "total",
            table: "invoice",
            type: "numeric(12,2)",
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<string>(
            name: "short_code",
            table: "approval_link",
            type: "character varying(16)",
            maxLength: 16,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.AddColumn<int>(
            name: "failed_login_count",
            table: "app_user",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "locked_until_timestamp",
            table: "app_user",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "phone_e164",
            table: "app_user",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.AddColumn<string>(
            name: "security_stamp",
            table: "app_user",
            type: "character varying(40)",
            maxLength: 40,
            nullable: false,
            defaultValue: "",
            collation: "ci_collation");

        migrationBuilder.AddColumn<string>(
            name: "sms_consent_text",
            table: "app_user",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.AddColumn<DateTime>(
            name: "sms_opt_in_timestamp",
            table: "app_user",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "notification_message",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                queued_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                channel = table.Column<int>(type: "integer", nullable: false),
                recipient_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                recipient_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                recipient_address = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false, collation: "ci_collation"),
                subject = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false, collation: "ci_collation"),
                html_body = table.Column<string>(type: "text", nullable: true, collation: "ci_collation"),
                text_body = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                related_entity_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                related_entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                delivery_status = table.Column<int>(type: "integer", nullable: false),
                attempt_count = table.Column<int>(type: "integer", nullable: false),
                next_attempt_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                sent_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                provider_message_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                provider_status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                last_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                read_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notification_message", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "notification_preference",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                app_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                email_on = table.Column<bool>(type: "boolean", nullable: false),
                sms_on = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notification_preference", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "user_token",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                app_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                purpose = table.Column<int>(type: "integer", nullable: false),
                token_hash = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                short_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true, collation: "ci_collation"),
                issued_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                expires_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                used_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_user_token", x => x.id);
                table.ForeignKey(
                    name: "fk_user_token_app_user_app_user_id",
                    column: x => x.app_user_id,
                    principalTable: "app_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_timesheet_status_week_start",
            table: "timesheet",
            columns: new[] { "status", "week_start" });

        migrationBuilder.CreateIndex(
            name: "ix_invoice_facility_id_period_start",
            table: "invoice",
            columns: new[] { "facility_id", "period_start" });

        migrationBuilder.CreateIndex(
            name: "ix_invoice_status_issued_timestamp",
            table: "invoice",
            columns: new[] { "status", "issued_timestamp" });

        migrationBuilder.CreateIndex(
            name: "ix_approval_link_short_code",
            table: "approval_link",
            column: "short_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_notification_message_delivery_status_next_attempt_timestamp",
            table: "notification_message",
            columns: new[] { "delivery_status", "next_attempt_timestamp" });

        migrationBuilder.CreateIndex(
            name: "ix_notification_message_provider_message_id",
            table: "notification_message",
            column: "provider_message_id");

        migrationBuilder.CreateIndex(
            name: "ix_notification_message_queued_timestamp",
            table: "notification_message",
            column: "queued_timestamp");

        migrationBuilder.CreateIndex(
            name: "ix_notification_message_recipient_user_id",
            table: "notification_message",
            column: "recipient_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_notification_message_related_entity_type_related_entity_id",
            table: "notification_message",
            columns: new[] { "related_entity_type", "related_entity_id" });

        migrationBuilder.CreateIndex(
            name: "IX_NotificationMessage_Id",
            table: "notification_message",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_notification_preference_app_user_id_kind",
            table: "notification_preference",
            columns: new[] { "app_user_id", "kind" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NotificationPreference_Id",
            table: "notification_preference",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_user_token_app_user_id_purpose",
            table: "user_token",
            columns: new[] { "app_user_id", "purpose" });

        migrationBuilder.CreateIndex(
            name: "ix_user_token_short_code",
            table: "user_token",
            column: "short_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_user_token_token_hash",
            table: "user_token",
            column: "token_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserToken_Id",
            table: "user_token",
            column: "id");

        // ---- data backfills for existing rows (kept from the three steps this migration replaces) ----

        migrationBuilder.Sql(@"
        UPDATE app_user AS u
        SET phone_e164 = '+1' || n.digits
        FROM (
            SELECT c.app_user_id,
           CASE WHEN length(r.d) = 11 AND left(r.d, 1) = '1' THEN substr(r.d, 2) ELSE r.d END AS digits
            FROM clinician c
            CROSS JOIN LATERAL (SELECT regexp_replace(coalesce(c.phone, '') COLLATE ""C"", '\D', '', 'g') AS d) r
            WHERE c.app_user_id IS NOT NULL
        ) n
        WHERE u.id = n.app_user_id AND n.digits ~ '^[2-9][0-9]{2}[2-9][0-9]{6}$';
        ");

        migrationBuilder.Sql("UPDATE app_user SET security_stamp = md5(random()::text || id::text) WHERE security_stamp = '';");

        migrationBuilder.Sql(@"
        UPDATE timesheet t SET paid_minutes = COALESCE((
            SELECT SUM(FLOOR(EXTRACT(EPOCH FROM (e.end_timestamp - e.start_timestamp)) / 60)::int - e.unpaid_break_minutes)
            FROM shift_entry e
            WHERE e.timesheet_id = t.id
              AND NOT e.is_void
              AND e.correction_status IN (1, 3)
              AND NOT EXISTS (SELECT 1 FROM shift_entry a WHERE a.adjusts_entry_id = e.id AND a.correction_status = 3)), 0);
        UPDATE timesheet t SET bill_total = (SELECT SUM(l.bill_amount) FROM calculated_line l WHERE l.timesheet_id = t.id);
        UPDATE invoice i SET total = COALESCE((SELECT SUM(l.amount) FROM invoice_line l WHERE l.invoice_id = i.id), 0);
        ");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "notification_message");

        migrationBuilder.DropTable(
            name: "notification_preference");

        migrationBuilder.DropTable(
            name: "user_token");

        migrationBuilder.DropIndex(
            name: "ix_timesheet_status_week_start",
            table: "timesheet");

        migrationBuilder.DropIndex(
            name: "ix_invoice_facility_id_period_start",
            table: "invoice");

        migrationBuilder.DropIndex(
            name: "ix_invoice_status_issued_timestamp",
            table: "invoice");

        migrationBuilder.DropIndex(
            name: "ix_approval_link_short_code",
            table: "approval_link");

        migrationBuilder.DropColumn(
            name: "bill_total",
            table: "timesheet");

        migrationBuilder.DropColumn(
            name: "paid_minutes",
            table: "timesheet");

        migrationBuilder.DropColumn(
            name: "total",
            table: "invoice");

        migrationBuilder.DropColumn(
            name: "short_code",
            table: "approval_link");

        migrationBuilder.DropColumn(
            name: "failed_login_count",
            table: "app_user");

        migrationBuilder.DropColumn(
            name: "locked_until_timestamp",
            table: "app_user");

        migrationBuilder.DropColumn(
            name: "phone_e164",
            table: "app_user");

        migrationBuilder.DropColumn(
            name: "security_stamp",
            table: "app_user");

        migrationBuilder.DropColumn(
            name: "sms_consent_text",
            table: "app_user");

        migrationBuilder.DropColumn(
            name: "sms_opt_in_timestamp",
            table: "app_user");
    }
}
