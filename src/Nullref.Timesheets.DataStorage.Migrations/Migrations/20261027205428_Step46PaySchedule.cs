using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027205428_Step46PaySchedule")]
public partial class Step46PaySchedule : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateOnly>(
            name: "pay_anchor_date",
            table: "payroll_export_setting",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "pay_frequency",
            table: "payroll_export_setting",
            type: "integer",
            nullable: false,
            defaultValue: 0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "pay_anchor_date",
            table: "payroll_export_setting");

        migrationBuilder.DropColumn(
            name: "pay_frequency",
            table: "payroll_export_setting");
    }
}
