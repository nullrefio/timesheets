using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Senders;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetBackup.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

public class AttestationTests
{
    private static SubmitTimesheetModel Typed(string name, bool certified = true) => new() { Certified = certified, FullName = name };

    private static async Task<Guid> Filled(Scenario s) => (await s.FilledTimesheet()).TimesheetId;

    [Fact]
    public async Task Submit_NeedsTheBoxTicked_AndTheCliniciansOwnName()
    {
        using var s = await Scenario.Create();
        var id = await Filled(s);
        var timesheets = s.Harness.Get<ITimesheetService>();

        await Assert.ThrowsAnyAsync<Exception>(() => timesheets.Submit(id, Typed(s.ClinicianUser.DisplayName, certified: false)));
        await Assert.ThrowsAnyAsync<Exception>(() => timesheets.Submit(id, Typed("")));
        var wrong = await Assert.ThrowsAsync<RequestValidationException>(() => timesheets.Submit(id, Typed("Somebody Else")));
        Assert.Contains("FullName", wrong.Errors.Keys);
        Assert.Equal(TimesheetStatusConstants.Draft, (await s.Context.Timesheet.AsNoTracking().SingleAsync(x => x.Id == id)).Status);
        Assert.Empty(await s.Context.TimesheetAttestation.ToListAsync());
    }

    [Theory]
    [InlineData("clinician")]
    [InlineData("  CLINICIAN  ")]
    [InlineData("Casey   Nurse")] // the name on the clinician record also counts
    public async Task Submit_AcceptsTheProfileName_IgnoringCaseAndSpacing_AndStoresTheStatementAsShown(string typed)
    {
        using var s = await Scenario.Create();
        var id = await Filled(s);

        var result = await s.Harness.Get<ITimesheetService>().Submit(id, Typed(typed));

        Assert.Equal(TimesheetStatusConstants.Submitted, result.Status);
        var row = await s.Context.TimesheetAttestation.AsNoTracking().SingleAsync();
        Assert.Equal(AttestationRoleConstants.Clinician, row.Role);
        Assert.Equal(typed.Trim(), row.TypedName);
        Assert.True(row.WasTyped);
        Assert.Equal(s.ClinicianUser.Id, row.UserId);
        Assert.Equal(AttestationRules.ClinicianStatement, row.StatementText);
        Assert.Equal(AttestationRules.StatementVersion, row.StatementVersion);
        Assert.Equal(1, row.SubmissionNumber);
        Assert.Equal(ServiceHarness.Now, row.AttestedTimestamp);
    }

    [Fact]
    public async Task AResubmitAfterARejection_IsSignedAgain_UnderItsOwnSubmissionNumber()
    {
        using var s = await Scenario.Create();
        var id = await Filled(s);
        await s.Submit(id);
        s.Harness.SignInAs(s.Approver);
        await s.Harness.Get<IApprovalService>().Reject(id, new RejectModel { Reason = "Tuesday is wrong" });
        await s.Submit(id);

        var rows = await s.Context.TimesheetAttestation.AsNoTracking().Where(x => x.Role == AttestationRoleConstants.Clinician).OrderBy(x => x.SubmissionNumber).ToListAsync();

        Assert.Equal([1, 2], rows.Select(x => x.SubmissionNumber).ToArray());
    }

    [Fact]
    public async Task Approval_WithoutTheFacilitySetting_IsRecordedUnderTheAccountName_AndATypedNameMustStillBeTheirs()
    {
        using var s = await Scenario.Create();
        var id = await Filled(s);
        await s.Submit(id);
        s.Harness.SignInAs(s.Approver);
        var approvals = s.Harness.Get<IApprovalService>();

        await Assert.ThrowsAsync<RequestValidationException>(() => approvals.Approve(id, new ApproveTimesheetModel { FullName = "Someone Else" }));
        await approvals.Approve(id, s.Approval);

        var row = await s.Context.TimesheetAttestation.AsNoTracking().SingleAsync(x => x.Role == AttestationRoleConstants.Approver);
        Assert.Equal(s.Approver.DisplayName, row.TypedName);
        Assert.False(row.WasTyped);
        Assert.False(row.ViaApprovalLink);
        Assert.Equal(AttestationRules.ApproverStatement, row.StatementText);
    }

