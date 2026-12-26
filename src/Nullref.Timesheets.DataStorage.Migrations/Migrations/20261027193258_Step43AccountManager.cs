using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027193258_Step43AccountManager")]
public partial class Step43AccountManager : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "account_manager_user_id",
            table: "assignment",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_assignment_account_manager_user_id",
            table: "assignment",
            column: "account_manager_user_id");

        migrationBuilder.AddForeignKey(
            name: "fk_assignment_app_user_account_manager_user_id",
            table: "assignment",
            column: "account_manager_user_id",
            principalTable: "app_user",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_assignment_app_user_account_manager_user_id",
            table: "assignment");

        migrationBuilder.DropIndex(
            name: "ix_assignment_account_manager_user_id",
            table: "assignment");

        migrationBuilder.DropColumn(
            name: "account_manager_user_id",
            table: "assignment");
    }
}
