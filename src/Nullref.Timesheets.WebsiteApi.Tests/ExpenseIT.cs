using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Nullref.Timesheets.DataStorage;
using Nullref.Timesheets.DataStorage.Entity;
using Nullref.Timesheets.Domain.Types;
using Nullref.Timesheets.WebsiteApi.Controllers;
using Nullref.Timesheets.WebsiteApi.Controllers.Facility;
using Nullref.Timesheets.WebsiteApi.Controllers.Timesheet;

namespace Nullref.Timesheets.WebsiteApi.Tests;

/// <summary>Mileage pricing, expense rules, receipts and expense corrections through HTTP (Step 32).</summary>
public class ExpenseIT : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private readonly CustomWebApplicationFactory _factory;

    public ExpenseIT(CustomWebApplicationFactory factory)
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

    private static object Mileage(decimal miles) => new { expenseType = "Mileage", expenseDate = "2026-10-06", description = "Housing to facility", miles, fromText = "Housing", toText = "Lakeside", isBillable = true };

    [Fact]
    public async Task Mileage_IsPricedByTheServer_AndAnAmountFromTheClientIsRefused()
    {
        var (clinician, _, _, _, timesheetId, _) = await Setup();
        var url = Url(TimesheetExpenseController.ControllerMainPath, timesheetId);

        var created = await Read(await Post(clinician, url, Mileage(142m)), HttpStatusCode.Created);
        var refused = await Post(clinician, url, new { expenseType = "Mileage", expenseDate = "2026-10-06", description = "x", miles = 10, amount = 99, isBillable = false });

        Assert.Equal(102.95m, created.GetProperty("amount").GetDecimal());
        Assert.Equal(0.725m, created.GetProperty("ratePerMile").GetDecimal());
        Assert.Equal("Housing", created.GetProperty("fromText").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("Amount", await refused.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SubmitIsBlockedByAMissingReceipt_AndTheErrorNamesTheRow()
    {
        var (clinician, _, _, _, timesheetId, _) = await Setup();
        var created = await Read(await Post(clinician, Url(TimesheetExpenseController.ControllerMainPath, timesheetId),
            new { expenseType = "Lodging", expenseDate = "2026-10-06", description = "Hotel", amount = 118, isBillable = false }), HttpStatusCode.Created);
        var expenseId = created.GetProperty("expenseId").GetGuid();
        Assert.True(created.GetProperty("needsReceipt").GetBoolean());

        var blocked = await Post(clinician, $"/api/v1/timesheet/{timesheetId}/{TimesheetController.SubmitPath}", new { certified = true, fullName = "Clinician" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);
        var errors = (await blocked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty($"Expenses.{expenseId}", out _), errors.ToString());
    }

    [Fact]
    public async Task ACorrectionAfterInvoicing_RunsThroughHttp_AndComesBackAsACreditOrDebit()
    {
        var (clinician, approver, billing, _, timesheetId, facilityId) = await Setup();
        var expense = await Read(await Post(clinician, Url(TimesheetExpenseController.ControllerMainPath, timesheetId), Mileage(100m)), HttpStatusCode.Created);
        var expenseId = expense.GetProperty("expenseId").GetGuid();
        await Read(await Post(clinician, $"/api/v1/timesheet/{timesheetId}/{TimesheetController.SubmitPath}", new { certified = true, fullName = "Clinician" }), HttpStatusCode.OK);
        await Read(await Post(approver, Url(TimesheetApprovalController.ControllerMainPath, timesheetId, "/" + TimesheetApprovalController.ApprovePath), new { }), HttpStatusCode.OK);
        var draft = await Read(await Post(billing, "/api/v1/invoice", new { facilityId, periodStart = "2026-10-05", periodEnd = "2026-10-11" }), HttpStatusCode.Created);
        Assert.Equal(2600m + 72.50m, draft.GetProperty("total").GetDecimal());
        await Read(await Post(billing, $"/api/v1/invoice/{draft.GetProperty("invoiceId").GetGuid()}/{InvoiceController.IssuePath}"), HttpStatusCode.OK);

        var basePath = TimesheetExpenseCorrectionController.ControllerMainPath;
        var notYours = await Post(approver, Url(basePath, timesheetId, $"/{expenseId}"), new { });
        var requested = await Read(await Post(clinician, Url(basePath, timesheetId, $"/{expenseId}"), new
        {
            expenseType = "Mileage", expenseDate = "2026-10-06", description = "Housing to facility", miles = 150, isBillable = true, reason = "Forgot the trip back",
        }), HttpStatusCode.Created);
        var correctionId = requested.GetProperty("expenseId").GetGuid();
        Assert.Equal("Pending", requested.GetProperty("correctionStatus").GetString());
        Assert.NotEqual(HttpStatusCode.Created, notYours.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(clinician, Url(basePath, timesheetId, $"/{correctionId}/{TimesheetExpenseCorrectionController.ApprovePath}"))).StatusCode);

        await Read(await Post(approver, Url(basePath, timesheetId, $"/{correctionId}/{TimesheetExpenseCorrectionController.ApprovePath}")), HttpStatusCode.OK);

        var next = await Read(await Post(billing, "/api/v1/invoice", new { facilityId, periodStart = "2026-10-12", periodEnd = "2026-10-18" }), HttpStatusCode.Created);
        Assert.Equal(1, next.GetProperty("lines").GetArrayLength());
        Assert.Equal("Adjustment", next.GetProperty("lines")[0].GetProperty("kind").GetString());
        Assert.Equal(36.25m, next.GetProperty("total").GetDecimal()); // 150 mi x 0.725 = 108.75, less the 72.50 already billed

        var list = await Read(await clinician.GetAsync(Url(TimesheetExpenseController.ControllerMainPath, timesheetId)), HttpStatusCode.OK);
        Assert.Equal(2, list.GetArrayLength());
    }

    [Fact]
    public async Task MileageRatesAndFacilityRules_AreForStaffWhoManageThem()
    {
        var (clinician, _, _, admin, _, facilityId) = await Setup();
        var rules = $"/api/v1/{FacilityExpenseRuleController.ControllerMainPath.Replace("{facilityId:guid}", facilityId.ToString())}";

        Assert.Equal(HttpStatusCode.Forbidden, (await clinician.GetAsync($"/api/v1/{MileageRateController.ControllerMainPath}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clinician.GetAsync(rules)).StatusCode);

        var created = await Read(await Post(admin, $"/api/v1/{MileageRateController.ControllerMainPath}", new { scope = "Default", effectiveFrom = "2027-01-01", centsPerMile = 74.5 }), HttpStatusCode.Created);
        Assert.Equal(74.5m, created.GetProperty("centsPerMile").GetDecimal());
        var saved = await Read(await admin.PutAsJsonAsync(rules, new { expenseMarkupPercent = 5, policies = new[] { new { expenseType = "Lodging", maxPerItem = 150, maxPerDay = 200 } } }, Web), HttpStatusCode.OK);
        Assert.Equal(5m, saved.GetProperty("expenseMarkupPercent").GetDecimal());
        Assert.Equal(1, saved.GetProperty("policies").GetArrayLength());
        var bad = await admin.PutAsJsonAsync(rules, new { expenseMarkupPercent = 5, policies = new[] { new { expenseType = "Mileage" } } }, Web);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }
}
