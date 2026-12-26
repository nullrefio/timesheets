using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

/// <summary>
/// Reminds a facility's billing contacts about an unpaid invoice (PLAN.md step 42): three days before it is due, on the due date, and seven and fourteen
/// days after. Each reminder goes once (<see cref="InvoiceReminderStages"/>); a job that was down sends only the latest one reached. A facility can turn
/// reminders off, and an invoice with nothing left to pay is never chased.
/// </summary>
[ScopedLifetime]
public class InvoiceDueJob : RecurringJobBase
{
    private readonly IInvoiceMailer _mailer;

    public InvoiceDueJob(IServiceConfiguration serviceConfiguration, IInvoiceMailer mailer)
        : base(serviceConfiguration)
    {
        _mailer = mailer.ThrowIfArgumentNull();
    }

    // Every day at 15:00 UTC (morning in the US Pacific time zone, so the facility reads it at the start of its day).
    public override string CronExpression => "0 0 15 * * *";

    public override async Task Process()
    {
        var today = DateOnly.FromDateTime(_dateService.CurrentDate);
        var invoices = await _context.Invoice
            .Where(x => x.Status == InvoiceStatusConstants.Issued && x.DueDate != null && x.ReminderStage < InvoiceReminderStages.Last
                && x.Facility.InvoiceReminders && x.Total > x.PaidAmount)
            .ToListAsync();

        var sent = 0;
        foreach (var invoice in invoices)
        {
            var days = today.DayNumber - invoice.DueDate!.Value.DayNumber;
            var stage = InvoiceReminderStages.StageFor(days);
            if (stage <= invoice.ReminderStage)
                continue;

            invoice.ReminderStage = stage;
            await _context.SaveChangesAsync();
            sent += await _mailer.Send(invoice.Id, NotificationKindConstants.InvoiceReminder, InvoiceReminderStages.Timing(days));
        }

        _logger.LogInformation("Invoice reminders: {Count} emails queued.", sent);
    }
}
