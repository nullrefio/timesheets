using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Nullref.Timesheets.DataStorage;
using Nullref.Timesheets.DataStorage.Entity;
using Nullref.Timesheets.Domain.Types;
using Nullref.Timesheets.WebsiteApi.Controllers.Assignment;
using Nullref.Timesheets.WebsiteApi.Controllers.Timesheet;

namespace Nullref.Timesheets.WebsiteApi.Tests;

/// <summary>The week grid through HTTP: bulk save, copy last week and shift patterns, including who may call them.</summary>
public class WeekGridIT : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public WeekGridIT(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient Clinician, Guid AssignmentId)> Setup()
    {
        var (client, user) = await _factory.CreateClientFor(UserRoleConstants.Clinician);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var facility = new Facility { Name = "Lakeside", TimeZoneId = "America/Chicago", State = "IL" };
        var person = new Clinician { AppUserId = user.Id, FirstName = "Casey", LastName = "Nurse" };
        var assignment = new Assignment { ClinicianId = person.Id, FacilityId = facility.Id, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2026, 12, 31), Status = AssignmentStatusConstants.Active };
        db.AddRange(facility, person, assignment);
        await db.SaveChangesAsync();
        return (client, assignment.Id);
    }

    private static string Url(string template, Guid id, string tail = "") => $"/api/v1/{template.Replace("{timesheetId:guid}", id.ToString()).Replace("{assignmentId:guid}", id.ToString())}{tail}";

    private static async Task<Guid> OpenWeek(HttpClient client, Guid assignmentId, string date)
    {
        var response = await client.PostAsJsonAsync("/api/v1/timesheet", new { assignmentId, date });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("timesheetId").GetGuid();
    }

    [Fact]
    public async Task Bulk_SavesTheWeek_AndAnOverlapIs422WithTheRowNamed()
    {
        var (client, assignmentId) = await Setup();
        var timesheetId = await OpenWeek(client, assignmentId, "2026-10-07");
        var url = Url(TimesheetBulkController.ControllerMainPath, timesheetId, "/entries/bulk");

        var saved = await client.PostAsJsonAsync(url, new
        {
            add = new[]
            {
                new { start = "2026-10-05T08:00:00", end = "2026-10-05T16:00:00", unpaidBreakMinutes = 30, shiftType = "Regular" },
                new { start = "2026-10-06T08:00:00", end = "2026-10-06T16:00:00", unpaidBreakMinutes = 30, shiftType = "Regular" },
            },
        });
        var rejected = await client.PostAsJsonAsync(url, new
        {
            add = new[]
            {
                new { start = "2026-10-07T08:00:00", end = "2026-10-07T16:00:00", unpaidBreakMinutes = 0, shiftType = "Regular" },
                new { start = "2026-10-06T10:00:00", end = "2026-10-06T12:00:00", unpaidBreakMinutes = 0, shiftType = "Regular" },
            },
        });

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(2, (await saved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("added").GetArrayLength());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);
        var errors = (await rejected.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("Add[1].Start", out _), errors.ToString());
        var week = await (await client.GetAsync($"/api/v1/timesheet/{timesheetId}")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, week.GetProperty("entries").GetArrayLength());
        Assert.Equal(30, week.GetProperty("defaultBreakMinutes").GetInt32());
    }

    [Fact]
    public async Task CopyPrevious_CopiesLastWeek()
    {
        var (client, assignmentId) = await Setup();
        var last = await OpenWeek(client, assignmentId, "2026-10-07");
        await client.PostAsJsonAsync(Url(TimesheetBulkController.ControllerMainPath, last, "/entries/bulk"),
            new { add = new[] { new { start = "2026-10-05T08:00:00", end = "2026-10-05T16:00:00", unpaidBreakMinutes = 0, shiftType = "Regular" } } });
        var next = await OpenWeek(client, assignmentId, "2026-10-14");

        var response = await client.PostAsync(Url(TimesheetBulkController.ControllerMainPath, next, "/copy-previous"), null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, body.GetProperty("copied").GetArrayLength());
        Assert.Equal("2026-10-12T08:00:00", body.GetProperty("copied")[0].GetProperty("start").GetString());
    }

    [Fact]
    public async Task ShiftTemplates_ClinicianCreates_ApproverCanOnlyRead()
    {
        var (client, assignmentId) = await Setup();
        var (approver, _) = await _factory.CreateClientFor(UserRoleConstants.Approver);
        var url = Url(AssignmentShiftTemplateController.ControllerMainPath, assignmentId);

        var created = await client.PostAsJsonAsync(url, new { name = "Days 7a-7p", startMinute = 420, durationMinutes = 720, unpaidBreakMinutes = 30, shiftType = "Regular" });
        var forbidden = await approver.PostAsJsonAsync(url, new { name = "Nope", startMinute = 0, durationMinutes = 60, unpaidBreakMinutes = 0, shiftType = "Regular" });
        var invalid = await client.PostAsJsonAsync(url, new { name = "Bad", startMinute = 0, durationMinutes = 60, unpaidBreakMinutes = 90, shiftType = "Regular" });
        var list = await client.GetFromJsonAsync<JsonElement>(url);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(1, list.GetArrayLength());
        Assert.Equal("Days 7a-7p", list[0].GetProperty("name").GetString());
    }
}
