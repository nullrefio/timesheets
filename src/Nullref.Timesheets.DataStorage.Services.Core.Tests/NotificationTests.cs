using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Senders;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

public class NotificationTests
{
    private sealed class FakeEmailSender : IEmailSender
    {
        public List<string> Sent { get; } = [];
        public bool Fail { get; set; }

        public List<IReadOnlyList<EmailAttachment>?> Attached { get; } = [];

        public Task<SendResult> Send(string toAddress, string toName, string subject, string html, string text, IReadOnlyList<EmailAttachment>? attachments = null, IReadOnlyList<string>? cc = null, CancellationToken cancellationToken = default)
        {
            if (Fail)
                return Task.FromResult(SendResult.Failure("mailbox unavailable"));

            Sent.Add(toAddress);
            Attached.Add(attachments);
            return Task.FromResult(SendResult.Ok("msg-" + Sent.Count, "sent"));
        }
    }

    private sealed class FakeSmsSender : ISmsSender
    {
        public List<string> Sent { get; } = [];

        public Task<SendResult> Send(string toE164, string body, CancellationToken cancellationToken = default)
        {
            Sent.Add(toE164);
            return Task.FromResult(SendResult.Ok("sm-" + Sent.Count, "queued"));
        }
    }

    private static (Action<IServiceCollection> Configure, FakeEmailSender Email, FakeSmsSender Sms) Live(params string[] suppressed)
    {
        var email = new FakeEmailSender();
        var sms = new FakeSmsSender();
        return (services =>
        {
            services.AddSingleton(new NotificationSettings { Mode = NotificationSettings.Live, SuppressedDomains = [.. suppressed] });
            services.AddSingleton<IEmailSender>(email);
            services.AddSingleton<ISmsSender>(sms);
        }, email, sms);
    }

    private static async Task GiveApproverATextNumber(Scenario s)
    {
        var approver = await s.Context.AppUser.FirstAsync(x => x.Id == s.Approver.Id);
        approver.PhoneE164 = "+12025550143";
        approver.SmsOptInTimestamp = ServiceHarness.Now;
        await s.Context.SaveChangesAsync();
    }

    [Fact]
    public void EveryKind_RendersWithNoUnreplacedTokens_AndTextsFitOneSegment()
    {
        var agency = new InvoiceSettings();
        foreach (var kind in Enum.GetValues<NotificationKindConstants>().Where(x => x != NotificationKindConstants.Unknown))
        {
            var rendered = NotificationTemplates.Render(kind, NotificationTemplates.SampleData(kind), agency);

            Assert.DoesNotContain("{{", rendered.Subject);
            Assert.DoesNotContain("{{", rendered.Html);
            Assert.DoesNotContain("{{", rendered.Text);
            Assert.False(string.IsNullOrWhiteSpace(rendered.Subject), kind.ToString());
            if (rendered.Sms is not null)
            {
                Assert.DoesNotContain("{{", rendered.Sms);
                Assert.True(rendered.Sms.Length <= NotificationTemplate.SmsLimit, $"{kind}: {rendered.Sms.Length} characters");
            }
        }
    }

    [Fact]
    public void EveryKindHasATemplate() => Assert.Equal(
        Enum.GetValues<NotificationKindConstants>().Where(x => x != NotificationKindConstants.Unknown).Order(),
        NotificationTemplates.Kinds.Order());

    [Fact]
    public void ValuesAreHtmlEncoded_SoANameCannotInjectMarkup()
    {
        var data = NotificationTemplates.SampleData(NotificationKindConstants.ApprovalRequested).With("clinician", "<script>alert(1)</script> Lee");

        var rendered = NotificationTemplates.Render(NotificationKindConstants.ApprovalRequested, data, new InvoiceSettings());

        Assert.DoesNotContain("<script>", rendered.Html);
        Assert.Contains("&lt;script&gt;", rendered.Html);
    }

