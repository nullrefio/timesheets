using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Nullref.Timesheets.DataStorage;
using Nullref.Timesheets.DataStorage.Entity;
using Nullref.Timesheets.Domain.Types;
using Nullref.Timesheets.WebsiteApi.Controllers;
using Nullref.Timesheets.WebsiteApi.Controllers.Timesheet;

namespace Nullref.Timesheets.WebsiteApi.Tests;

/// <summary>The whole path through the real host: record time, submit, approve, invoice, pay. Master data is seeded; everything else is HTTP.</summary>
public class WorkflowIT : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private readonly CustomWebApplicationFactory _factory;

    public WorkflowIT(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private static string Url(string main, string? path = null) => $"/api/v1/{main}" + (path is null ? "" : "/" + path);

    private static async Task<JsonElement> Read(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected} but got {(int)response.StatusCode}: {body}");
        return body.Length == 0 ? default : JsonDocument.Parse(body).RootElement;
    }

    private static Task<HttpResponseMessage> Post(HttpClient client, string url, object? body = null)
        => client.PostAsJsonAsync(url, body ?? new { }, Web);

    [Fact]
    public async Task RecordApproveInvoiceAndPay_ThroughTheApi()
    {
        // Arrange: people and master data
        var (clinician, clinicianUser) = await _factory.CreateClientFor(UserRoleConstants.Clinician);
        var (approver, approverUser) = await _factory.CreateClientFor(UserRoleConstants.Approver);
        var (billing, _) = await _factory.CreateClientFor(UserRoleConstants.Billing);
        var (payroll, _) = await _factory.CreateClientFor(UserRoleConstants.Payroll);
        var (otherApprover, otherApproverUser) = await _factory.CreateClientFor(UserRoleConstants.Approver);
        Guid assignmentId, facilityId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DataContext>();
            var facility = new Facility { Name = "Lakeside", TimeZoneId = "America/Chicago", State = "IL" };
            var elsewhere = new Facility { Name = "Elsewhere", TimeZoneId = "America/Chicago", State = "IL" };
            var person = new Clinician { AppUserId = clinicianUser.Id, FirstName = "Casey", LastName = "Nurse" };
            var assignment = new Assignment { ClinicianId = person.Id, FacilityId = facility.Id, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2026, 12, 31), Status = AssignmentStatusConstants.Active };
            var card = new RateCard { AssignmentId = assignment.Id, EffectiveFrom = new DateOnly(2026, 9, 1) };
            db.AddRange(facility, elsewhere, person, assignment, card,
                new RateLine { RateCardId = card.Id, RateType = RateTypeConstants.Regular, PayRate = 50m, BillRate = 65m },
                new FacilityApprover { FacilityId = facility.Id, AppUserId = approverUser.Id },
                new FacilityApprover { FacilityId = elsewhere.Id, AppUserId = otherApproverUser.Id });
            await db.SaveChangesAsync();
            assignmentId = assignment.Id;
            facilityId = facility.Id;
        }

        // Act + Assert: the clinician records a week
        var timesheet = await Read(await Post(clinician, Url(TimesheetController.ControllerMainPath), new { assignmentId, date = "2026-10-07" }), HttpStatusCode.OK); // opening a week is get-or-create
        var timesheetId = timesheet.GetProperty("timesheetId").GetGuid();
        Assert.Equal("2026-10-05", timesheet.GetProperty("weekStart").GetString());
        for (var day = 5; day <= 9; day++)
            await Read(await Post(clinician, Url(TimesheetEntryController.ControllerMainPath.Replace("{timesheetId:guid}", timesheetId.ToString())),
                new { start = $"2026-10-{day:D2}T08:00:00", end = $"2026-10-{day:D2}T16:00:00", unpaidBreakMinutes = 0, shiftType = "Regular" }), HttpStatusCode.Created);

        // a clinician cannot approve, and cannot see billing
        var approvalBase = TimesheetApprovalController.ControllerMainPath.Replace("{timesheetId:guid}", timesheetId.ToString());
        await Read(await Post(clinician, Url(TimesheetController.ControllerMainPath, $"{timesheetId}/{TimesheetController.SubmitPath}"), new { certified = true, fullName = "Clinician" }), HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(clinician, Url(approvalBase, TimesheetApprovalController.ApprovePath), new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clinician.GetAsync(Url(InvoiceController.ControllerMainPath))).StatusCode);

        // an approver of another facility cannot see or approve it
        Assert.Equal(HttpStatusCode.NotFound, (await otherApprover.GetAsync(Url(TimesheetController.ControllerMainPath, timesheetId.ToString()))).StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, (await Post(otherApprover, Url(approvalBase, TimesheetApprovalController.ApprovePath), new { })).StatusCode);

        // the facility's approver approves
        var approved = await Read(await Post(approver, Url(approvalBase, TimesheetApprovalController.ApprovePath), new { }), HttpStatusCode.OK);
        Assert.Equal("Approved", approved.GetProperty("status").GetString());

        // the approved week is locked
        Assert.NotEqual(HttpStatusCode.Created, (await Post(clinician, Url(TimesheetEntryController.ControllerMainPath.Replace("{timesheetId:guid}", timesheetId.ToString())),
            new { start = "2026-10-10T08:00:00", end = "2026-10-10T12:00:00", unpaidBreakMinutes = 0, shiftType = "Regular" })).StatusCode);

        // billing invoices it
        var draft = await Read(await Post(billing, Url(InvoiceController.ControllerMainPath), new { facilityId, periodStart = "2026-10-05", periodEnd = "2026-10-11" }), HttpStatusCode.Created);
        Assert.Equal(2600m, draft.GetProperty("total").GetDecimal());
        var invoiceId = draft.GetProperty("invoiceId").GetGuid();
        var issued = await Read(await Post(billing, Url(InvoiceController.ControllerMainPath, $"{invoiceId}/{InvoiceController.IssuePath}")), HttpStatusCode.OK);
        Assert.Equal("INV-2026-00001", issued.GetProperty("invoiceNumber").GetString());
        var pdf = await billing.GetAsync(Url(InvoiceController.ControllerMainPath, $"{invoiceId}/{InvoiceController.PdfPath}"));
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString((await pdf.Content.ReadAsByteArrayAsync()).Take(4).ToArray()));
        var payment = new { amount = 2600m, receivedDate = "2026-10-14", method = "Check", reference = "Check 4417" };
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(payroll, Url(InvoiceController.ControllerMainPath, $"{invoiceId}/{InvoiceController.PaymentPath}"), payment)).StatusCode);
        var partial = await Read(await Post(billing, Url(InvoiceController.ControllerMainPath, $"{invoiceId}/{InvoiceController.PaymentPath}"), new { amount = 1000m, receivedDate = "2026-10-14", method = "Ach", reference = "ACH 77" }), HttpStatusCode.Created);
        Assert.Equal("Issued", partial.GetProperty("status").GetString());
        Assert.Equal(1600m, partial.GetProperty("amountDue").GetDecimal());
        var paidInvoice = await Read(await Post(billing, Url(InvoiceController.ControllerMainPath, $"{invoiceId}/{InvoiceController.PaymentPath}"), new { amount = 1600m, receivedDate = "2026-10-14", method = "Check", reference = "Check 4417" }), HttpStatusCode.Created);
        Assert.Equal("Paid", paidInvoice.GetProperty("status").GetString());
        Assert.Equal(2, paidInvoice.GetProperty("payments").GetArrayLength());

        // payroll pays it
        var batch = await Read(await Post(payroll, Url(PayrollBatchController.ControllerMainPath), new { periodStart = "2026-10-05", periodEnd = "2026-10-11", payDate = "2026-10-23" }), HttpStatusCode.Created);
        Assert.Equal(2000m, batch.GetProperty("totalAmount").GetDecimal());
        var batchId = batch.GetProperty("payrollBatchId").GetGuid();
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(billing, Url(PayrollBatchController.ControllerMainPath, $"{batchId}/{PayrollBatchController.ExportPath}"))).StatusCode);
        var exported = await Read(await Post(payroll, Url(PayrollBatchController.ControllerMainPath, $"{batchId}/{PayrollBatchController.ExportPath}")), HttpStatusCode.OK);
        Assert.Equal("Exported", exported.GetProperty("status").GetString());
        var csv = await payroll.GetAsync(Url(PayrollBatchController.ControllerMainPath, $"{batchId}/{PayrollBatchController.CsvPath}"));
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, (await csv.Content.ReadAsByteArrayAsync()).Take(3).ToArray());

        // the layouts: listed, previewed, and a missing company code stops the ADP file with the reason
        var layouts = await Read(await payroll.GetAsync(Url(PayrollBatchController.ControllerMainPath, PayrollBatchController.LayoutPath)), HttpStatusCode.OK);
        Assert.Equal(3, layouts.GetArrayLength());
        var preview = await Read(await payroll.GetAsync(Url(PayrollBatchController.ControllerMainPath, $"{batchId}/{PayrollBatchController.PreviewPath}?layout=AdpWorkforceNow")), HttpStatusCode.OK);
        Assert.Equal("PR___EPI.csv", preview.GetProperty("fileName").GetString());
        Assert.NotEqual(0, preview.GetProperty("problems").GetArrayLength());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await payroll.GetAsync(Url(PayrollBatchController.ControllerMainPath, $"{batchId}/{PayrollBatchController.CsvPath}?layout=AdpWorkforceNow"))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await payroll.GetAsync(Url(PayrollBatchController.ControllerMainPath, $"{batchId}/{PayrollBatchController.PreviewPath}?layout=Paychex"))).StatusCode);
    }
}
