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

/// <summary>Signing on submit and approval, the signature list and the backup PDFs through HTTP (Step 33).</summary>
public class AttestationIT : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private readonly CustomWebApplicationFactory _factory;

    public AttestationIT(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private static string Url(string template, Guid timesheetId, string tail = "") => $"/api/v1/{template.Replace("{timesheetId:guid}", timesheetId.ToString())}{tail}";

    private static Task<HttpResponseMessage> Post(HttpClient client, string url, object? body = null) => client.PostAsJsonAsync(url, body ?? new { }, Web);

    private static async Task<JsonElement> Read(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected} but got {(int)response.StatusCode}: {body}");
        return body.Length == 0 ? default : JsonDocument.Parse(body).RootElement;
    }

    private async Task<(HttpClient Clinician, HttpClient Approver, HttpClient Billing, HttpClient Admin, Guid TimesheetId, Guid FacilityId)> Setup()
    {
        var (clinician, clinicianUser) = await _factory.CreateClientFor(UserRoleConstants.Clinician);
        var (approver, approverUser) = await _factory.CreateClientFor(UserRoleConstants.Approver);
        var (billing, _) = await _factory.CreateClientFor(UserRoleConstants.Billing);
        var (admin, _) = await _factory.CreateClientFor(UserRoleConstants.Admin);

        Guid assignmentId, facilityId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DataContext>();
            var facility = new Facility { Name = "Lakeside", TimeZoneId = "America/Chicago", State = "IL" };
            var person = new Clinician { AppUserId = clinicianUser.Id, FirstName = "Casey", LastName = "Nurse" };
            var assignment = new Assignment { ClinicianId = person.Id, FacilityId = facility.Id, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2026, 12, 31), Status = AssignmentStatusConstants.Active };
            var card = new RateCard { AssignmentId = assignment.Id, EffectiveFrom = new DateOnly(2026, 9, 1) };
            db.AddRange(facility, person, assignment, card,
                new RateLine { RateCardId = card.Id, RateType = RateTypeConstants.Regular, PayRate = 50m, BillRate = 65m },
                new FacilityApprover { FacilityId = facility.Id, AppUserId = approverUser.Id });
            await db.SaveChangesAsync();
            assignmentId = assignment.Id;
            facilityId = facility.Id;
        }

        var timesheet = await Read(await Post(clinician, "/api/v1/timesheet", new { assignmentId, date = "2026-10-07" }), HttpStatusCode.OK);
        var timesheetId = timesheet.GetProperty("timesheetId").GetGuid();
        for (var day = 5; day <= 9; day++)
            await Read(await Post(clinician, Url(TimesheetEntryController.ControllerMainPath, timesheetId), new { start = $"2026-10-{day:D2}T08:00:00", end = $"2026-10-{day:D2}T16:00:00", unpaidBreakMinutes = 0, shiftType = "Regular" }), HttpStatusCode.Created);

        return (clinician, approver, billing, admin, timesheetId, facilityId);
    }


    private static string SubmitUrl(Guid id) => $"/api/v1/{TimesheetController.ControllerMainPath}/{id}/{TimesheetController.SubmitPath}";

    [Fact]
    public async Task Submit_RefusesAWrongName_AndAnUntickedBox_ThenAcceptsTheRightOne()
    {
        var (clinician, _, _, _, id, _) = await Setup();

        var wrong = await Post(clinician, SubmitUrl(id), new { certified = true, fullName = "Somebody Else" });
        var unticked = await Post(clinician, SubmitUrl(id), new { certified = false, fullName = "Clinician" });
        await Read(await Post(clinician, SubmitUrl(id), new { certified = true, fullName = "  clinician " }), HttpStatusCode.OK);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.StatusCode);
        Assert.Contains("FullName", await wrong.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, unticked.StatusCode);
    }

    [Fact]
    public async Task TheSignatures_AreListedAfterApproval_AndTheBackupPdfDownloads()
    {
        var (clinician, approver, billing, _, id, facilityId) = await Setup();
        await Read(await Post(clinician, SubmitUrl(id), new { certified = true, fullName = "Clinician" }), HttpStatusCode.OK);
        await Read(await Post(approver, Url(TimesheetApprovalController.ControllerMainPath, id, "/" + TimesheetApprovalController.ApprovePath), new { fullName = "Approver" }), HttpStatusCode.OK);

        var list = await Read(await clinician.GetAsync(Url(TimesheetAttestationController.ControllerMainPath, id)), HttpStatusCode.OK);
        var pdf = await clinician.GetAsync($"/api/v1/{TimesheetController.ControllerMainPath}/{id}/{TimesheetController.PdfPath}");
        var draft = await Read(await Post(billing, "/api/v1/invoice", new { facilityId, periodStart = "2026-10-05", periodEnd = "2026-10-11" }), HttpStatusCode.Created);
        var invoiceId = draft.GetProperty("invoiceId").GetGuid();
        await Read(await Post(billing, $"/api/v1/invoice/{invoiceId}/issue"), HttpStatusCode.OK);
        var invoicePdf = await billing.GetAsync($"/api/v1/invoice/{invoiceId}/{InvoiceController.BackupPdfPath}");

        Assert.Equal(["Clinician", "Approver"], list.EnumerateArray().Select(x => x.GetProperty("role").GetString()).ToArray());
        Assert.Equal("I certify these hours and expenses are accurate.", list[0].GetProperty("statementText").GetString());
        Assert.True(list[1].GetProperty("wasTyped").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType!.MediaType);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString((await pdf.Content.ReadAsByteArrayAsync())[..4]));
        Assert.Equal(HttpStatusCode.OK, invoicePdf.StatusCode);
        Assert.Equal("application/pdf", invoicePdf.Content.Headers.ContentType!.MediaType);
    }
}
