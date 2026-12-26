using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027165901_Step39ApproverTools")]
public partial class Step39ApproverTools : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "is_backup",
            table: "facility_approver",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "sms_reply_approval",
            table: "facility",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "approver_delegation",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                from_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                to_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                facility_id = table.Column<Guid>(type: "uuid", nullable: true),
                start_date = table.Column<DateOnly>(type: "date", nullable: false),
                end_date = table.Column<DateOnly>(type: "date", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_approver_delegation", x => x.id);
                table.ForeignKey(
                    name: "fk_approver_delegation_app_user_from_user_id",
                    column: x => x.from_user_id,
                    principalTable: "app_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_approver_delegation_app_user_to_user_id",
                    column: x => x.to_user_id,
                    principalTable: "app_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_approver_delegation_facility_facility_id",
                    column: x => x.facility_id,
                    principalTable: "facility",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_approver_delegation_facility_id",
            table: "approver_delegation",
            column: "facility_id");

        migrationBuilder.CreateIndex(
            name: "ix_approver_delegation_from_user_id",
            table: "approver_delegation",
            column: "from_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_approver_delegation_to_user_id",
            table: "approver_delegation",
            column: "to_user_id");

        migrationBuilder.CreateIndex(
            name: "IX_ApproverDelegation_Id",
            table: "approver_delegation",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "approver_delegation");

        migrationBuilder.DropColumn(
            name: "is_backup",
            table: "facility_approver");

        migrationBuilder.DropColumn(
            name: "sms_reply_approval",
            table: "facility");
    }
}
