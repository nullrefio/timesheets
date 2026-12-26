using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027200136_Step44AuditEvent")]
public partial class Step44AuditEvent : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "audit_event",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                occurred_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                actor_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                actor_role = table.Column<int>(type: "integer", nullable: true),
                ip_address = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true, collation: "ci_collation"),
                entity_kind = table.Column<int>(type: "integer", nullable: false),
                entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                assignment_id = table.Column<Guid>(type: "uuid", nullable: true),
                action = table.Column<int>(type: "integer", nullable: false),
                summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                changes_json = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_audit_event", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_audit_event_assignment_id",
            table: "audit_event",
            column: "assignment_id");

        migrationBuilder.CreateIndex(
            name: "ix_audit_event_entity_kind_entity_id",
            table: "audit_event",
            columns: new[] { "entity_kind", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_audit_event_occurred_timestamp",
            table: "audit_event",
            column: "occurred_timestamp");

        migrationBuilder.CreateIndex(
            name: "IX_AuditEvent_Id",
            table: "audit_event",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_event");
    }
}
