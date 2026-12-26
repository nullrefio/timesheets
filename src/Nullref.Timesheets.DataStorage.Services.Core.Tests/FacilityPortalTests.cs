using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityPortal.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityPortal.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>The facility portal home (Step 47). The test clock is Wednesday 2026-10-14; the scenario's approver belongs to Lakeside only.</summary>
public class FacilityPortalTests
{
    private static Task<FacilityPortalModel> Portal(Scenario s, Guid? facility = null)
        => s.Harness.Get<IFacilityPortalService>().Get(new FacilityPortalQueryModel { FacilityId = facility });

    private static FacilityPortalListQueryModel Page(Guid? facility = null, int size = 25, int number = 1)
        => new() { FacilityId = facility, PageSize = size, PageNumber = number };

    private static IFacilityPortalService Service(Scenario s) => s.Harness.Get<IFacilityPortalService>();

    /// <summary>A submitted-and-approved week of five 8-hour days: the first two in the ICU, the rest in the ER.</summary>
    private static async Task<Guid> ApprovedWeekByUnit(Scenario s, LocalDate week)
    {
        s.Harness.SignInAs(s.ClinicianUser);
        var sheet = await s.Harness.Get<ITimesheetService>().Open(new OpenTimesheetModel { AssignmentId = s.Assignment.Id, Date = week });
        var entries = s.Harness.Get<IShiftEntryService>();
        for (var i = 0; i < 5; i++)
        {
            var start = week.PlusDays(i).At(new LocalTime(8, 0));
            await entries.Add(sheet.TimesheetId, new SaveShiftEntryModel { Start = start, End = start.PlusHours(8), ShiftType = ShiftTypeConstants.Regular, Unit = i < 2 ? "ICU" : "ER" });
        }

        await s.Submit(sheet.TimesheetId);
        s.Harness.SignInAs(s.Approver);
        await s.Harness.Get<Features.Approval.Services.IApprovalService>().Approve(sheet.TimesheetId, s.Approval);
        return sheet.TimesheetId;
    }

    [Fact]
    public async Task Spend_IsByWeekAndByUnit_AtTheBillRate()
    {
        using var s = await Scenario.Create();
        await ApprovedWeekByUnit(s, Scenario.Monday); // 40 h at 65 an hour: 2,600

        s.Harness.SignInAs(s.Approver);
        var portal = await Portal(s);
        var weeks = (await Service(s).ListWeeks(Page())).Items;
        var units = (await Service(s).ListUnits(Page())).Items;

        Assert.Equal(FacilityPortalService.WeeksShown, weeks.Count);
        Assert.Equal(Scenario.Monday, weeks.Single(x => x.Amount > 0).WeekStart);
        Assert.Equal(2600m, portal.TotalSpend);
        Assert.Equal(Scenario.Monday.PlusWeeks(1), weeks[^1].WeekStart); // the week of the fixed "today"
        Assert.Equal(["ER", "ICU"], units.Select(x => x.Unit));
        Assert.Equal([1560m, 1040m], units.Select(x => x.Amount));
        Assert.Equal(2600m, units.Sum(x => x.Amount));
        Assert.Equal([1440, 960], units.Select(x => x.Minutes));
    }

    [Fact]
    public async Task EveryGrid_IsPaged_WithTheTotalAndTheRequestedPage()
    {
        using var s = await Scenario.Create();
        await ApprovedWeekByUnit(s, Scenario.Monday);

        s.Harness.SignInAs(s.Approver);
        var first = await Service(s).ListWeeks(Page(size: 5));
        var third = await Service(s).ListWeeks(Page(size: 5, number: 3));
        var units = await Service(s).ListUnits(Page(size: 1));

        Assert.Equal(12, first.TotalItems);
        Assert.Equal(5, first.Items.Count);
        Assert.Equal(1, first.PageNumber);
        Assert.Equal(2, third.Items.Count);
        Assert.Equal(Scenario.Monday.PlusWeeks(1), third.Items[^1].WeekStart);
        Assert.Equal(2, units.TotalItems);
        Assert.Equal(["ER"], units.Items.Select(x => x.Unit));
    }

