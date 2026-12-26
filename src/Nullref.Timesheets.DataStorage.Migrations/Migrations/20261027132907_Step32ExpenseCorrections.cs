using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027132907_Step32ExpenseCorrections")]
public partial class Step32ExpenseCorrections : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "amount",
            table: "expense",
            newName: "pay_amount");

        migrationBuilder.AddColumn<decimal>(
            name: "expense_markup_percent",
            table: "facility",
            type: "numeric(5,2)",
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<string>(
            name: "adjustment_reason",
            table: "expense",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.AddColumn<Guid>(
            name: "adjusts_expense_id",
            table: "expense",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "bill_amount",
            table: "expense",
            type: "numeric(12,2)",
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "bill_rate_per_mile",
            table: "expense",
            type: "numeric(8,5)",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "correction_status",
            table: "expense",
            type: "integer",
            nullable: false,
            defaultValue: 1); // CorrectionStatusConstants.NotApplicable: every existing expense is an ordinary one

        migrationBuilder.AddColumn<string>(
            name: "from_text",
            table: "expense",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.AddColumn<bool>(
            name: "is_void",
            table: "expense",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<decimal>(
            name: "pay_rate_per_mile",
            table: "expense",
            type: "numeric(8,5)",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "to_text",
            table: "expense",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.AddColumn<Guid>(
            name: "expense_id",
            table: "approval_event",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "expense_policy",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                expense_type = table.Column<int>(type: "integer", nullable: false),
                max_per_item = table.Column<decimal>(type: "numeric(12,2)", nullable: true),
                max_per_day = table.Column<decimal>(type: "numeric(12,2)", nullable: true),
                receipt_required_over = table.Column<decimal>(type: "numeric(12,2)", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_expense_policy", x => x.id);
                table.ForeignKey(
                    name: "fk_expense_policy_facility_facility_id",
                    column: x => x.facility_id,
                    principalTable: "facility",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "mileage_rate",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                scope = table.Column<int>(type: "integer", nullable: false),
                facility_id = table.Column<Guid>(type: "uuid", nullable: true),
                assignment_id = table.Column<Guid>(type: "uuid", nullable: true),
                effective_from = table.Column<DateOnly>(type: "date", nullable: false),
                cents_per_mile = table.Column<decimal>(type: "numeric(8,3)", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_mileage_rate", x => x.id);
                table.ForeignKey(
                    name: "fk_mileage_rate_assignment_assignment_id",
                    column: x => x.assignment_id,
                    principalTable: "assignment",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_mileage_rate_facility_facility_id",
                    column: x => x.facility_id,
                    principalTable: "facility",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        // Data steps. amount became pay_amount above (a rename keeps every value); what the facility is billed starts as the same figure,
        // which is what an expense was billed at before (at cost, no markup).
        migrationBuilder.Sql("UPDATE expense SET bill_amount = pay_amount;");

        // The IRS standard business mileage rate (PLAN.md N12), scope 1 = Default. Staff add a row when the rate changes.
        migrationBuilder.Sql("""
            INSERT INTO mileage_rate (id, scope, effective_from, cents_per_mile, created_timestamp, modified_timestamp)
            VALUES
                (gen_random_uuid(), 1, DATE '2024-01-01', 67.000, now(), now()),
                (gen_random_uuid(), 1, DATE '2025-01-01', 70.000, now(), now()),
                (gen_random_uuid(), 1, DATE '2026-01-01', 72.500, now(), now());
            """);

        migrationBuilder.CreateIndex(
            name: "ix_expense_adjusts_expense_id",
            table: "expense",
            column: "adjusts_expense_id");

        migrationBuilder.CreateIndex(
            name: "ix_expense_policy_facility_id",
            table: "expense_policy",
            column: "facility_id");

        migrationBuilder.CreateIndex(
            name: "ix_expense_policy_facility_id_expense_type",
            table: "expense_policy",
            columns: new[] { "facility_id", "expense_type" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ExpensePolicy_Id",
            table: "expense_policy",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_mileage_rate_assignment_id",
            table: "mileage_rate",
            column: "assignment_id");

        migrationBuilder.CreateIndex(
            name: "ix_mileage_rate_facility_id",
            table: "mileage_rate",
            column: "facility_id");

        migrationBuilder.CreateIndex(
            name: "IX_MileageRate_Id",
            table: "mileage_rate",
            column: "id");

        migrationBuilder.AddForeignKey(
            name: "fk_expense_expense_adjusts_expense_id",
            table: "expense",
            column: "adjusts_expense_id",
            principalTable: "expense",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_expense_expense_adjusts_expense_id",
            table: "expense");

        migrationBuilder.DropTable(
            name: "expense_policy");

        migrationBuilder.DropTable(
            name: "mileage_rate");

        migrationBuilder.DropIndex(
            name: "ix_expense_adjusts_expense_id",
            table: "expense");

        migrationBuilder.DropColumn(
            name: "expense_markup_percent",
            table: "facility");

        migrationBuilder.DropColumn(
            name: "adjustment_reason",
            table: "expense");

        migrationBuilder.DropColumn(
            name: "adjusts_expense_id",
            table: "expense");

        migrationBuilder.DropColumn(
            name: "bill_amount",
            table: "expense");

        migrationBuilder.DropColumn(
            name: "bill_rate_per_mile",
            table: "expense");

        migrationBuilder.DropColumn(
            name: "correction_status",
            table: "expense");

        migrationBuilder.DropColumn(
            name: "from_text",
            table: "expense");

        migrationBuilder.DropColumn(
            name: "is_void",
            table: "expense");

        migrationBuilder.DropColumn(
            name: "pay_rate_per_mile",
            table: "expense");

        migrationBuilder.DropColumn(
            name: "to_text",
            table: "expense");

        migrationBuilder.DropColumn(
            name: "expense_id",
            table: "approval_event");

        migrationBuilder.RenameColumn(
            name: "pay_amount",
            table: "expense",
            newName: "amount");
    }
}
