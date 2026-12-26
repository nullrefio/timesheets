using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027152239_Step36OvertimeRules")]
public partial class Step36OvertimeRules : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateOnly>(
            name: "period_anchor_date",
            table: "assignment",
            type: "date",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "assignment_rule_change",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                assignment_id = table.Column<Guid>(type: "uuid", nullable: false),
                from_rule = table.Column<int>(type: "integer", nullable: false),
                to_rule = table.Column<int>(type: "integer", nullable: false),
                reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                changed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                changed_by_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                changed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_assignment_rule_change", x => x.id);
                table.ForeignKey(
                    name: "fk_assignment_rule_change_assignment_assignment_id",
                    column: x => x.assignment_id,
                    principalTable: "assignment",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "overtime_wage_setting",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                key = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, collation: "ci_collation"),
                effective_from = table.Column<DateOnly>(type: "date", nullable: false),
                amount = table.Column<decimal>(type: "numeric(8,2)", nullable: false),
                note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_overtime_wage_setting", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "state_overtime_default",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, collation: "ci_collation"),
                rule = table.Column<int>(type: "integer", nullable: false),
                note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_state_overtime_default", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_assignment_rule_change_assignment_id",
            table: "assignment_rule_change",
            column: "assignment_id");

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentRuleChange_Id",
            table: "assignment_rule_change",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_overtime_wage_setting_key_effective_from",
            table: "overtime_wage_setting",
            columns: new[] { "key", "effective_from" });

        migrationBuilder.CreateIndex(
            name: "IX_OvertimeWageSetting_Id",
            table: "overtime_wage_setting",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_state_overtime_default_state",
            table: "state_overtime_default",
            column: "state",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StateOvertimeDefault_Id",
            table: "state_overtime_default",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "assignment_rule_change");

        migrationBuilder.DropTable(
            name: "overtime_wage_setting");

        migrationBuilder.DropTable(
            name: "state_overtime_default");

        migrationBuilder.DropColumn(
            name: "period_anchor_date",
            table: "assignment");
    }
}
