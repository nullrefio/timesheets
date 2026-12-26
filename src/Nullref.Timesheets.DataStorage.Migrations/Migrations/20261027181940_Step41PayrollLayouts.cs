using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027181940_Step41PayrollLayouts")]
public partial class Step41PayrollLayouts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "payroll_file_number",
            table: "clinician",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.CreateTable(
            name: "payroll_code_map",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, collation: "ci_collation"),
                code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payroll_code_map", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "payroll_export_setting",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                company_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                batch_id_prefix = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                contractor_account = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                expense_account = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payroll_export_setting", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_payroll_code_map_key",
            table: "payroll_code_map",
            column: "key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PayrollCodeMap_Id",
            table: "payroll_code_map",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "IX_PayrollExportSetting_Id",
            table: "payroll_export_setting",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "payroll_code_map");

        migrationBuilder.DropTable(
            name: "payroll_export_setting");

        migrationBuilder.DropColumn(
            name: "payroll_file_number",
            table: "clinician");
    }
}
