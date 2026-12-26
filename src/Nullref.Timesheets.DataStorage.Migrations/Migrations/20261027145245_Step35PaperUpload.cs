using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027145245_Step35PaperUpload")]
public partial class Step35PaperUpload : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "timesheet_document",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                timesheet_id = table.Column<Guid>(type: "uuid", nullable: false),
                file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "ci_collation"),
                content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                size_bytes = table.Column<int>(type: "integer", nullable: false),
                content = table.Column<byte[]>(type: "bytea", nullable: false),
                uploaded_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                extraction_status = table.Column<int>(type: "integer", nullable: false),
                extraction_message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                extraction_json = table.Column<string>(type: "text", nullable: true, collation: "ci_collation"),
                extracted_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_timesheet_document", x => x.id);
                table.ForeignKey(
                    name: "fk_timesheet_document_timesheet_timesheet_id",
                    column: x => x.timesheet_id,
                    principalTable: "timesheet",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_timesheet_document_timesheet_id",
            table: "timesheet_document",
            column: "timesheet_id");

        migrationBuilder.CreateIndex(
            name: "IX_TimesheetDocument_Id",
            table: "timesheet_document",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "timesheet_document");
    }
}
