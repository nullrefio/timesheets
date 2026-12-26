using Nullref.Common.ModelBases;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Senders;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>The weekly digest (Step 45): what it says for each role, who gets it on Monday, the one-now send and the PDF.</summary>
public class DigestTests
{
    // Monday 2026-10-19 at 08:00 in Los Angeles (PDT, UTC-7). The test clock is fixed, so each test names its moment.
    private static readonly DateTime MondayMorning = new(2026, 10, 19, 15, 0, 0, DateTimeKind.Utc);

    private sealed class RecordingEmail : IEmailSender
    {
        public List<(string To, string Subject, IReadOnlyList<EmailAttachment>? Files)> Sent { get; } = [];

        public Task<SendResult> Send(string toAddress, string toName, string subject, string html, string text, IReadOnlyList<EmailAttachment>? attachments = null, IReadOnlyList<string>? cc = null, CancellationToken cancellationToken = default)
        {
            Sent.Add((toAddress, subject, attachments));
            return Task.FromResult(SendResult.Ok("m" + Sent.Count, "sent"));
        }
    }

    private static Action<IServiceCollection> At(DateTime utc, RecordingEmail? email = null)
        => services =>
        {
            services.AddSingleton<IDateService>(new FixedDateService(utc));
            if (email is not null)
            {
                services.AddSingleton(new NotificationSettings { Mode = NotificationSettings.Live });
                services.AddSingleton<IEmailSender>(email);
            }
        };

    private static async Task<Scenario> WithLastWeekApproved(DateTime? at = null, RecordingEmail? email = null)
    {
        var s = await Scenario.Create(configure: At(at ?? MondayMorning, email));
        await s.ApprovedWeek(weekStart: Scenario.Monday.PlusDays(7)); // Oct 12-18: 40 h, bill 2,600, pay 2,000
        s.Harness.SignInAs(s.Admin);
        return s;
    }

    private static WeeklyDigestJob Job(Scenario s) => ActivatorUtilities.CreateInstance<WeeklyDigestJob>(s.Harness.Get<IServiceProvider>());

    private static Task<List<NotificationMessage>> Digests(Scenario s)
        => s.Context.NotificationMessage.AsNoTracking().Where(x => x.Kind == NotificationKindConstants.WeeklyDigest).ToListAsync();

    [Fact]
    public async Task TheAdminDigest_HasTheLastWeeksFigures_AndTheMargin()
    {
        using var s = await WithLastWeekApproved();

        var digest = await s.Harness.Get<IDigestService>().Get();

        Assert.Equal("Oct 12-18", digest.WeekLabel);
        string Kpi(string label) => digest.Kpis.Single(x => x.Label == label).Value;
        Assert.Equal("40.0", Kpi("Hours worked (approved)"));
        Assert.Equal("$2,600.00", Kpi("Billed"));
        Assert.Equal("$2,000.00", Kpi("Clinician pay"));
        Assert.Equal("$600.00 (23.1%)", Kpi("Margin"));
        var top = Assert.Single(digest.TopMargin);
        Assert.Equal("Lakeside", top.Name);
        Assert.Equal("$600.00", top.Margin);
        Assert.Equal("23.1%", top.MarginPercent);
        Assert.Empty(digest.BottomMargin);
        Assert.NotEmpty(digest.CashForecast);
        Assert.EndsWith("/", digest.OverviewUrl);
    }

    [Fact]
    public void TheMarginLists_TakeTheBestFiveAndTheWeakestFive_WithNoRowOnBoth()
    {
        var twelve = Enumerable.Range(1, 12).Reverse().Select(i => $"F{i}").ToList(); // F12 best ... F1 worst
        var (top, bottom) = DigestBuilder.Split(twelve);
        Assert.Equal(["F12", "F11", "F10", "F9", "F8"], top);
        Assert.Equal(["F1", "F2", "F3", "F4", "F5"], bottom);

        var eight = twelve.Take(8).ToList(); // F12 ... F5
        (top, bottom) = DigestBuilder.Split(eight);
        Assert.Equal(5, top.Count);
        Assert.Equal(["F5", "F6", "F7"], bottom);

        (top, bottom) = DigestBuilder.Split(twelve.Take(3).ToList());
        Assert.Equal(3, top.Count);
        Assert.Empty(bottom);
    }

    [Fact]
    public async Task APayrollDigest_HasPayButNoBillingFigures()
    {
        using var s = await WithLastWeekApproved();

        var digest = await s.Harness.Get<IDigestBuilder>().Build(UserRoleConstants.Payroll);

        Assert.Contains(digest.Kpis, x => x.Label == "Clinician pay");
        Assert.DoesNotContain(digest.Kpis, x => x.Label is "Billed" or "Margin" or "Overdue invoices");
        Assert.Empty(digest.RevenueAtRisk);
        Assert.Empty(digest.CashForecast);
        Assert.Empty(digest.TopMargin);
    }

    [Fact]
    public async Task OnMondayMorning_TheJobSendsToTheAdmin_OnceOnly()
    {
        using var s = await WithLastWeekApproved();

        Assert.Equal(1, await Job(s).Send());
        Assert.Equal(0, await Job(s).Send());

        var message = Assert.Single(await Digests(s));
        Assert.Equal(s.Admin.Email, message.RecipientAddress);
        Assert.Equal("Your week at a glance: Oct 12-18", message.Subject);
        Assert.Contains("$2,600.00 was billed on 40.0 approved hours", message.TextBody);
        Assert.Contains("The one-page digest is attached", message.TextBody);
        Assert.Equal(DigestMessages.Scheduled, message.RelatedEntityType);
    }

