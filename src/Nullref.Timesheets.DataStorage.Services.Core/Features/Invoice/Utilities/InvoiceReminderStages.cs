namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Utilities;

/// <summary>
/// The reminder schedule of an issued invoice: stage 1 three days before it is due, 2 on the due date, 3 seven days after and 4 fourteen days after.
/// The invoice remembers the last stage reached (<c>ReminderStage</c>), so each is sent once, and a job that was down sends only the latest.
/// </summary>
public static class InvoiceReminderStages
{
    public const int Last = 4;

    /// <summary>The stage an invoice has reached, given how many days past the due date today is (negative before it).</summary>
    public static int StageFor(int daysPastDue) => daysPastDue switch
    {
        >= 14 => 4,
        >= 7 => 3,
        >= 0 => 2,
        >= -3 => 1,
        _ => 0,
    };

    /// <summary>What the email says about the due date.</summary>
    public static string Timing(int daysPastDue) => daysPastDue switch
    {
        0 => "is due today",
        < 0 when daysPastDue == -1 => "is due tomorrow",
        < 0 => $"is due in {-daysPastDue} days",
        1 => "is 1 day overdue",
        _ => $"is {daysPastDue} days overdue",
    };
}
