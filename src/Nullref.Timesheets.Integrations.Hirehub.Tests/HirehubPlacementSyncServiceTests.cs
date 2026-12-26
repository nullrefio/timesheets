using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PlacementImport.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PlacementImport.Services;
using Nullref.Timesheets.Integrations.Hirehub.Models;
using Nullref.Timesheets.Integrations.Hirehub.Services;

namespace Nullref.Timesheets.Integrations.Hirehub.Tests;

public class HirehubPlacementSyncServiceTests
{
    private static readonly DateTimeOffset Since = new(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);

    private static HirehubSettings On => new() { Enabled = true, BaseUrl = "https://hub.example.test", ApiToken = "hh_x" };

    private static HirehubPlacement Item(string id, string status = "Active", int endDay = 29) => new()
    {
        ApplicationExternalId = id,
        Status = status,
        StartDate = new DateOnly(2026, 11, 2),
        EndDate = new DateOnly(2027, 1, endDay),
    };

    private static PlacementImportResultModel Outcome(PlacementImportOutcomeConstants outcome, string? code = null)
    {
        var model = new PlacementImportResultModel();
        typeof(PlacementImportResultModel).GetProperty(nameof(PlacementImportResultModel.Outcome))!.SetValue(model, outcome);
        typeof(PlacementImportResultModel).GetProperty(nameof(PlacementImportResultModel.Code))!.SetValue(model, code);
        return model;
    }

    private static HirehubPlacementSyncService Build(HirehubSettings settings, Mock<IHirehubPlacementClient> client, Mock<IPlacementChangeApplier> importer)
        => new(client.Object, importer.Object, settings, NullLogger<HirehubPlacementSyncService>.Instance);

    [Fact]
    public async Task Sync_NotConfigured_DoesNothingAndNeverCallsHireHub()
    {
        // Arrange
        var client = new Mock<IHirehubPlacementClient>(MockBehavior.Strict);
        var importer = new Mock<IPlacementChangeApplier>(MockBehavior.Strict);

        // Act
        var result = await Build(new HirehubSettings(), client, importer).Sync(Since);

        // Assert
        Assert.True(result.NotConfigured);
        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task Sync_AppliesEachPlacement_UnderTheHireHubSource_AndCountsTheOutcomes()
    {
        // Arrange
        var client = new Mock<IHirehubPlacementClient>();
        client.Setup(x => x.GetChanges(Since, 1, default)).ReturnsAsync(new HirehubFeed
        {
            Items = [Item("moved", endDay: 26), Item("same"), Item("unknown"), Item("busy"), Item("gone", status: "Cancelled")],
        });
        var importer = new Mock<IPlacementChangeApplier>();
        importer.Setup(x => x.ApplyChange(HirehubSettings.SourceName, "moved", It.IsAny<LocalDate>(), new LocalDate(2027, 1, 26), false)).ReturnsAsync(Outcome(PlacementImportOutcomeConstants.Updated));
        importer.Setup(x => x.ApplyChange(HirehubSettings.SourceName, "same", It.IsAny<LocalDate>(), It.IsAny<LocalDate>(), false)).ReturnsAsync(Outcome(PlacementImportOutcomeConstants.Unchanged));
        importer.Setup(x => x.ApplyChange(HirehubSettings.SourceName, "unknown", It.IsAny<LocalDate>(), It.IsAny<LocalDate>(), false)).ReturnsAsync(Outcome(PlacementImportOutcomeConstants.Skipped, "not_imported"));
        importer.Setup(x => x.ApplyChange(HirehubSettings.SourceName, "busy", It.IsAny<LocalDate>(), It.IsAny<LocalDate>(), false)).ReturnsAsync(Outcome(PlacementImportOutcomeConstants.Skipped, "has_timesheets"));
        importer.Setup(x => x.ApplyChange(HirehubSettings.SourceName, "gone", It.IsAny<LocalDate>(), It.IsAny<LocalDate>(), true)).ReturnsAsync(Outcome(PlacementImportOutcomeConstants.Updated));

        // Act
        var result = await Build(On, client, importer).Sync(Since);

        // Assert
        Assert.True(result.Succeeded);
        Assert.Equal(5, result.Examined);
        Assert.Equal(2, result.Updated);
        Assert.Equal(1, result.Unchanged);
        Assert.Equal(1, result.NotImported);
        Assert.Equal(1, result.Skipped);
    }

    [Fact]
    public async Task Sync_FollowsPagesUntilHireHubSaysThereAreNoMore()
    {
        // Arrange
        var client = new Mock<IHirehubPlacementClient>();
        client.Setup(x => x.GetChanges(Since, 1, default)).ReturnsAsync(new HirehubFeed { Items = [Item("a")], HasMore = true });
        client.Setup(x => x.GetChanges(Since, 2, default)).ReturnsAsync(new HirehubFeed { Items = [Item("b")], HasMore = false });
        var importer = new Mock<IPlacementChangeApplier>();
        importer.Setup(x => x.ApplyChange(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<LocalDate>(), It.IsAny<LocalDate>(), It.IsAny<bool>())).ReturnsAsync(Outcome(PlacementImportOutcomeConstants.Unchanged));

        // Act
        var result = await Build(On, client, importer).Sync(Since);

        // Assert
        Assert.Equal(2, result.Examined);
        client.Verify(x => x.GetChanges(Since, 3, default), Times.Never);
    }

    [Fact]
    public async Task Sync_WhenHireHubFails_ReturnsTheErrorInsteadOfThrowing_AndKeepsTheCountSoFar()
    {
        // Arrange
        var client = new Mock<IHirehubPlacementClient>();
        client.Setup(x => x.GetChanges(Since, 1, default)).ReturnsAsync(new HirehubFeed { Items = [Item("a")], HasMore = true });
        client.Setup(x => x.GetChanges(Since, 2, default)).ThrowsAsync(new HttpRequestException("Response status code does not indicate success: 503 (Service Unavailable)."));
        var importer = new Mock<IPlacementChangeApplier>();
        importer.Setup(x => x.ApplyChange(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<LocalDate>(), It.IsAny<LocalDate>(), It.IsAny<bool>())).ReturnsAsync(Outcome(PlacementImportOutcomeConstants.Updated));

        // Act
        var result = await Build(On, client, importer).Sync(Since);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("503", result.Error);
        Assert.Equal(1, result.Updated);
    }
}
