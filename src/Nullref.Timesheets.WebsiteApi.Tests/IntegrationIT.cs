using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nullref.Timesheets.DataStorage;
using Nullref.Timesheets.DataStorage.Entity;
using Nullref.Timesheets.Domain.Types;
using Nullref.Timesheets.Infrastructure;

namespace Nullref.Timesheets.WebsiteApi.Tests;

/// <summary>The system-to-system placement endpoint: off without a key, 401 with a wrong one, idempotent with the right one.</summary>
public class IntegrationIT
{
    private const string Url = "/api/v1/integration/placement";
    private static readonly string Key = new('k', 40);
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static CustomWebApplicationFactory WithKey(string? key = null)
        => new(new() { ["Integration:ApiKey"] = key ?? Key });

    private static object Body(string email, string facility = "fac-1", string endDate = "2027-01-29") => new
    {
        source = "HireHub",
        reference = "app-1",
        clinicianEmail = email,
        facilityReference = facility,
        startDate = "2026-11-02",
        endDate,
        title = "Locum RN",
        cancelled = false,
    };

    private static HttpRequestMessage Request(object body, string? key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Url) { Content = JsonContent.Create(body, options: Web) };
        if (key is not null) request.Headers.Add(IntegrationSettings.HeaderName, key);
        return request;
    }

    private static async Task<string> Seed(CustomWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var email = $"casey-{Guid.NewGuid():N}@example.com";
        db.Clinician.Add(new Clinician { FirstName = "Casey", LastName = "Nurse", Email = email });
        db.Facility.Add(new Facility { Name = "Lakeside", TimeZoneId = "America/Chicago", State = "IL", ExternalSource = "HireHub", ExternalReference = "fac-1" });
        await db.SaveChangesAsync();
        return email;
    }

    [Fact]
    public async Task Placement_WithNoKeyConfigured_DoesNotExist()
    {
        // Arrange
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        // Act
        var response = await client.SendAsync(Request(Body("a@example.com"), Key));

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Placement_WithAKeyShorterThan32Characters_IsTreatedAsOff()
    {
        // Arrange
        using var factory = WithKey("short");
        using var client = factory.CreateClient();

        // Act
        var response = await client.SendAsync(Request(Body("a@example.com"), "short"));

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-the-key")]
    public async Task Placement_WithAMissingOrWrongKey_Is401(string? supplied)
    {
        // Arrange
        using var factory = WithKey();
        using var client = factory.CreateClient();

        // Act
        var response = await client.SendAsync(Request(Body("a@example.com"), supplied));

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Placement_ForAnUnknownClinician_AnswersSkippedWithACode()
    {
        // Arrange
        using var factory = WithKey();
        using var client = factory.CreateClient();

        // Act
        var response = await client.SendAsync(Request(Body("nobody@example.com"), Key));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Skipped", json.GetProperty("outcome").GetString());
        Assert.Equal("clinician_unknown", json.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Placement_CreatesADraft_ThenAnExtensionUpdatesIt_AndARepeatChangesNothing()
    {
        // Arrange
        using var factory = WithKey();
        using var client = factory.CreateClient();
        var email = await Seed(factory);

        // Act
        var created = await client.SendAsync(Request(Body(email), Key));
        var extended = await client.SendAsync(Request(Body(email, endDate: "2027-03-26"), Key));
        var repeated = await client.SendAsync(Request(Body(email, endDate: "2027-03-26"), Key));

        // Assert
        async Task<string> Outcome(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("outcome").GetString()!;
        Assert.Equal("Created", await Outcome(created));
        Assert.Equal("Updated", await Outcome(extended));
        Assert.Equal("Unchanged", await Outcome(repeated));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var saved = await db.Assignment.AsNoTracking().SingleAsync();
        Assert.Equal(AssignmentStatusConstants.Draft, saved.Status);
        Assert.Equal(new DateOnly(2027, 3, 26), saved.EndDate);
    }

    [Fact]
    public async Task Placement_WithEndBeforeStart_IsAClientError_NotA500()
    {
        // Arrange
        using var factory = WithKey();
        using var client = factory.CreateClient();
        var email = await Seed(factory);

        // Act
        var response = await client.SendAsync(Request(Body(email, endDate: "2026-10-01"), Key));

        // Assert
        Assert.InRange((int)response.StatusCode, 400, 499);
    }
}
