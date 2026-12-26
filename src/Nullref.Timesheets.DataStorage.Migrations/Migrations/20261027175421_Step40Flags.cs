using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027175421_Step40Flags")]
public partial class Step40Flags : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "timesheet_flag",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                timesheet_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                severity = table.Column<int>(type: "integer", nullable: false),
                shift_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                expense_id = table.Column<Guid>(type: "uuid", nullable: true),
                fingerprint = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                acknowledged_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                acknowledged_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                acknowledged_by_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                acknowledgement_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_timesheet_flag", x => x.id);
                table.ForeignKey(
                    name: "fk_timesheet_flag_timesheet_timesheet_id",
                    column: x => x.timesheet_id,
                    principalTable: "timesheet",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_timesheet_flag_timesheet_id_fingerprint",
            table: "timesheet_flag",
            columns: new[] { "timesheet_id", "fingerprint" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TimesheetFlag_Id",
            table: "timesheet_flag",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "timesheet_flag");
    }
}
