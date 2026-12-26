using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.Timesheets.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261027183853_Step42InvoicePayments")]
public partial class Step42InvoicePayments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "cc_addresses",
            table: "notification_message",
            type: "character varying(1000)",
            maxLength: 1000,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.AddColumn<string>(
            name: "accounting_external_id",
            table: "invoice",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.AddColumn<decimal>(
            name: "paid_amount",
            table: "invoice",
            type: "numeric(12,2)",
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<string>(
            name: "payment_link_id",
            table: "invoice",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.AddColumn<string>(
            name: "payment_url",
            table: "invoice",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.AddColumn<int>(
            name: "reminder_stage",
            table: "invoice",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "sent_timestamp",
            table: "invoice",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "accounting_customer_id",
            table: "facility",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.AddColumn<bool>(
            name: "invoice_reminders",
            table: "facility",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "accounting_connection",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, collation: "ci_collation"),
                realm_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, collation: "ci_collation"),
                refresh_token = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_accounting_connection", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "facility_billing_contact",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false, collation: "ci_collation"),
                is_cc = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_facility_billing_contact", x => x.id);
                table.ForeignKey(
                    name: "fk_facility_billing_contact_facility_facility_id",
                    column: x => x.facility_id,
                    principalTable: "facility",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "invoice_payment",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                amount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                received_date = table.Column<DateOnly>(type: "date", nullable: false),
                method = table.Column<int>(type: "integer", nullable: false),
                source = table.Column<int>(type: "integer", nullable: false),
                reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                provider_payment_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                recorded_by_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                accounting_external_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_invoice_payment", x => x.id);
                table.ForeignKey(
                    name: "fk_invoice_payment_invoice_invoice_id",
                    column: x => x.invoice_id,
                    principalTable: "invoice",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_accounting_connection_provider",
            table: "accounting_connection",
            column: "provider",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AccountingConnection_Id",
            table: "accounting_connection",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_facility_billing_contact_facility_id",
            table: "facility_billing_contact",
            column: "facility_id");

        migrationBuilder.CreateIndex(
            name: "IX_FacilityBillingContact_Id",
            table: "facility_billing_contact",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_invoice_payment_invoice_id",
            table: "invoice_payment",
            column: "invoice_id");

        migrationBuilder.CreateIndex(
            name: "ix_invoice_payment_provider_payment_id",
            table: "invoice_payment",
            column: "provider_payment_id",
            unique: true,
            filter: "provider_payment_id IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InvoicePayment_Id",
            table: "invoice_payment",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "accounting_connection");

        migrationBuilder.DropTable(
            name: "facility_billing_contact");

        migrationBuilder.DropTable(
            name: "invoice_payment");

        migrationBuilder.DropColumn(
            name: "cc_addresses",
            table: "notification_message");

        migrationBuilder.DropColumn(
            name: "accounting_external_id",
            table: "invoice");

        migrationBuilder.DropColumn(
            name: "paid_amount",
            table: "invoice");

        migrationBuilder.DropColumn(
            name: "payment_link_id",
            table: "invoice");

        migrationBuilder.DropColumn(
            name: "payment_url",
            table: "invoice");

        migrationBuilder.DropColumn(
            name: "reminder_stage",
            table: "invoice");

        migrationBuilder.DropColumn(
            name: "sent_timestamp",
            table: "invoice");

        migrationBuilder.DropColumn(
            name: "accounting_customer_id",
            table: "facility");

        migrationBuilder.DropColumn(
            name: "invoice_reminders",
            table: "facility");
    }
}