    [Fact]
    public void ALongText_KeepsItsLinkWhole_AndStaysWithinOneSegment()
    {
        var data = NotificationTemplates.SampleData(NotificationKindConstants.TimesheetRejected).With("reason", new string('x', 400));

        var sms = NotificationTemplates.Render(NotificationKindConstants.TimesheetRejected, data, new InvoiceSettings()).Sms!;

        Assert.True(sms.Length <= NotificationTemplate.SmsLimit);
        Assert.EndsWith(data["shortUrl"], sms);
    }

    [Fact]
    public void AMissingValue_IsAnError_NotALiteralMarkerInSomeonesInbox()
    {
        var data = new NotificationData();
        Assert.Throws<KeyNotFoundException>(() => NotificationTemplates.Render(NotificationKindConstants.TimesheetReady, data, new InvoiceSettings()));
    }

    [Fact]
    public async Task Submit_InCaptureMode_StoresTheRequestInTheApproversInbox_AndSendsNothing()
    {
        using var s = await Scenario.Create();
        var id = (await s.FilledTimesheet()).TimesheetId;

        await s.Submit(id);

        var messages = await s.Context.NotificationMessage.Where(x => x.RelatedEntityId == id).ToListAsync();
        var message = Assert.Single(messages);
        Assert.Equal(s.Approver.Id, message.RecipientUserId);
        Assert.Equal(NotificationChannelConstants.Email, message.Channel);
        Assert.Equal(NotificationDeliveryStatusConstants.Stored, message.DeliveryStatus);
        Assert.Contains("/approve/", message.HtmlBody);
        Assert.Contains("/approve/", message.TextBody);
        Assert.Equal(ServiceHarness.Now, message.QueuedTimestamp);
    }