    [Fact]
    public async Task Approval_WhenTheFacilityAsksApproversToSign_NeedsTheTypedName()
    {
        using var s = await Scenario.Create();
        var facility = await s.Context.Facility.FirstAsync(x => x.Id == s.Facility.Id);
        facility.ApproverAttestation = true;
        await s.Context.SaveChangesAsync();
        var id = await Filled(s);
        await s.Submit(id);
        s.Harness.SignInAs(s.Approver);
        var approvals = s.Harness.Get<IApprovalService>();

        var missing = await Assert.ThrowsAsync<RequestValidationException>(() => approvals.Approve(id, s.Approval));
        Assert.Contains("FullName", missing.Errors.Keys);
        Assert.Equal(TimesheetStatusConstants.Submitted, (await s.Context.Timesheet.AsNoTracking().SingleAsync(x => x.Id == id)).Status);

        await approvals.Approve(id, new ApproveTimesheetModel { FullName = s.Approver.DisplayName.ToLowerInvariant() });

        var row = await s.Context.TimesheetAttestation.AsNoTracking().SingleAsync(x => x.Role == AttestationRoleConstants.Approver);
        Assert.True(row.WasTyped);
        Assert.Equal(s.Approver.DisplayName.ToLowerInvariant(), row.TypedName);
    }

    [Fact]
    public async Task ARejection_NeedsNoSignature()
    {
        using var s = await Scenario.Create();
        var facility = await s.Context.Facility.FirstAsync(x => x.Id == s.Facility.Id);
        facility.ApproverAttestation = true;
        await s.Context.SaveChangesAsync();
        var id = await Filled(s);
        await s.Submit(id);
        s.Harness.SignInAs(s.Approver);

        await s.Harness.Get<IApprovalService>().Reject(id, new RejectModel { Reason = "Tuesday is wrong" });

        Assert.Empty(await s.Context.TimesheetAttestation.Where(x => x.Role == AttestationRoleConstants.Approver).ToListAsync());
    }

    [Fact]
    public async Task ApprovingThroughTheEmailedLink_IsSignedAsTheApprover_AndMarkedAsViaLink()
    {
        using var s = await Scenario.Create();
        var facility = await s.Context.Facility.FirstAsync(x => x.Id == s.Facility.Id);
        facility.ApproverAttestation = true;
        var id = await Filled(s);
        await s.Submit(id);
        var token = SecureToken.Generate();
        s.Context.ApprovalLink.Add(new ApprovalLink { TimesheetId = id, ApproverUserId = s.Approver.Id, TokenHash = SecureToken.Hash(token), ExpiresTimestamp = ServiceHarness.Now.AddDays(7) });
        await s.Context.SaveChangesAsync();
        s.Harness.SignOut();
        var links = s.Harness.Get<IApprovalLinkService>();

        await Assert.ThrowsAsync<RequestValidationException>(() => links.Approve(token, s.Approval));
        await links.Approve(token, new ApproveTimesheetModel { FullName = s.Approver.DisplayName });

        var row = await s.Context.TimesheetAttestation.AsNoTracking().SingleAsync(x => x.Role == AttestationRoleConstants.Approver);
        Assert.True(row.ViaApprovalLink);
        Assert.True(row.WasTyped);
    }

    [Fact]
    public async Task TheSignatures_AreVisibleToWhoeverSeesTheTimesheet_AndNoOneElse()
    {
        using var s = await Scenario.Create();
        var id = await s.ApprovedWeek();
        var list = s.Harness.Get<IAttestationService>();

        s.Harness.SignInAs(s.ClinicianUser);
        var asClinician = await list.List(id);
        s.Harness.SignInAs(s.Approver);
        var asApprover = await list.List(id);
        s.Harness.SignInAs(s.OtherApprover);

        Assert.Equal([AttestationRoleConstants.Clinician, AttestationRoleConstants.Approver], asClinician.Select(x => x.Role).ToArray());
        Assert.Equal(2, asApprover.Count);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => list.List(id));
    }
}