    [Fact]
    public async Task Invoices_AreSplitIntoOpenWithTheirBalance_AndRecentlyPaid()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);
        var invoices = s.Harness.Get<IInvoiceService>();
        var draft = await invoices.CreateDraft(new CreateInvoiceDraftModel { FacilityId = s.Facility.Id, PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6) });
        var issued = await invoices.Issue(draft.InvoiceId, new IssueInvoiceModel());
        await invoices.RecordPayment(issued.InvoiceId, InvoiceTests.Payment(600m));

        s.Harness.SignInAs(s.Approver);
        var portal = await Portal(s);
        var open = Assert.Single((await Service(s).ListOpenInvoices(Page())).Items);
        Assert.Equal(2000m, open.Balance);
        Assert.Equal(2600m, open.Total);
        Assert.Equal(2000m, portal.OpenBalance);
        Assert.Equal(1, portal.OpenInvoiceCount);
        Assert.Empty((await Service(s).ListPaidInvoices(Page())).Items);

        s.Harness.SignInAs(s.Billing);
        await invoices.RecordPayment(issued.InvoiceId, InvoiceTests.Payment(2000m));

        s.Harness.SignInAs(s.Approver);
        portal = await Portal(s);
        Assert.Empty((await Service(s).ListOpenInvoices(Page())).Items);
        Assert.Equal(0m, portal.OpenBalance);
        Assert.Equal(0, portal.OpenInvoiceCount);
        var paid = Assert.Single((await Service(s).ListPaidInvoices(Page())).Items);
        Assert.Equal(0m, paid.Balance);
        Assert.Equal(issued.InvoiceNumber, paid.InvoiceNumber);
    }

    [Fact]
    public async Task AnInvoiceNotYetIssued_IsNotShownToTheFacility()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);
        await s.Harness.Get<IInvoiceService>().CreateDraft(new CreateInvoiceDraftModel { FacilityId = s.Facility.Id, PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6) });

        s.Harness.SignInAs(s.Approver);
        Assert.Empty((await Service(s).ListOpenInvoices(Page())).Items);
        Assert.Empty((await Service(s).ListPaidInvoices(Page())).Items);
    }

    [Fact]
    public async Task Clinicians_ShowAStanding_ButNoDocumentsOrNumbers()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);
        var credentials = s.Harness.Get<ICredentialService>();
        var bls = (await credentials.CreateType(new SaveCredentialTypeModel { Name = "BLS" })).CredentialTypeId;
        await credentials.SaveFacilityRequirements(s.Facility.Id, new SaveCredentialRequirementsModel { CredentialTypeIds = [bls] });

        s.Harness.SignInAs(s.Approver);
        var missing = Assert.Single((await Service(s).ListClinicians(Page())).Items);
        Assert.Equal(FacilityCredentialStatusConstants.Attention, missing.CredentialStatus);
        Assert.Equal("BLS is not on file", missing.CredentialDetail);
        Assert.Equal("Casey Nurse", missing.ClinicianName);

        s.Harness.SignInAs(s.Admin);
        var held = await credentials.Add(s.Clinician.Id, new SaveCredentialModel { CredentialTypeId = bls, Number = "SECRET-123", IssuedDate = new LocalDate(2024, 1, 1), ExpiresDate = new LocalDate(2026, 10, 30) });
        s.Harness.SignInAs(s.Approver);
        var expiring = Assert.Single((await Service(s).ListClinicians(Page())).Items);
        Assert.Equal(FacilityCredentialStatusConstants.Expiring, expiring.CredentialStatus);
        Assert.Equal("BLS expires Oct 30, 2026", expiring.CredentialDetail);

        s.Harness.SignInAs(s.Admin);
        await credentials.Update(held.CredentialId, new SaveCredentialModel { CredentialTypeId = bls, Number = "SECRET-123", IssuedDate = new LocalDate(2024, 1, 1), ExpiresDate = new LocalDate(2028, 1, 1) });
        s.Harness.SignInAs(s.Approver);
        var valid = Assert.Single((await Service(s).ListClinicians(Page())).Items);
        Assert.Equal(FacilityCredentialStatusConstants.Valid, valid.CredentialStatus);
        Assert.Null(valid.CredentialDetail);

        var json = System.Text.Json.JsonSerializer.Serialize(await Portal(s));
        Assert.DoesNotContain("SECRET-123", json);
        Assert.DoesNotContain("payRate", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Approvals_CountTheSubmittedWeeks_AndHowLongTheOldestHasWaited()
    {
        using var s = await Scenario.Create();
        var sheet = await s.FilledTimesheet();
        await s.Submit(sheet.TimesheetId);

        s.Harness.SignInAs(s.Approver);
        var portal = await Portal(s);
        Assert.Equal(1, portal.AwaitingApproval);
        Assert.Equal(0, portal.OldestWaitingDays);
    }

    [Fact]
    public async Task AnApprover_SeesOnlyTheirFacilities_AndAnAdminSeesAll()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();

        s.Harness.SignInAs(s.Approver);
        var own = await Portal(s);
        Assert.Equal([s.Facility.Id], own.Facilities.Select(x => x.FacilityId));
        Assert.Equal(2600m, own.TotalSpend);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Portal(s, s.OtherFacility.Id));

        s.Harness.SignInAs(s.OtherApprover);
        var other = await Portal(s);
        Assert.Equal([s.OtherFacility.Id], other.Facilities.Select(x => x.FacilityId));
        Assert.Equal(0m, other.TotalSpend);
        Assert.Empty((await Service(s).ListClinicians(Page())).Items);

        s.Harness.SignInAs(s.Admin);
        var all = await Portal(s);
        Assert.Equal(2, all.Facilities.Count);
        Assert.Equal(2600m, (await Portal(s, s.Facility.Id)).TotalSpend);
        Assert.Equal(0m, (await Portal(s, s.OtherFacility.Id)).TotalSpend);
    }

    [Fact]
    public async Task StaffRolesAndClinicians_HaveNoPortal()
    {
        using var s = await Scenario.Create();
        foreach (var user in new[] { s.Billing, s.Payroll, s.ClinicianUser })
        {
            s.Harness.SignInAs(user);
            await Assert.ThrowsAsync<ForbiddenException>(() => Portal(s));
        }
    }
}
