using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PlacementImport.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PlacementImport.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

public class PlacementImportTests
{
    private const string Source = HirehubSettings.SourceName;

    private static SavePlacementModel Placement(Scenario s, string reference = "app-1", string? email = null, string facility = "fac-1", bool cancelled = false,
        LocalDate? start = null, LocalDate? end = null) => new()
        {
            Source = Source,
            Reference = reference,
            ClinicianEmail = email ?? s.Clinician.Email!,
            FacilityReference = facility,
            StartDate = start ?? new LocalDate(2026, 11, 2),
            EndDate = end ?? new LocalDate(2027, 1, 29),
            Title = "Locum RN",
            Cancelled = cancelled,
        };

    private static async Task<Scenario> Mapped()
    {
        var s = await Scenario.Create();
        s.Facility.ExternalSource = Source;
        s.Facility.ExternalReference = "fac-1";
        await s.Context.SaveChangesAsync();
        return s;
    }

    private static IPlacementImportService Importer(Scenario s) => s.Harness.Get<IPlacementImportService>();

    private static IPlacementChangeApplier Applier(Scenario s) => s.Harness.Get<IPlacementChangeApplier>();

    [Fact]
    public async Task Import_NewPlacement_CreatesADraftWithNoRatesAndTheStateDefaultRule()
    {
        // Arrange
        using var s = await Mapped();

        // Act
        var result = await Importer(s).Import(Placement(s));

        // Assert
        Assert.Equal(PlacementImportOutcomeConstants.Created, result.Outcome);
        var saved = await s.Context.Assignment.AsNoTracking().SingleAsync(x => x.Id == result.AssignmentId);
        Assert.Equal(AssignmentStatusConstants.Draft, saved.Status);
        Assert.Equal(OvertimeRuleConstants.Weekly40, saved.OvertimeRule);
        var history = await s.Context.AssignmentRuleChange.AsNoTracking().SingleAsync(x => x.AssignmentId == saved.Id);
        Assert.Equal(OvertimeRuleConstants.Unknown, history.FromRule);
        Assert.Equal(OvertimeRuleConstants.Weekly40, history.ToRule);
        Assert.Contains("Imported from HireHub", history.Reason);
        Assert.Equal(s.Clinician.Id, saved.ClinicianId);
        Assert.Equal(s.Facility.Id, saved.FacilityId);
        Assert.Equal(Source, saved.ExternalSource);
        Assert.Equal("app-1", saved.ExternalReference);
        Assert.Contains("Imported from HireHub", saved.Notes);
        Assert.False(await s.Context.RateCard.AnyAsync(x => x.AssignmentId == saved.Id));
    }

    [Fact]
    public async Task Import_TheSamePlacementTwice_CreatesOneAssignment()
    {
        // Arrange
        using var s = await Mapped();
        var before = await s.Context.Assignment.CountAsync();

        // Act
        await Importer(s).Import(Placement(s));
        var second = await Importer(s).Import(Placement(s));

        // Assert
        Assert.Equal(PlacementImportOutcomeConstants.Unchanged, second.Outcome);
        Assert.Equal(before + 1, await s.Context.Assignment.CountAsync());
    }

    [Fact]
    public async Task Import_MatchesTheClinicianEmailIgnoringCase()
    {
        // Arrange
        using var s = await Mapped();

        // Act
        var result = await Importer(s).Import(Placement(s, email: s.Clinician.Email!.ToUpperInvariant()));

        // Assert
        Assert.Equal(PlacementImportOutcomeConstants.Created, result.Outcome);
    }

    [Fact]
    public async Task Import_UnknownClinician_IsSkippedWithACodeAndWritesNothing()
    {
        // Arrange
        using var s = await Mapped();
        var before = await s.Context.Assignment.CountAsync();

        // Act
        var result = await Importer(s).Import(Placement(s, email: "nobody@example.com"));

        // Assert
        Assert.Equal(PlacementImportOutcomeConstants.Skipped, result.Outcome);
        Assert.Equal("clinician_unknown", result.Code);
        Assert.Null(result.AssignmentId);
        Assert.Equal(before, await s.Context.Assignment.CountAsync());
    }

    [Fact]
    public async Task Import_UnknownFacility_IsSkippedWithACode()
    {
        // Arrange
        using var s = await Mapped();

        // Act
        var result = await Importer(s).Import(Placement(s, facility: "no-such-facility"));

        // Assert
        Assert.Equal("facility_unknown", result.Code);
    }