    [Theory]
    [InlineData(2026, 10, 19, 13, 59)] // 06:59 in Los Angeles
    [InlineData(2026, 10, 20, 15, 0)]  // Tuesday
    [InlineData(2026, 10, 18, 15, 0)]  // Sunday
    public async Task TheJob_SendsNothing_BeforeSevenOrOnAnotherDay(int year, int month, int day, int hour, int minute)
    {
        using var s = await Scenario.Create(configure: At(new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Utc)));

        Assert.Equal(0, await Job(s).Send());
        Assert.Empty(await Digests(s));
    }

    [Fact]
    public async Task TheJob_FollowsTheAgencysDaylightSavingTime()
    {
        // 2026-11-02 is a Monday after the clocks went back: 15:00 UTC is 07:00 in Los Angeles (PST), 14:59 is 06:59.
        using var late = await Scenario.Create(configure: At(new DateTime(2026, 11, 2, 14, 59, 0, DateTimeKind.Utc)));
        Assert.Equal(0, await Job(late).Send());

        using var on = await Scenario.Create(configure: At(new DateTime(2026, 11, 2, 15, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(1, await Job(on).Send());
    }

    [Fact]
    public async Task OtherStaff_GetTheDigestOnlyWhenTheyOptIn_AndAnAdminCanOptOut()
    {
        using var s = await WithLastWeekApproved();
        s.Context.NotificationPreference.Add(new NotificationPreference { AppUserId = s.Billing.Id, Kind = NotificationKindConstants.WeeklyDigest, EmailOn = true });
        s.Context.NotificationPreference.Add(new NotificationPreference { AppUserId = s.Payroll.Id, Kind = NotificationKindConstants.WeeklyDigest, EmailOn = false });
        await s.Context.SaveChangesAsync();

        Assert.Equal(2, await Job(s).Send()); // Admin by default, Billing by choice; Payroll said no.
        Assert.Equal(
            new[] { s.Admin.Email, s.Billing.Email }.Order(),
            (await Digests(s)).Select(x => x.RecipientAddress).Order());

        using var other = await WithLastWeekApproved();
        other.Context.NotificationPreference.Add(new NotificationPreference { AppUserId = other.Admin.Id, Kind = NotificationKindConstants.WeeklyDigest, EmailOn = false });
        await other.Context.SaveChangesAsync();
        Assert.Equal(0, await Job(other).Send());
    }

    [Fact]
    public async Task APersonWhoAsksForOneNow_GetsIt_EvenWithTheWeeklyDigestOff_AndItDoesNotCountAsMondays()
    {
        using var s = await WithLastWeekApproved();
        s.Harness.SignInAs(s.Billing);

        var digest = await s.Harness.Get<IDigestService>().SendToMe();

        Assert.Equal("Oct 12-18", digest.WeekLabel);
        var message = Assert.Single(await Digests(s));
        Assert.Equal(s.Billing.Email, message.RecipientAddress);
        Assert.Equal(DigestMessages.Requested, message.RelatedEntityType);

        // Billing never opted in, so the Monday run still sends only the Admin's.
        Assert.Equal(1, await Job(s).Send());
    }

    [Fact]
    public async Task TheDigest_IsForStaffOnly()
    {
        using var s = await WithLastWeekApproved();
        var service = s.Harness.Get<IDigestService>();

        s.Harness.SignInAs(s.ClinicianUser);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.Get());
        await Assert.ThrowsAsync<ForbiddenException>(() => service.SendToMe());
        s.Harness.SignInAs(s.Approver);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.Get());
        s.Harness.SignInAs(s.Payroll);
        Assert.NotNull(await service.Get());
    }

    [Fact]
    public async Task ThePdf_IsOnePage_AndGoesWithTheEmail()
    {
        var email = new RecordingEmail();
        using var s = await WithLastWeekApproved(email: email);
        await Job(s).Send();

        var file = await s.Harness.Get<IDigestAttachments>().ForUser(s.Admin.Id);
        Assert.NotNull(file);
        Assert.Equal("weekly-digest-2026-10-19.pdf", file.Value.FileName);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(file.Value.Content, 0, 4));
        using (var pdf = PdfSharp.Pdf.IO.PdfReader.Open(new MemoryStream(file.Value.Content), PdfSharp.Pdf.IO.PdfDocumentOpenMode.ReadOnly))
            Assert.Equal(1, pdf.PageCount);

        await s.Harness.Get<INotificationDispatcher>().DispatchPending();
        var sent = Assert.Single(email.Sent, x => x.Subject.StartsWith("Your week at a glance"));
        Assert.Equal(s.Admin.Email, sent.To);
        var attached = Assert.Single(sent.Files!);
        Assert.Equal("application/pdf", attached.ContentType);
        Assert.Equal("weekly-digest-2026-10-19.pdf", attached.FileName);

        Assert.Null(await s.Harness.Get<IDigestAttachments>().ForUser(Guid.NewGuid()));
    }

    [Fact]
    public async Task TheSettingsPage_ShowsTheDigestOnForAdmins_AndOffForOtherStaff()
    {
        using var s = await WithLastWeekApproved();
        var service = s.Harness.Get<INotificationSettingsService>();

        s.Harness.SignInAs(s.Admin);
        Assert.True((await service.Get()).Preferences.Single(x => x.Kind == NotificationKindConstants.WeeklyDigest).EmailOn);
        s.Harness.SignInAs(s.Billing);
        Assert.False((await service.Get()).Preferences.Single(x => x.Kind == NotificationKindConstants.WeeklyDigest).EmailOn);
    }
}
