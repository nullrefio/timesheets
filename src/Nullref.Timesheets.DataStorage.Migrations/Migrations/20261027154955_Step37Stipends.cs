using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027154955_Step37Stipends")]
public partial class Step37Stipends : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "stipend_unit",
            table: "rate_line",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "non_taxable",
            table: "payroll_batch_line",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "gsa_per_diem",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                fiscal_year = table.Column<int>(type: "integer", nullable: false),
                state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, collation: "ci_collation"),
                locality = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                counties = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true, collation: "ci_collation"),
                meals_and_incidentals = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                lodging_jan = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                lodging_feb = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                lodging_mar = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                lodging_apr = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                lodging_may = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                lodging_jun = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                lodging_jul = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                lodging_aug = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                lodging_sep = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                lodging_oct = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                lodging_nov = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                lodging_dec = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                refreshed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_gsa_per_diem", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_gsa_per_diem_fiscal_year_state_locality",
            table: "gsa_per_diem",
            columns: new[] { "fiscal_year", "state", "locality" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_GsaPerDiem_Id",
            table: "gsa_per_diem",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "gsa_per_diem");

        migrationBuilder.DropColumn(
            name: "stipend_unit",
            table: "rate_line");

        migrationBuilder.DropColumn(
            name: "non_taxable",
            table: "payroll_batch_line");
    }
}