    [Fact]
    public async Task Import_FacilityReferenceFromAnotherSource_DoesNotMatch()
    {
        // Arrange
        using var s = await Mapped();
        s.Facility.ExternalSource = "Recruiting";
        await s.Context.SaveChangesAsync();

        // Act
        var result = await Importer(s).Import(Placement(s));

        // Assert
        Assert.Equal("facility_unknown", result.Code);
    }

    [Fact]
    public async Task Import_CancelledBeforeEverImported_IsSkipped()
    {
        // Arrange
        using var s = await Mapped();

        // Act
        var result = await Importer(s).Import(Placement(s, cancelled: true));

        // Assert
        Assert.Equal("cancelled_before_import", result.Code);
    }

    [Fact]
    public async Task Import_EndBeforeStart_IsRejected()
    {
        // Arrange
        using var s = await Mapped();

        // Act and assert
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            Importer(s).Import(Placement(s, start: new LocalDate(2026, 12, 1), end: new LocalDate(2026, 11, 1))));
    }

    [Fact]
    public async Task Import_AnExtension_MovesTheEndDate()
    {
        // Arrange
        using var s = await Mapped();
        var created = await Importer(s).Import(Placement(s));

        // Act
        var result = await Importer(s).Import(Placement(s, end: new LocalDate(2027, 3, 26)));

        // Assert
        Assert.Equal(PlacementImportOutcomeConstants.Updated, result.Outcome);
        var saved = await s.Context.Assignment.AsNoTracking().SingleAsync(x => x.Id == created.AssignmentId);
        Assert.Equal(new DateOnly(2027, 3, 26), saved.EndDate);
        Assert.Equal(AssignmentStatusConstants.Draft, saved.Status);
    }

    [Fact]
    public async Task Import_Cancelled_CancelsAnImportedDraftWithoutTimesheets()
    {
        // Arrange
        using var s = await Mapped();
        var created = await Importer(s).Import(Placement(s));

        // Act
        var result = await Importer(s).Import(Placement(s, cancelled: true));

        // Assert
        Assert.Equal(PlacementImportOutcomeConstants.Updated, result.Outcome);
        var saved = await s.Context.Assignment.AsNoTracking().SingleAsync(x => x.Id == created.AssignmentId);
        Assert.Equal(AssignmentStatusConstants.Cancelled, saved.Status);

        // A repeat is a no-op, and later date changes do not reopen it.
        Assert.Equal(PlacementImportOutcomeConstants.Unchanged, (await Importer(s).Import(Placement(s, cancelled: true))).Outcome);
        Assert.Equal("assignment_closed", (await Importer(s).Import(Placement(s, end: new LocalDate(2027, 6, 1)))).Code);
    }

    [Fact]
    public async Task Import_Cancelled_LeavesAnAssignmentThatHasTimesheetsAlone()
    {
        // Arrange
        using var s = await Mapped();
        s.Assignment.ExternalSource = Source;
        s.Assignment.ExternalReference = "app-live";
        await s.Context.SaveChangesAsync();
        await s.FilledTimesheet();

        // Act
        var result = await Importer(s).Import(Placement(s, reference: "app-live", cancelled: true));

        // Assert
        Assert.Equal("has_timesheets", result.Code);
        var saved = await s.Context.Assignment.AsNoTracking().SingleAsync(x => x.Id == s.Assignment.Id);
        Assert.Equal(AssignmentStatusConstants.Active, saved.Status);
    }

    [Fact]
    public async Task Import_NewDatesThatStrandAnExistingTimesheet_AreSkipped()
    {
        // Arrange
        using var s = await Mapped();
        s.Assignment.ExternalSource = Source;
        s.Assignment.ExternalReference = "app-live";
        await s.Context.SaveChangesAsync();
        await s.FilledTimesheet(); // the week of Monday 2026-10-05

        // Act
        var stranded = await Importer(s).Import(Placement(s, reference: "app-live", start: new LocalDate(2026, 10, 12), end: new LocalDate(2026, 12, 31)));
        var fine = await Importer(s).Import(Placement(s, reference: "app-live", start: new LocalDate(2026, 9, 1), end: new LocalDate(2027, 2, 28)));

        // Assert
        Assert.Equal("timesheets_outside_dates", stranded.Code);
        Assert.Equal(PlacementImportOutcomeConstants.Updated, fine.Outcome);
    }

    [Fact]
    public async Task ApplyChange_ForAPlacementNeverImported_ReportsNotImported()
    {
        // Arrange
        using var s = await Mapped();

        // Act
        var result = await Applier(s).ApplyChange(Source, "never-seen", new LocalDate(2026, 11, 2), new LocalDate(2026, 12, 2), false);

        // Assert
        Assert.Equal("not_imported", result.Code);
        Assert.Equal(PlacementImportOutcomeConstants.Skipped, result.Outcome);
    }
}
