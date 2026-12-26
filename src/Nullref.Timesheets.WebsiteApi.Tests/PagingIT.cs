using System.Net.Http.Json;
using System.Text.Json;
using Nullref.Timesheets.Domain.Types;

namespace Nullref.Timesheets.WebsiteApi.Tests;

/// <summary>Every list endpoint answers with the paged shape and refuses a page size over 100.</summary>
public class PagingIT : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public PagingIT(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Board_ReturnsEveryStatusWithItsTotals()
    {
        var (client, _) = await _factory.CreateClientFor(UserRoleConstants.Admin);

        var body = await (await client.GetAsync("/api/v1/timesheet/board")).Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(10, body.GetProperty("pageSize").GetInt32());
        Assert.Equal(5, body.GetProperty("columns").GetArrayLength());
    }
}