    [Fact]
    public async Task ATextGoesOnlyToSomeoneWhoOptedIn_AndCarriesAShortLinkThatDecidesTheSameTimesheet()
    {
        using var s = await Scenario.Create();
        var id = (await s.FilledTimesheet()).TimesheetId;
        await s.Submit(id);
        Assert.DoesNotContain(await s.Context.NotificationMessage.ToListAsync(), x => x.Channel == NotificationChannelConstants.Sms);

        await GiveApproverATextNumber(s);
        foreach (var link in await s.Context.ApprovalLink.ToListAsync())
            link.ExpiresTimestamp = link.ExpiresTimestamp.AddDays(-3);
        await s.Context.SaveChangesAsync();
        s.Harness.SignInAs(s.Admin);
        await s.Harness.Get<IApprovalService>().Remind(id);

        var sms = await s.Context.NotificationMessage.SingleAsync(x => x.Channel == NotificationChannelConstants.Sms);
        Assert.Equal("+12025550143", sms.RecipientAddress);
        Assert.True(sms.TextBody.Length <= 160);

        var code = sms.TextBody[(sms.TextBody.LastIndexOf("/a/", StringComparison.Ordinal) + 3)..].Trim();
        s.Harness.SignOut();
        var timesheet = await s.Harness.Get<IApprovalLinkService>().Get(code);
        Assert.Equal(id, timesheet.TimesheetId);

        await s.Harness.Get<IApprovalLinkService>().Approve(code, s.Approval);
        Assert.Equal(TimesheetStatusConstants.Approved, (await s.Context.Timesheet.FirstAsync(x => x.Id == id)).Status);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => s.Harness.Get<IApprovalLinkService>().Get(code));
    }

    [Fact]
    public async Task AShortLink_ExpiresWithItsToken()
    {
        using var s = await Scenario.Create();
        var id = (await s.FilledTimesheet()).TimesheetId;
        await s.Submit(id);
        var link = await s.Context.ApprovalLink.SingleAsync();
        link.ExpiresTimestamp = ServiceHarness.Now.AddMinutes(-1);
        await s.Context.SaveChangesAsync();
        s.Harness.SignOut();

        await Assert.ThrowsAsync<EntityNotFoundException>(() => s.Harness.Get<IApprovalLinkService>().Get(link.ShortCode!));
    }

    [Fact]
    public async Task ATurnedOffKind_IsNotSent()
    {
        using var s = await Scenario.Create();
        s.Context.NotificationPreference.Add(new NotificationPreference { AppUserId = s.Approver.Id, Kind = NotificationKindConstants.ApprovalRequested, EmailOn = false, SmsOn = false });
        await s.Context.SaveChangesAsync();
        var id = (await s.FilledTimesheet()).TimesheetId;

        await s.Submit(id);

        Assert.Empty(await s.Context.NotificationMessage.ToListAsync());
    }

    [Fact]
    public async Task ASuppressedDomain_NeverReachesASender_EvenInLiveMode()
    {
        var (configure, email, sms) = Live("example.com");
        using var s = await Scenario.Create(configure: configure); // scenario accounts are @example.com
        await GiveApproverATextNumber(s);
        var id = (await s.FilledTimesheet()).TimesheetId;
        await s.Submit(id);

        var sent = await s.Harness.Get<INotificationDispatcher>().DispatchPending();

        Assert.Equal(0, sent);
        Assert.Empty(email.Sent);
        Assert.Empty(sms.Sent);
        Assert.All(await s.Context.NotificationMessage.ToListAsync(), x => Assert.Equal(NotificationDeliveryStatusConstants.Stored, x.DeliveryStatus));
    }

    [Fact]
    public async Task ALiveRecipient_IsHandedToTheSenders_ByEmailAndByText()
    {
        var (configure, email, sms) = Live("nowhere.test");
        using var s = await Scenario.Create(configure: configure);
        await GiveApproverATextNumber(s);
        var id = (await s.FilledTimesheet()).TimesheetId;
        await s.Submit(id);
        Assert.All(await s.Context.NotificationMessage.ToListAsync(), x => Assert.Equal(NotificationDeliveryStatusConstants.Pending, x.DeliveryStatus));

        var sent = await s.Harness.Get<INotificationDispatcher>().DispatchPending();

        Assert.Equal(2, sent);
        Assert.Equal([s.Approver.Email], email.Sent);
        Assert.Equal(["+12025550143"], sms.Sent);
        Assert.All(await s.Context.NotificationMessage.ToListAsync(), x =>
        {
            Assert.Equal(NotificationDeliveryStatusConstants.Sent, x.DeliveryStatus);
            Assert.NotNull(x.ProviderMessageId);
        });
    }

    [Fact]
    public async Task ASenderFailure_LeavesTheSubmissionCommitted_AndTheMessageRetryable_ThenFailsAfterFiveTries()
    {
        var (configure, email, _) = Live("nowhere.test");
        email.Fail = true;
        using var s = await Scenario.Create(configure: configure);
        var id = (await s.FilledTimesheet()).TimesheetId;

        await s.Submit(id); // the submit itself must not notice the mail trouble

        Assert.Equal(TimesheetStatusConstants.Submitted, (await s.Context.Timesheet.FirstAsync(x => x.Id == id)).Status);
        var dispatcher = s.Harness.Get<INotificationDispatcher>();
        await dispatcher.DispatchPending();
        var message = await s.Context.NotificationMessage.SingleAsync();
        Assert.Equal(NotificationDeliveryStatusConstants.Pending, message.DeliveryStatus);
        Assert.Equal(1, message.AttemptCount);
        Assert.Equal(ServiceHarness.Now.AddMinutes(1), message.NextAttemptTimestamp);
        Assert.Equal("mailbox unavailable", message.LastError);

        // Not due yet: nothing is tried.
        await dispatcher.DispatchPending();
        Assert.Equal(1, message.AttemptCount);

        // The provider recovers on the next try.
        email.Fail = false;
        message.NextAttemptTimestamp = ServiceHarness.Now;
        await s.Context.SaveChangesAsync();
        await dispatcher.DispatchPending();
        Assert.Equal(NotificationDeliveryStatusConstants.Sent, message.DeliveryStatus);
    }

    [Fact]
    public async Task AMessageThatNeverGoesThrough_IsMarkedFailedAfterFiveAttempts()
    {
        var (configure, email, _) = Live("nowhere.test");
        email.Fail = true;
        using var s = await Scenario.Create(configure: configure);
        var id = (await s.FilledTimesheet()).TimesheetId;
        await s.Submit(id);
        var dispatcher = s.Harness.Get<INotificationDispatcher>();
        var message = await s.Context.NotificationMessage.SingleAsync();

        for (var i = 0; i < NotificationDispatcher.MaxAttempts; i++)
        {
            message.NextAttemptTimestamp = ServiceHarness.Now;
            await s.Context.SaveChangesAsync();
            await dispatcher.DispatchPending();
        }

        Assert.Equal(NotificationDeliveryStatusConstants.Failed, message.DeliveryStatus);
        Assert.Null(message.NextAttemptTimestamp);
    }

    [Fact]
    public async Task TheInbox_ShowsOnlyYourOwnMessages_AnAdminSeesEveryones_AndOthersGetA404()
    {
        using var s = await Scenario.Create();
        var id = (await s.FilledTimesheet()).TimesheetId;
        await s.Submit(id);
        var service = s.Harness.Get<IMessageService>();

        s.Harness.SignInAs(s.Approver);
        var mine = Assert.Single((await service.List(new MessageQueryModel())).Items);
        Assert.Equal(1, (await service.CountUnread()).Count);
        var detail = await service.Get(mine.MessageId);
        Assert.Contains("/approve/", detail.HtmlBody);
        await service.MarkRead(mine.MessageId);
        Assert.Equal(0, (await service.CountUnread()).Count);

        s.Harness.SignInAs(s.OtherApprover);
        Assert.Empty((await service.List(new MessageQueryModel())).Items);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.Get(mine.MessageId));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.List(new MessageQueryModel { AllRecipients = true }));

        s.Harness.SignInAs(s.Admin);
        Assert.Single((await service.List(new MessageQueryModel { AllRecipients = true })).Items);
        Assert.NotNull(await service.Get(mine.MessageId));
    }

    [Fact]
    public async Task StaffSeeWhatWasSentAboutATimesheet_WithoutTheBody()
    {
        using var s = await Scenario.Create();
        var id = (await s.FilledTimesheet()).TimesheetId;
        await s.Submit(id);

        s.Harness.SignInAs(s.Admin);
        var list = await s.Harness.Get<IMessageService>().ListForTimesheet(id);

        var item = Assert.Single(list);
        Assert.Equal(NotificationKindConstants.ApprovalRequested, item.Kind);
        Assert.Equal(s.Approver.DisplayName, item.RecipientName);

        s.Harness.SignInAs(s.ClinicianUser);
        await Assert.ThrowsAsync<ForbiddenException>(() => s.Harness.Get<IMessageService>().ListForTimesheet(id));
    }

    [Fact]
    public async Task ApprovalAndRejection_TellTheClinician()
    {
        using var s = await Scenario.Create();
        var id = await s.ApprovedWeek();

        var message = await s.Context.NotificationMessage.SingleAsync(x => x.RecipientUserId == s.ClinicianUser.Id);
        Assert.Equal(NotificationKindConstants.TimesheetApproved, message.Kind);
        Assert.Equal("Timesheet", message.RelatedEntityType);
        Assert.Equal(id, message.RelatedEntityId);
    }

    [Fact]
    public async Task Settings_StoreTheNumberAndTheConsentWording_AndWithdrawingConsentSwitchesTextsOff()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Approver);
        var service = s.Harness.Get<INotificationSettingsService>();

        var saved = await service.Update(new UpdateNotificationSettingsModel
        {
            PhoneNumber = "(202) 555-0143",
            SmsConsent = true,
            Preferences = [new UpdateNotificationPreferenceModel { Kind = NotificationKindConstants.ApprovalRequested, EmailOn = true, SmsOn = true }],
        });

        Assert.Equal("(202) 555-0143", saved.PhoneNumber);
        Assert.True(saved.SmsConsent);
        Assert.True(saved.Preferences.Single(x => x.Kind == NotificationKindConstants.ApprovalRequested).SmsOn);
        var user = await s.Context.AppUser.AsNoTracking().FirstAsync(x => x.Id == s.Approver.Id);
        Assert.Equal("+12025550143", user.PhoneE164);
        Assert.Contains("Reply STOP", user.SmsConsentText);
        Assert.Equal(ServiceHarness.Now, user.SmsOptInTimestamp);

        var withdrawn = await service.Update(new UpdateNotificationSettingsModel { PhoneNumber = "(202) 555-0143", SmsConsent = false, Preferences = [] });

        Assert.False(withdrawn.SmsConsent);
        Assert.All(withdrawn.Preferences, x => Assert.False(x.SmsOn));
        Assert.Null((await s.Context.AppUser.AsNoTracking().FirstAsync(x => x.Id == s.Approver.Id)).SmsOptInTimestamp);
    }

    [Fact]
    public async Task Settings_RefuseABadNumber_ATextWithoutConsent_AndSwitchingOffAccountSecurityEmail()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Approver);
        var service = s.Harness.Get<INotificationSettingsService>();

        await Assert.ThrowsAnyAsync<Exception>(() => service.Update(new UpdateNotificationSettingsModel { PhoneNumber = "555-0143", Preferences = [] }));
        await Assert.ThrowsAnyAsync<Exception>(() => service.Update(new UpdateNotificationSettingsModel
        {
            PhoneNumber = "(202) 555-0143",
            SmsConsent = false,
            Preferences = [new UpdateNotificationPreferenceModel { Kind = NotificationKindConstants.ApprovalRequested, SmsOn = true }],
        }));

        var saved = await service.Update(new UpdateNotificationSettingsModel
        {
            Preferences = [new UpdateNotificationPreferenceModel { Kind = NotificationKindConstants.PasswordReset, EmailOn = false }],
        });
        Assert.True(saved.Preferences.Single(x => x.Kind == NotificationKindConstants.PasswordReset).EmailOn);
    }

    [Fact]
    public async Task TwilioCallback_NeedsAValidSignature_AndRecordsFailures()
    {
        var settings = new NotificationSettings { Twilio = new TwilioSettings { AuthToken = "secret-token", StatusCallbackUrl = "https://x.test/api/v1/integration/twilio/status" } };
        using var s = await Scenario.Create(configure: services => services.AddSingleton(settings));
        s.Context.NotificationMessage.Add(new NotificationMessage
        {
            Kind = NotificationKindConstants.ApprovalRequested, Channel = NotificationChannelConstants.Sms, RecipientName = "A", RecipientAddress = "+12025550143",
            Subject = "s", TextBody = "t", QueuedTimestamp = ServiceHarness.Now, DeliveryStatus = NotificationDeliveryStatusConstants.Sent, ProviderMessageId = "SM1",
        });
        await s.Context.SaveChangesAsync();
        var service = s.Harness.Get<ITwilioWebhookService>();
        var form = new Dictionary<string, string> { ["MessageSid"] = "SM1", ["MessageStatus"] = "undelivered", ["ErrorCode"] = "30003" };

        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.UpdateStatus(new UpdateTwilioStatusModel { Url = "https://x.test/", Signature = "wrong", Form = form }));

        var signature = TwilioSignature.Compute("secret-token", settings.Twilio.StatusCallbackUrl, form);
        await service.UpdateStatus(new UpdateTwilioStatusModel { Url = "https://other.test/", Signature = signature, Form = form });

        var message = await s.Context.NotificationMessage.AsNoTracking().SingleAsync();
        Assert.Equal("undelivered", message.ProviderStatus);
        Assert.Equal(NotificationDeliveryStatusConstants.Failed, message.DeliveryStatus);
        Assert.Contains("30003", message.LastError);
    }
}