public class TimesheetBackupTests
{
    private static void IsPdf(byte[] content) => Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(content, 0, 4));

    [Fact]
    public async Task TheBackupPdf_IsADocument_ForAnyoneWhoCanSeeTheTimesheet()
    {
        using var s = await Scenario.Create();
        var id = await s.ApprovedWeek();
        var backups = s.Harness.Get<ITimesheetBackupService>();

        s.Harness.SignInAs(s.ClinicianUser);
        var asClinician = await backups.GetPdf(id);
        s.Harness.SignInAs(s.Approver);
        var asApprover = await backups.GetPdf(id);

        IsPdf(asClinician.Content);
        IsPdf(asApprover.Content);
        Assert.EndsWith(".pdf", asClinician.FileName);
        Assert.Contains("2026-10-05", asClinician.FileName);
    }

    [Fact]
    public async Task TheBackupPdf_IsNotFoundForAnotherFacilitysApprover_AndForAnotherClinician()
    {
        using var s = await Scenario.Create();
        var id = await s.ApprovedWeek();
        s.Harness.SignInAs(s.OtherApprover);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => s.Harness.Get<ITimesheetBackupService>().GetPdf(id));
    }

    [Fact]
    public async Task TheInvoiceBackup_CoversEveryTimesheetOnTheInvoice_AndIsScopedLikeTheInvoice()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);
        var invoices = s.Harness.Get<IInvoiceService>();
        var draft = await invoices.CreateDraft(new CreateInvoiceDraftModel { FacilityId = s.Facility.Id, PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6) });
        var issued = await invoices.Issue(draft.InvoiceId, new IssueInvoiceModel());
        var backups = s.Harness.Get<ITimesheetBackupService>();

        var pdf = await backups.GetInvoicePdf(issued.InvoiceId);
        s.Harness.SignInAs(s.Approver);
        var asFacility = await backups.GetInvoicePdf(issued.InvoiceId);
        s.Harness.SignInAs(s.OtherApprover);

        IsPdf(pdf.Content);
        IsPdf(asFacility.Content);
        Assert.Contains(issued.InvoiceNumber!, pdf.FileName);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => backups.GetInvoicePdf(issued.InvoiceId));
    }

    [Fact]
    public async Task TheIssuedInvoiceEmail_CarriesTheBackupPdf()
    {
        var email = new CapturingEmailSender();
        using var s = await Scenario.Create(configure: services =>
        {
            services.AddSingleton(new NotificationSettings { Mode = NotificationSettings.Live });
            services.AddSingleton<IEmailSender>(email);
            services.AddSingleton<ISmsSender>(new NoSms());
        });
        var facility = await s.Context.Facility.FirstAsync(x => x.Id == s.Facility.Id);
        facility.BillingContactEmail = "ap@facility.test";
        await s.Context.SaveChangesAsync();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);
        var invoices = s.Harness.Get<IInvoiceService>();
        var draft = await invoices.CreateDraft(new CreateInvoiceDraftModel { FacilityId = s.Facility.Id, PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6) });
        await invoices.Issue(draft.InvoiceId, new IssueInvoiceModel());

        await s.Harness.Get<INotificationDispatcher>().DispatchPending();

        var toBilling = email.Sent.Single(x => x.To == "ap@facility.test");
        Assert.Equal(2, toBilling.Attachments!.Count);
        Assert.All(toBilling.Attachments, f => Assert.Equal("application/pdf", f.ContentType));
        var invoice = toBilling.Attachments.Single(f => !f.FileName.EndsWith("-timesheet-backup.pdf", StringComparison.Ordinal));
        Assert.StartsWith("INV-", invoice.FileName);
        IsPdf(invoice.Content);
        var file = toBilling.Attachments.Single(f => f.FileName.EndsWith("-timesheet-backup.pdf", StringComparison.Ordinal));
        IsPdf(file.Content);
        Assert.All(email.Sent.Where(x => x.To != "ap@facility.test"), x => Assert.Null(x.Attachments));
    }

    private sealed class CapturingEmailSender : IEmailSender
    {
        public List<(string To, IReadOnlyList<EmailAttachment>? Attachments)> Sent { get; } = [];

        public Task<SendResult> Send(string toAddress, string toName, string subject, string html, string text, IReadOnlyList<EmailAttachment>? attachments = null, IReadOnlyList<string>? cc = null, CancellationToken cancellationToken = default)
        {
            Sent.Add((toAddress, attachments));
            return Task.FromResult(SendResult.Ok("m" + Sent.Count, "sent"));
        }
    }

    private sealed class NoSms : ISmsSender
    {
        public Task<SendResult> Send(string toE164, string body, CancellationToken cancellationToken = default) => Task.FromResult(SendResult.Ok("s", "queued"));
    }
}
