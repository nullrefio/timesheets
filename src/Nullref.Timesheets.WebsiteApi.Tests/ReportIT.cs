using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Nullref.Timesheets.Domain.Types;
using Nullref.Timesheets.WebsiteApi.Controllers;

namespace Nullref.Timesheets.WebsiteApi.Tests;

public class ReportIT : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly string SummaryUrl = $"/api/v1/{ReportController.ControllerMainPath}/{ReportController.SummaryPath}";
    private readonly CustomWebApplicationFactory _factory;

    public ReportIT(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Summary_ReturnsTheRequestedWeeks_ToStaff()
    {
        var (client, _) = await _factory.CreateClientFor(UserRoleConstants.Admin);

        var response = await client.GetAsync($"{SummaryUrl}?weeks=6");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(6, body.GetProperty("weeks").GetArrayLength());
        Assert.Equal(5, body.GetProperty("statusTotals").GetArrayLength());
        Assert.Equal("Draft", body.GetProperty("statusTotals")[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task Summary_DefaultsToTwelveWeeks()
    {
        var (client, _) = await _factory.CreateClientFor(UserRoleConstants.Billing);

        var body = await (await client.GetAsync(SummaryUrl)).Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(12, body.GetProperty("weeks").GetArrayLength());
    }

    [Theory]
    [InlineData(UserRoleConstants.Clinician)]
    [InlineData(UserRoleConstants.Approver)]
    public async Task Summary_IsForbidden_ToRolesWithoutTimesheetView(UserRoleConstants role)
    {
        var (client, _) = await _factory.CreateClientFor(role);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(SummaryUrl)).StatusCode);
    }

    [Fact]
    public async Task Summary_NeedsSignIn()
    {
        using var anonymous = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(SummaryUrl)).StatusCode);
    }

    [Fact]
    public async Task Summary_RejectsAnOutOfRangeWeekCount()
    {
        var (client, _) = await _factory.CreateClientFor(UserRoleConstants.Admin);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"{SummaryUrl}?weeks=0")).StatusCode); // the bound query model fails validation before the service runs
    }
}
