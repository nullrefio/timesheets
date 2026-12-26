using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027135912_Step33Attestation")]
public partial class Step33Attestation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "approver_attestation",
            table: "facility",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "timesheet_attestation",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                timesheet_id = table.Column<Guid>(type: "uuid", nullable: false),
                role = table.Column<int>(type: "integer", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: true),
                typed_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                was_typed = table.Column<bool>(type: "boolean", nullable: false),
                statement_version = table.Column<int>(type: "integer", nullable: false),
                statement_text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                submission_number = table.Column<int>(type: "integer", nullable: false),
                attested_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ip_address = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true, collation: "ci_collation"),
                user_agent = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                via_approval_link = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_timesheet_attestation", x => x.id);
                table.ForeignKey(
                    name: "fk_timesheet_attestation_timesheet_timesheet_id",
                    column: x => x.timesheet_id,
                    principalTable: "timesheet",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_timesheet_attestation_timesheet_id",
            table: "timesheet_attestation",
            column: "timesheet_id");

        migrationBuilder.CreateIndex(
            name: "IX_TimesheetAttestation_Id",
            table: "timesheet_attestation",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "timesheet_attestation");

        migrationBuilder.DropColumn(
            name: "approver_attestation",
            table: "facility");
    }
}
