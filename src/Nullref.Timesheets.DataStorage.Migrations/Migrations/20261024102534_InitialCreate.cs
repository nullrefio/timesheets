using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261024102534_InitialCreate")]
public partial class InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:CollationDefinition:ci_collation", "en-u-ks-primary,en-u-ks-primary,icu,False");

        migrationBuilder.CreateTable(
            name: "app_user",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false, collation: "ci_collation"),
                password_hash = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false, collation: "ci_collation"),
                display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                role = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                last_login_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_app_user", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "facility",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                time_zone_id = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, collation: "ci_collation"),
                week_start_day = table.Column<int>(type: "integer", nullable: false),
                address_line1 = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                billing_contact_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                billing_contact_email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true, collation: "ci_collation"),
                payment_terms_days = table.Column<int>(type: "integer", nullable: false),
                external_source = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                external_reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_facility", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "invoice_number_counter",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                year = table.Column<int>(type: "integer", nullable: false),
                last_number = table.Column<int>(type: "integer", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_invoice_number_counter", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "payroll_batch",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                period_start = table.Column<DateOnly>(type: "date", nullable: false),
                period_end = table.Column<DateOnly>(type: "date", nullable: false),
                pay_date = table.Column<DateOnly>(type: "date", nullable: true),
                status = table.Column<int>(type: "integer", nullable: false),
                exported_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                export_file_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payroll_batch", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "clinician",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                app_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true, collation: "ci_collation"),
                phone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                npi = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                worker_type = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_app_user_app_user_id",
                    column: x => x.app_user_id,
                    principalTable: "app_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "facility_approver",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                app_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_facility_approver", x => x.id);
                table.ForeignKey(
                    name: "fk_facility_approver_app_user_app_user_id",
                    column: x => x.app_user_id,
                    principalTable: "app_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_facility_approver_facility_facility_id",
                    column: x => x.facility_id,
                    principalTable: "facility",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "holiday",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_holiday", x => x.id);
                table.ForeignKey(
                    name: "fk_holiday_facility_facility_id",
                    column: x => x.facility_id,
                    principalTable: "facility",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "invoice",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                invoice_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                invoice_year = table.Column<int>(type: "integer", nullable: true),
                period_start = table.Column<DateOnly>(type: "date", nullable: false),
                period_end = table.Column<DateOnly>(type: "date", nullable: false),
                issued_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                due_date = table.Column<DateOnly>(type: "date", nullable: true),
                paid_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                voided_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                void_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_invoice", x => x.id);
                table.ForeignKey(
                    name: "fk_invoice_facility_facility_id",
                    column: x => x.facility_id,
                    principalTable: "facility",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "payroll_batch_line",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                payroll_batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                timesheet_id = table.Column<Guid>(type: "uuid", nullable: true),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                assignment_id = table.Column<Guid>(type: "uuid", nullable: true),
                expense_id = table.Column<Guid>(type: "uuid", nullable: true),
                description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                rate_type = table.Column<int>(type: "integer", nullable: true),
                minutes = table.Column<int>(type: "integer", nullable: false),
                units = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                pay_rate = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                amount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payroll_batch_line", x => x.id);
                table.ForeignKey(
                    name: "fk_payroll_batch_line_payroll_batch_payroll_batch_id",
                    column: x => x.payroll_batch_id,
                    principalTable: "payroll_batch",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "assignment",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                start_date = table.Column<DateOnly>(type: "date", nullable: false),
                end_date = table.Column<DateOnly>(type: "date", nullable: false),
                overtime_rule = table.Column<int>(type: "integer", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                external_source = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                external_reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_assignment", x => x.id);
                table.ForeignKey(
                    name: "fk_assignment_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_assignment_facility_facility_id",
                    column: x => x.facility_id,
                    principalTable: "facility",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "invoice_line",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                timesheet_id = table.Column<Guid>(type: "uuid", nullable: true),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: true),
                assignment_id = table.Column<Guid>(type: "uuid", nullable: true),
                expense_id = table.Column<Guid>(type: "uuid", nullable: true),
                description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                rate_type = table.Column<int>(type: "integer", nullable: true),
                minutes = table.Column<int>(type: "integer", nullable: false),
                units = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                bill_rate = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                amount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_invoice_line", x => x.id);
                table.ForeignKey(
                    name: "fk_invoice_line_invoice_invoice_id",
                    column: x => x.invoice_id,
                    principalTable: "invoice",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "rate_card",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                assignment_id = table.Column<Guid>(type: "uuid", nullable: false),
                effective_from = table.Column<DateOnly>(type: "date", nullable: false),
                effective_to = table.Column<DateOnly>(type: "date", nullable: true),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_rate_card", x => x.id);
                table.ForeignKey(
                    name: "fk_rate_card_assignment_assignment_id",
                    column: x => x.assignment_id,
                    principalTable: "assignment",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "timesheet",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                assignment_id = table.Column<Guid>(type: "uuid", nullable: false),
                week_start = table.Column<DateOnly>(type: "date", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                submitted_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                approved_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                payroll_batch_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_timesheet", x => x.id);
                table.ForeignKey(
                    name: "fk_timesheet_assignment_assignment_id",
                    column: x => x.assignment_id,
                    principalTable: "assignment",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_timesheet_invoice_invoice_id",
                    column: x => x.invoice_id,
                    principalTable: "invoice",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_timesheet_payroll_batch_payroll_batch_id",
                    column: x => x.payroll_batch_id,
                    principalTable: "payroll_batch",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "rate_line",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                rate_card_id = table.Column<Guid>(type: "uuid", nullable: false),
                rate_type = table.Column<int>(type: "integer", nullable: false),
                pay_rate = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                bill_rate = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_rate_line", x => x.id);
                table.ForeignKey(
                    name: "fk_rate_line_rate_card_rate_card_id",
                    column: x => x.rate_card_id,
                    principalTable: "rate_card",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "approval_event",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                timesheet_id = table.Column<Guid>(type: "uuid", nullable: false),
                event_type = table.Column<int>(type: "integer", nullable: false),
                occurred_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                actor_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                via_approval_link = table.Column<bool>(type: "boolean", nullable: false),
                reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true, collation: "ci_collation"),
                shift_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_approval_event", x => x.id);
                table.ForeignKey(
                    name: "fk_approval_event_timesheet_timesheet_id",
                    column: x => x.timesheet_id,
                    principalTable: "timesheet",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "approval_link",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                timesheet_id = table.Column<Guid>(type: "uuid", nullable: false),
                approver_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                token_hash = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                expires_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                used_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_approval_link", x => x.id);
                table.ForeignKey(
                    name: "fk_approval_link_timesheet_timesheet_id",
                    column: x => x.timesheet_id,
                    principalTable: "timesheet",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "calculated_line",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                timesheet_id = table.Column<Guid>(type: "uuid", nullable: false),
                rate_type = table.Column<int>(type: "integer", nullable: false),
                minutes = table.Column<int>(type: "integer", nullable: false),
                units = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                pay_rate = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                bill_rate = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                pay_amount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                bill_amount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_calculated_line", x => x.id);
                table.ForeignKey(
                    name: "fk_calculated_line_timesheet_timesheet_id",
                    column: x => x.timesheet_id,
                    principalTable: "timesheet",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "expense",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                timesheet_id = table.Column<Guid>(type: "uuid", nullable: false),
                expense_type = table.Column<int>(type: "integer", nullable: false),
                expense_date = table.Column<DateOnly>(type: "date", nullable: false),
                description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                amount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                miles = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                is_billable = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_expense", x => x.id);
                table.ForeignKey(
                    name: "fk_expense_timesheet_timesheet_id",
                    column: x => x.timesheet_id,
                    principalTable: "timesheet",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "shift_entry",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                timesheet_id = table.Column<Guid>(type: "uuid", nullable: false),
                start_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                end_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                unpaid_break_minutes = table.Column<int>(type: "integer", nullable: false),
                shift_type = table.Column<int>(type: "integer", nullable: false),
                unit = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                adjusts_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_void = table.Column<bool>(type: "boolean", nullable: false),
                correction_status = table.Column<int>(type: "integer", nullable: false),
                adjustment_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_shift_entry", x => x.id);
                table.ForeignKey(
                    name: "fk_shift_entry_shift_entry_adjusts_entry_id",
                    column: x => x.adjusts_entry_id,
                    principalTable: "shift_entry",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_shift_entry_timesheet_timesheet_id",
                    column: x => x.timesheet_id,
                    principalTable: "timesheet",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "expense_receipt",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                expense_id = table.Column<Guid>(type: "uuid", nullable: false),
                file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "ci_collation"),
                content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                size_bytes = table.Column<int>(type: "integer", nullable: false),
                content = table.Column<byte[]>(type: "bytea", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_expense_receipt", x => x.id);
                table.ForeignKey(
                    name: "fk_expense_receipt_expense_expense_id",
                    column: x => x.expense_id,
                    principalTable: "expense",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_app_user_email",
            table: "app_user",
            column: "email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_app_user_is_active",
            table: "app_user",
            column: "is_active");

        migrationBuilder.CreateIndex(
            name: "IX_AppUser_Id",
            table: "app_user",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_approval_event_timesheet_id_occurred_timestamp",
            table: "approval_event",
            columns: new[] { "timesheet_id", "occurred_timestamp" });

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalEvent_Id",
            table: "approval_event",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_approval_link_approver_user_id",
            table: "approval_link",
            column: "approver_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_approval_link_timesheet_id",
            table: "approval_link",
            column: "timesheet_id");

        migrationBuilder.CreateIndex(
            name: "ix_approval_link_token_hash",
            table: "approval_link",
            column: "token_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalLink_Id",
            table: "approval_link",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_assignment_clinician_id_start_date",
            table: "assignment",
            columns: new[] { "clinician_id", "start_date" });

        migrationBuilder.CreateIndex(
            name: "ix_assignment_external_source_external_reference",
            table: "assignment",
            columns: new[] { "external_source", "external_reference" });

        migrationBuilder.CreateIndex(
            name: "ix_assignment_facility_id_start_date",
            table: "assignment",
            columns: new[] { "facility_id", "start_date" });

        migrationBuilder.CreateIndex(
            name: "IX_Assignment_Id",
            table: "assignment",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_assignment_status",
            table: "assignment",
            column: "status");

        migrationBuilder.CreateIndex(
            name: "ix_calculated_line_timesheet_id_rate_type",
            table: "calculated_line",
            columns: new[] { "timesheet_id", "rate_type" });

        migrationBuilder.CreateIndex(
            name: "IX_CalculatedLine_Id",
            table: "calculated_line",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_app_user_id",
            table: "clinician",
            column: "app_user_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Clinician_Id",
            table: "clinician",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_last_name",
            table: "clinician",
            column: "last_name");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_npi",
            table: "clinician",
            column: "npi");

        migrationBuilder.CreateIndex(
            name: "IX_Expense_Id",
            table: "expense",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_expense_timesheet_id",
            table: "expense",
            column: "timesheet_id");

        migrationBuilder.CreateIndex(
            name: "ix_expense_receipt_expense_id",
            table: "expense_receipt",
            column: "expense_id");

        migrationBuilder.CreateIndex(
            name: "IX_ExpenseReceipt_Id",
            table: "expense_receipt",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "IX_Facility_Id",
            table: "facility",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_facility_name",
            table: "facility",
            column: "name");

        migrationBuilder.CreateIndex(
            name: "ix_facility_approver_app_user_id",
            table: "facility_approver",
            column: "app_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_facility_approver_facility_id_app_user_id",
            table: "facility_approver",
            columns: new[] { "facility_id", "app_user_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FacilityApprover_Id",
            table: "facility_approver",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_holiday_facility_id_date",
            table: "holiday",
            columns: new[] { "facility_id", "date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Holiday_Id",
            table: "holiday",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_invoice_facility_id_status",
            table: "invoice",
            columns: new[] { "facility_id", "status" });

        migrationBuilder.CreateIndex(
            name: "IX_Invoice_Id",
            table: "invoice",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_invoice_invoice_number",
            table: "invoice",
            column: "invoice_number",
            unique: true,
            filter: "invoice_number IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_invoice_line_invoice_id_sort_order",
            table: "invoice_line",
            columns: new[] { "invoice_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "ix_invoice_line_timesheet_id",
            table: "invoice_line",
            column: "timesheet_id");

        migrationBuilder.CreateIndex(
            name: "IX_InvoiceLine_Id",
            table: "invoice_line",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_invoice_number_counter_year",
            table: "invoice_number_counter",
            column: "year",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_InvoiceNumberCounter_Id",
            table: "invoice_number_counter",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_payroll_batch_period_start_period_end",
            table: "payroll_batch",
            columns: new[] { "period_start", "period_end" });

        migrationBuilder.CreateIndex(
            name: "ix_payroll_batch_status",
            table: "payroll_batch",
            column: "status");

        migrationBuilder.CreateIndex(
            name: "IX_PayrollBatch_Id",
            table: "payroll_batch",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_payroll_batch_line_clinician_id",
            table: "payroll_batch_line",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_payroll_batch_line_payroll_batch_id_sort_order",
            table: "payroll_batch_line",
            columns: new[] { "payroll_batch_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "ix_payroll_batch_line_timesheet_id",
            table: "payroll_batch_line",
            column: "timesheet_id");

        migrationBuilder.CreateIndex(
            name: "IX_PayrollBatchLine_Id",
            table: "payroll_batch_line",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_rate_card_assignment_id_effective_from",
            table: "rate_card",
            columns: new[] { "assignment_id", "effective_from" });

        migrationBuilder.CreateIndex(
            name: "IX_RateCard_Id",
            table: "rate_card",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_rate_line_rate_card_id_rate_type",
            table: "rate_line",
            columns: new[] { "rate_card_id", "rate_type" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RateLine_Id",
            table: "rate_line",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_shift_entry_adjusts_entry_id",
            table: "shift_entry",
            column: "adjusts_entry_id");

        migrationBuilder.CreateIndex(
            name: "ix_shift_entry_timesheet_id",
            table: "shift_entry",
            column: "timesheet_id");

        migrationBuilder.CreateIndex(
            name: "ix_shift_entry_timesheet_id_start_timestamp",
            table: "shift_entry",
            columns: new[] { "timesheet_id", "start_timestamp" });

        migrationBuilder.CreateIndex(
            name: "IX_ShiftEntry_Id",
            table: "shift_entry",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_timesheet_assignment_id_week_start",
            table: "timesheet",
            columns: new[] { "assignment_id", "week_start" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Timesheet_Id",
            table: "timesheet",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_timesheet_invoice_id",
            table: "timesheet",
            column: "invoice_id");

        migrationBuilder.CreateIndex(
            name: "ix_timesheet_payroll_batch_id",
            table: "timesheet",
            column: "payroll_batch_id");

        migrationBuilder.CreateIndex(
            name: "ix_timesheet_week_start_status",
            table: "timesheet",
            columns: new[] { "week_start", "status" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "approval_event");

        migrationBuilder.DropTable(
            name: "approval_link");

        migrationBuilder.DropTable(
            name: "calculated_line");

        migrationBuilder.DropTable(
            name: "expense_receipt");

        migrationBuilder.DropTable(
            name: "facility_approver");

        migrationBuilder.DropTable(
            name: "holiday");

        migrationBuilder.DropTable(
            name: "invoice_line");

        migrationBuilder.DropTable(
            name: "invoice_number_counter");

        migrationBuilder.DropTable(
            name: "payroll_batch_line");

        migrationBuilder.DropTable(
            name: "rate_line");

        migrationBuilder.DropTable(
            name: "shift_entry");

        migrationBuilder.DropTable(
            name: "expense");

        migrationBuilder.DropTable(
            name: "rate_card");

        migrationBuilder.DropTable(
            name: "timesheet");

        migrationBuilder.DropTable(
            name: "assignment");

        migrationBuilder.DropTable(
            name: "invoice");

        migrationBuilder.DropTable(
            name: "payroll_batch");

        migrationBuilder.DropTable(
            name: "clinician");

        migrationBuilder.DropTable(
            name: "facility");

        migrationBuilder.DropTable(
            name: "app_user");
    }
}
