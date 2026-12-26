using Nullref.Common.SwaggerGeneration;

namespace Nullref.Timesheets.WebsiteApi.Tests;

/// <summary>
/// Keeps <c>Nullref.Timesheets.Website/openapi.json</c> equal to what the running API publishes (standards.md §16).
/// In a Debug build a difference rewrites the file (then run <c>npm run generate:api</c> in the website and commit both);
/// in Release a difference fails the test, which is what CI runs.
/// </summary>
public class ApiSpecTest
{
    [Fact]
    public async Task OpenApiFileIsCurrent()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var file = Path.Combine(FindSourceRoot(), "Nullref.Timesheets.Website", "openapi.json");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        var result = await new JsonGenerator().Generate(new JsonGeneratorConfiguration
        {
            Client = client,
            SwaggerFile = file,
            SwaggerUrl = "/swagger/v1/swagger.json",
        });

        // A 500 from the swagger endpoint would be written to the file as if it were the contract.
        var text = await File.ReadAllTextAsync(file);
        Assert.Contains("\"openapi\"", text);
        Assert.Contains("/api/v1/timesheet", text);

#if !DEBUG
        Assert.False(result.WasOverwrite, "openapi.json is stale. Build Debug, run this test to regenerate it, regenerate the website client, and commit both.");
#else
        Assert.NotNull(result);
#endif
    }

    private static string FindSourceRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Nullref.Timesheets.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException("Nullref.Timesheets.slnx not found above the test output.");
    }
}
