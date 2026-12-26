using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027161526_Step38Credentials")]
public partial class Step38Credentials : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "credential_gate",
            table: "facility",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.CreateTable(
            name: "credential_type",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                requires_state = table.Column<bool>(type: "boolean", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_credential_type", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "clinician_credential",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                credential_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                issued_date = table.Column<DateOnly>(type: "date", nullable: true),
                expires_date = table.Column<DateOnly>(type: "date", nullable: true),
                file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true, collation: "ci_collation"),
                content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                size_bytes = table.Column<int>(type: "integer", nullable: true),
                content = table.Column<byte[]>(type: "bytea", nullable: true),
                verified_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                verified_by_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                verified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                reminded_at = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_credential", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_credential_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_credential_credential_type_credential_type_id",
                    column: x => x.credential_type_id,
                    principalTable: "credential_type",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "credential_requirement",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                facility_id = table.Column<Guid>(type: "uuid", nullable: true),
                assignment_id = table.Column<Guid>(type: "uuid", nullable: true),
                credential_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_credential_requirement", x => x.id);
                table.ForeignKey(
                    name: "fk_credential_requirement_assignment_assignment_id",
                    column: x => x.assignment_id,
                    principalTable: "assignment",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_credential_requirement_credential_type_credential_type_id",
                    column: x => x.credential_type_id,
                    principalTable: "credential_type",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_credential_requirement_facility_facility_id",
                    column: x => x.facility_id,
                    principalTable: "facility",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_clinician_credential_clinician_id",
            table: "clinician_credential",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_credential_credential_type_id",
            table: "clinician_credential",
            column: "credential_type_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_credential_expires_date",
            table: "clinician_credential",
            column: "expires_date");

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianCredential_Id",
            table: "clinician_credential",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_credential_requirement_assignment_id",
            table: "credential_requirement",
            column: "assignment_id");

        migrationBuilder.CreateIndex(
            name: "ix_credential_requirement_assignment_id_credential_type_id",
            table: "credential_requirement",
            columns: new[] { "assignment_id", "credential_type_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_credential_requirement_credential_type_id",
            table: "credential_requirement",
            column: "credential_type_id");

        migrationBuilder.CreateIndex(
            name: "ix_credential_requirement_facility_id",
            table: "credential_requirement",
            column: "facility_id");

        migrationBuilder.CreateIndex(
            name: "ix_credential_requirement_facility_id_credential_type_id",
            table: "credential_requirement",
            columns: new[] { "facility_id", "credential_type_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CredentialRequirement_Id",
            table: "credential_requirement",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_credential_type_name",
            table: "credential_type",
            column: "name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CredentialType_Id",
            table: "credential_type",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "clinician_credential");

        migrationBuilder.DropTable(
            name: "credential_requirement");

        migrationBuilder.DropTable(
            name: "credential_type");

        migrationBuilder.DropColumn(
            name: "credential_gate",
            table: "facility");
    }
}
