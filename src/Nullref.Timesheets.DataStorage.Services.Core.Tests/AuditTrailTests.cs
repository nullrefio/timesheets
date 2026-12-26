using System.Text;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.User.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.User.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>Step 44: the audit trail, the changes it records, and the invoice line drill-down.</summary>
public class AuditTrailTests
{
    private const string Address = "203.0.113.7";

    private static async Task<List<AuditEntryModel>> Trail(Scenario s, AppUser caller, AuditQueryModel? query = null)
    {
        s.Harness.SignInAs(caller);
        return (await s.Harness.Get<IAuditService>().List(query ?? new AuditQueryModel { PageSize = 100 })).Items;
    }

    private static SaveRateCardModel Card(decimal bill, string? name = "Winter") => new()
    {
        Name = name,
        EffectiveFrom = new LocalDate(2027, 1, 1),
        Lines = [new SaveRateLineModel { RateType = RateTypeConstants.Regular, PayRate = 55m, BillRate = bill }],
    };

    /// <summary>The scenario's card never ends; end it so a new card from 2027 does not overlap it.</summary>
    private static async Task EndTheCurrentCard(Scenario s)
    {
        var card = await s.Context.RateCard.SingleAsync(x => x.AssignmentId == s.Assignment.Id);
        card.EffectiveTo = new DateOnly(2026, 12, 31);
        await s.Context.SaveChangesAsync();
    }

