using Nullref.Timesheets.DataStorage.Services.Core.Features.MessageSample.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.MessageSample.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>The sample messages on the public site (Step 48) come out of the real templates.</summary>
public class MessageSampleTests
{
    private static async Task<List<MessageSampleModel>> Samples()
    {
        using var s = await Scenario.Create();
        return await s.Harness.Get<IMessageSampleService>().List();
    }

    [Fact]
    public async Task List_TellsTheStoryInOrder_FromTheRealTemplates()
    {
        var samples = await Samples();

        Assert.Equal(
            [NotificationKindConstants.TimesheetReady, NotificationKindConstants.ApprovalRequested, NotificationKindConstants.TimesheetApproved, NotificationKindConstants.InvoiceIssued],
            samples.Select(x => x.Kind));

        var approval = samples.Single(x => x.Kind == NotificationKindConstants.ApprovalRequested);
        var rendered = NotificationTemplates.Render(NotificationKindConstants.ApprovalRequested, NotificationTemplates.SampleData(NotificationKindConstants.ApprovalRequested), new InvoiceSettings());
        Assert.Equal(rendered.Subject, approval.Subject);
        Assert.Equal(rendered.Sms, approval.Sms);
        Assert.Equal("Timesheet ready: Jordan Lee, Oct 19-25 · 36.0 h", approval.Subject);
        Assert.Equal("Review and approve", approval.ButtonLabel);
    }

    [Fact]
    public async Task List_HasNoUnfilledMarkers_AndTextsFitOneMessage()
    {
        var samples = await Samples();

        Assert.All(samples, x =>
        {
            Assert.DoesNotContain("{{", x.Subject + string.Join(' ', x.Paragraphs) + x.Sms);
            Assert.True((x.Sms?.Length ?? 0) <= NotificationTemplate.SmsLimit);
        });
        Assert.Contains(samples, x => x.Sms is not null);
    }

    [Fact]
    public async Task List_NeedsNoSignIn()
    {
        using var s = await Scenario.Create();
        s.Harness.SignOut();

        Assert.NotEmpty(await s.Harness.Get<IMessageSampleService>().List());
    }
}
