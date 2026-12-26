using Nullref.Timesheets.DataStorage.Services.Core.Features.MessageSample.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.MessageSample.Services;

public interface IMessageSampleService
{
    [QueryMethod]
    Task<List<MessageSampleModel>> List();
}

/// <summary>
/// The messages the public site shows. They are produced by <see cref="NotificationTemplates"/> from its demonstration values, the same code that
/// builds the real emails and texts, so the site and the product cannot drift apart. Public information: no permission, no data of any customer.
/// </summary>
[ScopedLifetime]
public class MessageSampleService : ServiceBase, IMessageSampleService
{
    /// <summary>The story told on the home page, in order: the Friday text, the approval email, the thank-you, the invoice.</summary>
    internal static readonly NotificationKindConstants[] Story =
    [
        NotificationKindConstants.TimesheetReady,
        NotificationKindConstants.ApprovalRequested,
        NotificationKindConstants.TimesheetApproved,
        NotificationKindConstants.InvoiceIssued,
    ];

    public MessageSampleService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public Task<List<MessageSampleModel>> List()
        => Task.FromResult(Story.Select(kind =>
        {
            var preview = NotificationTemplates.Preview(kind);
            return new MessageSampleModel
            {
                Kind = kind,
                Subject = preview.Subject,
                Preheader = preview.Preheader,
                Paragraphs = preview.Paragraphs.ToList(),
                ButtonLabel = preview.ButtonLabel,
                Sms = preview.Sms,
            };
        }).ToList());
}
