using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027142449_Step34Clock")]
public partial class Step34Clock : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "geofence_meters",
            table: "facility",
            type: "integer",
            nullable: false,
            defaultValue: 300);

        migrationBuilder.AddColumn<decimal>(
            name: "latitude",
            table: "facility",
            type: "numeric(9,6)",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "longitude",
            table: "facility",
            type: "numeric(9,6)",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "clock_punch",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                assignment_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                punch_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                latitude = table.Column<decimal>(type: "numeric(9,6)", nullable: true),
                longitude = table.Column<decimal>(type: "numeric(9,6)", nullable: true),
                accuracy_meters = table.Column<int>(type: "integer", nullable: true),
                location_status = table.Column<int>(type: "integer", nullable: false),
                distance_meters = table.Column<int>(type: "integer", nullable: true),
                shift_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clock_punch", x => x.id);
                table.ForeignKey(
                    name: "fk_clock_punch_assignment_assignment_id",
                    column: x => x.assignment_id,
                    principalTable: "assignment",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_clock_punch_assignment_id_punch_timestamp",
            table: "clock_punch",
            columns: new[] { "assignment_id", "punch_timestamp" });

        migrationBuilder.CreateIndex(
            name: "ix_clock_punch_shift_entry_id",
            table: "clock_punch",
            column: "shift_entry_id");

        migrationBuilder.CreateIndex(
            name: "IX_ClockPunch_Id",
            table: "clock_punch",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "clock_punch");

        migrationBuilder.DropColumn(
            name: "geofence_meters",
            table: "facility");

        migrationBuilder.DropColumn(
            name: "latitude",
            table: "facility");

        migrationBuilder.DropColumn(
            name: "longitude",
            table: "facility");
    }
}
