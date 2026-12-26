using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027124634_Step31WeekGrid")]
public partial class Step31WeekGrid : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "default_break_minutes",
            table: "facility",
            type: "integer",
            nullable: false,
            defaultValue: 30);

        migrationBuilder.CreateTable(
            name: "shift_template",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                assignment_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, collation: "ci_collation"),
                start_minute = table.Column<int>(type: "integer", nullable: false),
                duration_minutes = table.Column<int>(type: "integer", nullable: false),
                unpaid_break_minutes = table.Column<int>(type: "integer", nullable: false),
                shift_type = table.Column<int>(type: "integer", nullable: false),
                unit = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_shift_template", x => x.id);
                table.ForeignKey(
                    name: "fk_shift_template_assignment_assignment_id",
                    column: x => x.assignment_id,
                    principalTable: "assignment",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_shift_template_assignment_id",
            table: "shift_template",
            column: "assignment_id");

        migrationBuilder.CreateIndex(
            name: "IX_ShiftTemplate_Id",
            table: "shift_template",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "shift_template");

        migrationBuilder.DropColumn(
            name: "default_break_minutes",
            table: "facility");
    }
}