    private static async Task<InvoiceModel> Invoiced(Scenario s)
    {
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);
        var invoices = s.Harness.Get<IInvoiceService>();
        var draft = await invoices.CreateDraft(new CreateInvoiceDraftModel { FacilityId = s.Facility.Id, PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6) });
        return await invoices.Issue(draft.InvoiceId, new IssueInvoiceModel());
    }

    // ---- what is recorded ----

    [Fact]
    public async Task ChangingARateCard_IsRecordedWithWhoFromWhereAndBeforeAndAfter()
    {
        using var s = await Scenario.Create();
        await EndTheCurrentCard(s);
        s.Harness.SignInAs(s.Admin);
        s.Harness.Get<UserContextModel>().IpAddress = Address;
        var cards = s.Harness.Get<IRateCardService>();
        var card = await cards.Create(s.Assignment.Id, Card(70m));

        await cards.Update(s.Assignment.Id, card.RateCardId, Card(72.5m));

        var entry = (await Trail(s, s.Admin, new AuditQueryModel { EntityKind = AuditEntityKindConstants.Assignment, EntityId = s.Assignment.Id, PageSize = 100 }))
            .Single(x => x.Action == "Rate card changed");
        Assert.Equal(AuditEntityKindConstants.RateCard, entry.EntityKind);
        Assert.Equal(card.RateCardId, entry.EntityId);
        Assert.Equal("Admin", entry.ActorName);
        Assert.Equal(UserRoleConstants.Admin, entry.ActorRole);
        Assert.Equal(Address, entry.IpAddress);
        var change = Assert.Single(entry.Changes);
        Assert.Equal("Regular bill rate", change.Field);
        Assert.Equal("70.00", change.Before);
        Assert.Equal("72.50", change.After);
    }

    [Fact]
    public async Task AddingAndDeletingARateCard_AreBothRecorded_AndASaveWithNothingChangedIsNot()
    {
        using var s = await Scenario.Create();
        await EndTheCurrentCard(s);
        s.Harness.SignInAs(s.Admin);
        var cards = s.Harness.Get<IRateCardService>();
        var card = await cards.Create(s.Assignment.Id, Card(70m));
        await cards.Update(s.Assignment.Id, card.RateCardId, Card(70m));
        await cards.Delete(s.Assignment.Id, card.RateCardId);

        var actions = (await Trail(s, s.Admin)).Select(x => x.Action).ToList();

        Assert.Contains("Rate card added", actions);
        Assert.Contains("Rate card deleted", actions);
        Assert.DoesNotContain("Rate card changed", actions);
        var deleted = (await Trail(s, s.Admin)).Single(x => x.Action == "Rate card deleted");
        Assert.Contains(deleted.Changes, x => x.Field == "Regular bill rate" && x.Before == "70.00" && x.After is null);
    }

    [Fact]
    public async Task ARefusedChange_LeavesNothingInTheTrail()
    {
        using var s = await Scenario.Create();
        await EndTheCurrentCard(s);
        s.Harness.SignInAs(s.Admin);
        var cards = s.Harness.Get<IRateCardService>();
        await cards.Create(s.Assignment.Id, Card(70m));

        await Assert.ThrowsAsync<RequestValidationException>(() => cards.Create(s.Assignment.Id, Card(80m, "Overlap")));

        Assert.Single(await Trail(s, s.Admin), x => x.Action == "Rate card added");
        Assert.Empty(s.Context.AuditEvent.Where(x => x.Summary.Contains("Overlap")));
    }

    [Fact]
    public async Task IssuingVoidingAndPayments_AreRecordedOnTheInvoice()
    {
        using var s = await Scenario.Create();
        var invoice = await Invoiced(s);
        var invoices = s.Harness.Get<IInvoiceService>();
        var paid = await invoices.RecordPayment(invoice.InvoiceId, new SaveInvoicePaymentModel { Amount = 100m, ReceivedDate = new LocalDate(2026, 10, 12), Method = InvoicePaymentMethodConstants.Check, Reference = "1042" });
        await invoices.DeletePayment(invoice.InvoiceId, paid.Payments.Single().InvoicePaymentId);
        await invoices.Void(invoice.InvoiceId, new VoidInvoiceModel { Reason = "Wrong facility." });

        var trail = await Trail(s, s.Billing, new AuditQueryModel { EntityKind = AuditEntityKindConstants.Invoice, EntityId = invoice.InvoiceId, PageSize = 100 });

        Assert.Equal(["Invoice issued", "Invoice voided", "Payment deleted", "Payment recorded"], trail.Select(x => x.Action).Order().ToList());
        Assert.Equal(AuditSourceConstants.Change, trail.Single(x => x.Action == "Payment recorded").Source);
        Assert.Contains("1042", trail.Single(x => x.Action == "Payment recorded").Summary);
        var issued = trail.Single(x => x.Action == "Invoice issued");
        Assert.Equal("Billing", issued.ActorName);
        Assert.Contains(issued.Changes, x => x.Field == "Invoice number" && x.After == invoice.InvoiceNumber);
        Assert.Contains(trail.Single(x => x.Action == "Invoice voided").Changes, x => x.Field == "Void reason" && x.After == "Wrong facility.");
    }

    [Fact]
    public async Task ExportingPayroll_IsRecorded()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Payroll);
        var payroll = s.Harness.Get<IPayrollBatchService>();
        var draft = await payroll.CreateDraft(new CreatePayrollBatchModel { PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6), PayDate = new LocalDate(2026, 10, 23) });
        await payroll.Export(draft.PayrollBatchId);

        s.Harness.SignInAs(s.Admin);
        var entry = Assert.Single(await Trail(s, s.Admin, new AuditQueryModel { EntityKind = AuditEntityKindConstants.PayrollBatch, PageSize = 100 }));

        Assert.Equal("Payroll exported", entry.Action);
        Assert.Equal("Payroll", entry.ActorName);
        Assert.Contains(entry.Changes, x => x.Field == "Status" && x.After == "Exported");
    }

    [Fact]
    public async Task AccountAdministration_IsRecorded_WithoutPasswordsAndWithTheRoleBeforeAndAfter()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);
        var users = s.Harness.Get<IUserService>();
        var created = await users.Create(new CreateUserModel { Email = "new.person@agency.test", DisplayName = "New Person", Role = UserRoleConstants.Viewer, Password = "A-long-passphrase-1!" });
        await users.Update(created.UserId, new UpdateUserModel { DisplayName = "New Person", Role = UserRoleConstants.Billing, IsActive = true, NewPassword = "Another-long-passphrase-2!" });
        await users.Unlock(created.UserId);

        var trail = await Trail(s, s.Admin, new AuditQueryModel { EntityKind = AuditEntityKindConstants.User, EntityId = created.UserId, PageSize = 100 });

        Assert.Equal(["Account security action", "User added", "User changed"], trail.Select(x => x.Action).Order().ToList());
        var changed = trail.Single(x => x.Action == "User changed");
        Assert.Contains(changed.Changes, x => x.Field == "Role" && x.Before == "Viewer" && x.After == "Billing");
        Assert.Contains(changed.Changes, x => x.Field == "Password" && x.After == "changed");
        Assert.DoesNotContain(trail.SelectMany(x => x.Changes), x => (x.After ?? string.Empty).Contains("passphrase") || (x.Before ?? string.Empty).Contains("passphrase"));
    }

    [Fact]
    public async Task EditingAnAssignment_IsRecorded_AndTheOvertimeRuleChangeShowsFromItsOwnHistory()
    {
        using var s = await Scenario.Create(OvertimeRuleConstants.Weekly40);
        s.Harness.SignInAs(s.Admin);
        var service = s.Harness.Get<IAssignmentService>();
        var model = new SaveAssignmentModel
        {
            ClinicianId = s.Clinician.Id, FacilityId = s.Facility.Id, StartDate = new LocalDate(2026, 9, 1), EndDate = new LocalDate(2027, 2, 28),
            OvertimeRule = OvertimeRuleConstants.AlaskaDaily, OvertimeRuleReason = "Moved to the Anchorage contract.", Status = AssignmentStatusConstants.Active, Title = "Locum RN",
        };
        await service.Update(s.Assignment.Id, model);

        var trail = await Trail(s, s.Admin, new AuditQueryModel { EntityKind = AuditEntityKindConstants.Assignment, EntityId = s.Assignment.Id, PageSize = 100 });

        var edit = trail.Single(x => x.Source == AuditSourceConstants.Change);
        Assert.Equal("Assignment changed", edit.Action);
        Assert.Contains(edit.Changes, x => x.Field == "End date" && x.Before == "2026-12-31" && x.After == "2027-02-28");
        Assert.DoesNotContain(edit.Changes, x => x.Field.Contains("rule", StringComparison.OrdinalIgnoreCase));
        var rule = trail.Single(x => x.Source == AuditSourceConstants.RuleChange);
        Assert.Contains("Moved to the Anchorage contract.", rule.Summary);
        Assert.Contains(rule.Changes, x => x.Field == "Overtime rule" && x.Before == "Weekly 40" && x.After == "Alaska daily");
    }

    [Fact]
    public async Task EditingAFacility_RecordsTheSettingsThatChanged()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);
        var facilities = s.Harness.Get<IFacilityService>();
        var current = await facilities.Get(s.Facility.Id);

        await facilities.Update(s.Facility.Id, new SaveFacilityModel
        {
            Name = "Lakeside Medical", TimeZoneId = current.TimeZoneId, WeekStartDay = current.WeekStartDay, State = current.State,
            PaymentTermsDays = current.PaymentTermsDays,
        });

        var entry = Assert.Single(await Trail(s, s.Admin), x => x.Action == "Facility changed");
        var change = Assert.Single(entry.Changes, x => x.Field == "Name");
        Assert.Equal("Lakeside", change.Before);
        Assert.Equal("Lakeside Medical", change.After);
        Assert.DoesNotContain(entry.Changes, x => x.Before == x.After);
    }

    // ---- the union ----

    [Fact]
    public async Task ATimesheetsTrail_HoldsItsApprovalEventsAndBothSignatures_WithTheAddressesTheyCameFrom()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.ClinicianUser);
        s.Harness.Get<UserContextModel>().IpAddress = Address;
        var timesheet = await s.FilledTimesheet(days: 2);
        await s.Submit(timesheet.TimesheetId);
        s.Harness.SignInAs(s.Approver);
        await s.Harness.Get<IApprovalService>().Approve(timesheet.TimesheetId, s.Approval);

        var trail = await Trail(s, s.Billing, new AuditQueryModel { EntityKind = AuditEntityKindConstants.Timesheet, EntityId = timesheet.TimesheetId, PageSize = 100 });

        Assert.Equal(2, trail.Count(x => x.Source == AuditSourceConstants.Attestation));
        Assert.Contains(trail, x => x.Source == AuditSourceConstants.Approval && x.Action == "Approved");
        Assert.Contains(trail, x => x.Source == AuditSourceConstants.Approval && x.Action == "Submitted");
        Assert.All(trail.Where(x => x.Source == AuditSourceConstants.Attestation), x => Assert.Equal(Address, x.IpAddress));
        Assert.Equal(trail.Select(x => x.OccurredUtc).OrderByDescending(x => x), trail.Select(x => x.OccurredUtc));
    }

    [Fact]
    public async Task Paging_VisitsEveryEntryOnce_AndTotalsAcrossTheSources()
    {
        using var s = await Scenario.Create();
        await EndTheCurrentCard(s);
        await Invoiced(s);
        s.Harness.SignInAs(s.Admin);
        var cards = s.Harness.Get<IRateCardService>();
        var card = await cards.Create(s.Assignment.Id, Card(70m));
        await cards.Update(s.Assignment.Id, card.RateCardId, Card(71m));
        var everything = await Trail(s, s.Admin);

        var seen = new List<string>();
        var total = 0;
        for (var page = 1; page <= 20; page++)
        {
            s.Harness.SignInAs(s.Admin);
            var result = await s.Harness.Get<IAuditService>().List(new AuditQueryModel { PageNumber = page, PageSize = 3 });
            total = result.TotalItems;
            if (result.Items.Count == 0) break;
            seen.AddRange(result.Items.Select(x => x.EntryId));
        }

        Assert.True(everything.Count > 3 * 2, $"{everything.Count} entries");
        Assert.Equal(everything.Count, total);
        Assert.Equal(everything.Select(x => x.EntryId), seen);
        Assert.Equal(seen.Count, seen.Distinct().Count());
    }

    [Fact]
    public async Task Filters_NarrowBySource_Dates_AndSearch()
    {
        using var s = await Scenario.Create();
        await EndTheCurrentCard(s);
        await Invoiced(s);
        s.Harness.SignInAs(s.Admin);
        var cards = s.Harness.Get<IRateCardService>();
        await cards.Create(s.Assignment.Id, Card(70m, "Winter special"));

        var changes = await Trail(s, s.Admin, new AuditQueryModel { Source = AuditSourceConstants.Change, PageSize = 100 });
        var search = await Trail(s, s.Admin, new AuditQueryModel { Search = "winter special", PageSize = 100 });
        var future = await Trail(s, s.Admin, new AuditQueryModel { From = new LocalDate(2027, 1, 1), PageSize = 100 });
        var today = await Trail(s, s.Admin, new AuditQueryModel { From = new LocalDate(2026, 10, 14), To = new LocalDate(2026, 10, 14), PageSize = 100 });

        Assert.All(changes, x => Assert.Equal(AuditSourceConstants.Change, x.Source));
        Assert.Equal(AuditSourceConstants.Change, Assert.Single(search).Source);
        Assert.Empty(future);
        Assert.NotEmpty(today);
    }

    [Fact]
    public async Task OnlyAdminBillingAndViewer_MayReadTheTrail()
    {
        using var s = await Scenario.Create();
        var viewer = new AppUser { Email = "viewer@example.com", DisplayName = "Viewer", Role = UserRoleConstants.Viewer, IsActive = true, PasswordHash = "unused" };
        var manager = new AppUser { Email = "manager@example.com", DisplayName = "Manager", Role = UserRoleConstants.AccountManager, IsActive = true, PasswordHash = "unused" };
        s.Context.AppUser.AddRange(viewer, manager);
        await s.Context.SaveChangesAsync();

        foreach (var allowed in new[] { s.Admin, s.Billing, viewer })
            Assert.NotNull(await Trail(s, allowed));
        foreach (var refused in new[] { s.Payroll, manager, s.Approver, s.ClinicianUser })
            await Assert.ThrowsAsync<ForbiddenException>(() => Trail(s, refused));

        s.Harness.SignOut();
        await Assert.ThrowsAsync<UnauthorizedException>(() => s.Harness.Get<IAuditService>().List(new AuditQueryModel()));
    }

    [Fact]
    public async Task AnIdWithoutAKind_IsRefused_AndSoIsAnEndBeforeTheStart()
    {
        using var s = await Scenario.Create();

        await Assert.ThrowsAsync<RequestValidationException>(() => Trail(s, s.Admin, new AuditQueryModel { EntityId = Guid.NewGuid() }));
        await Assert.ThrowsAsync<RequestValidationException>(() => Trail(s, s.Admin, new AuditQueryModel { From = new LocalDate(2026, 10, 2), To = new LocalDate(2026, 10, 1) }));
    }

    [Fact]
    public async Task Export_WritesTheFilteredTrailAsASafeCsv()
    {
        using var s = await Scenario.Create();
        await EndTheCurrentCard(s);
        s.Harness.SignInAs(s.Admin);
        await s.Harness.Get<IRateCardService>().Create(s.Assignment.Id, Card(70m, "=HYPERLINK(\"http://x\")"));

        var file = await s.Harness.Get<IAuditService>().Export(new AuditQueryModel { Source = AuditSourceConstants.Change });
        var text = Encoding.UTF8.GetString(file.Content).TrimStart('﻿');

        Assert.StartsWith("audit-trail-2026-10-14", file.FileName);
        Assert.False(file.Truncated);
        Assert.StartsWith("When (UTC),Who,Role,IP address,Source,Record,Record id,What,Details,Changes", text);
        Assert.Contains("Rate card added", text);
        Assert.Contains("Regular bill rate: (none) -> 70.00", text);
        Assert.DoesNotContain(",=", text);
    }

    // ---- the pieces ----

    [Fact]
    public void Diff_ListsOnlyTheFieldsThatDiffer_AndAFieldOnOneSideCountsAsAddedOrRemoved()
    {
        var before = new Dictionary<string, string?> { ["A"] = "1", ["B"] = "x", ["C"] = null };
        var after = new Dictionary<string, string?> { ["A"] = "1", ["B"] = "y", ["D"] = "new" };

        var changes = AuditChange.Diff(before, after);

        Assert.Equal(["B", "D"], changes.Select(x => x.Field).ToList());
        Assert.Equal(new AuditChange("D", null, "new"), changes[1]);
    }

    [Fact]
    public void Changes_AreStoredAsJson_AndLongValuesAreCutSoTheEntryAlwaysFits()
    {
        var many = Enumerable.Range(0, 100).Select(i => new AuditChange($"Field {i}", new string('x', 500), new string('y', 500))).ToList();
        using var s = Scenario.Create().GetAwaiter().GetResult();

        var row = AuditRecorder.Add(s.Context, s.Harness.Get<UserContextModel>(), Scenario_Now, null, AuditEntityKindConstants.User, Guid.NewGuid(), AuditActionConstants.UserChanged, "Long.", many);
        var parsed = AuditRecorder.Parse(row.ChangesJson);

        Assert.True(row.ChangesJson!.Length <= AuditEvent.MaxLengthValues.ChangesJson);
        Assert.NotEmpty(parsed);
        Assert.All(parsed, x => Assert.True(x.Before!.Length <= AuditRecorder.MaxValueLength));
        Assert.Equal("System", row.ActorName);
        Assert.Empty(AuditRecorder.Parse("not json"));
        Assert.Empty(AuditRecorder.Parse(null));
    }

    private static readonly DateTime Scenario_Now = ServiceHarness.Now;

    // ---- where did this come from ----

    [Fact]
    public async Task ALineSource_ShowsTheShifts_TheRateCard_TheApproverAndTheSignature()
    {
        using var s = await Scenario.Create(OvertimeRuleConstants.Weekly40);
        var invoice = await Invoiced(s);
        var line = invoice.Lines.First(x => x.Kind == InvoiceLineKindConstants.Time && x.RateType == RateTypeConstants.Regular);

        s.Harness.SignInAs(s.Billing);
        s.Harness.Get<UserContextModel>().IpAddress = Address;
        var source = await s.Harness.Get<IInvoiceService>().GetLineSource(invoice.InvoiceId, line.InvoiceLineId);

        Assert.Equal(5, source.Shifts.Count);
        Assert.Equal(40 * 60, source.Shifts.Sum(x => x.PaidMinutes));
        Assert.Equal("Casey Nurse", source.ClinicianName);
        Assert.Equal("Lakeside", source.FacilityName);
        Assert.Equal(Scenario.Monday, source.WeekStart);
        Assert.Equal("Standard", source.Rate!.RateCardName);
        Assert.Equal(65m, source.Rate.CardBillRate);
        Assert.Equal(OvertimeRuleConstants.Weekly40, source.OvertimeRule);
        Assert.Null(source.RuleApplied);
        Assert.Equal("Approver", source.Approval!.ApprovedByName);
        Assert.False(source.Approval.ApprovedViaLink);
        Assert.Equal(s.ClinicianUser.DisplayName, source.Approval.ClinicianSignedName);
    }

    [Fact]
    public async Task ALineSource_ForOvertime_SaysWhichRuleProducedIt()
    {
        using var s = await Scenario.Create(OvertimeRuleConstants.Weekly40);
        await s.ApprovedWeek(days: 6, hours: 8);
        s.Harness.SignInAs(s.Billing);
        var invoices = s.Harness.Get<IInvoiceService>();
        var draft = await invoices.CreateDraft(new CreateInvoiceDraftModel { FacilityId = s.Facility.Id, PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6) });
        var line = draft.Lines.Single(x => x.RateType == RateTypeConstants.Overtime);

        var source = await invoices.GetLineSource(draft.InvoiceId, line.InvoiceLineId);

        Assert.Contains("Weekly 40", source.RuleApplied);
        Assert.Contains("40", source.RuleApplied);
    }

    [Fact]
    public async Task ALineSource_IsScopedLikeTheInvoice_AndOnlyStaffWithTheAuditRightSeeTheApproversAddress()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.ClinicianUser);
        var timesheet = await s.FilledTimesheet(days: 2);
        await s.Submit(timesheet.TimesheetId);
        s.Harness.SignInAs(s.Approver);
        s.Harness.Get<UserContextModel>().IpAddress = Address;
        await s.Harness.Get<IApprovalService>().Approve(timesheet.TimesheetId, s.Approval);
        s.Harness.SignInAs(s.Billing);
        var invoices = s.Harness.Get<IInvoiceService>();
        var draft = await invoices.CreateDraft(new CreateInvoiceDraftModel { FacilityId = s.Facility.Id, PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6) });
        var issued = await invoices.Issue(draft.InvoiceId, new IssueInvoiceModel());
        var line = issued.Lines.First();

        var forBilling = await invoices.GetLineSource(issued.InvoiceId, line.InvoiceLineId);
        s.Harness.SignInAs(s.Approver);
        var forApprover = await invoices.GetLineSource(issued.InvoiceId, line.InvoiceLineId);
        s.Harness.SignInAs(s.OtherApprover);

        Assert.Equal(Address, forBilling.Approval!.ApproverIpAddress);
        Assert.Null(forApprover.Approval!.ApproverIpAddress);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => invoices.GetLineSource(issued.InvoiceId, line.InvoiceLineId));
        s.Harness.SignInAs(s.Billing);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => invoices.GetLineSource(issued.InvoiceId, Guid.NewGuid()));
    }
}
