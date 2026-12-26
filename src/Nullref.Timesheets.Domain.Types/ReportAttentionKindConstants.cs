using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// What a needs-attention row on the overview is about. Stored nowhere (the report is computed on request), but it travels as a name, so
/// append new members and never rename or reuse one.
/// </summary>
public enum ReportAttentionKindConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Rejected timesheets")]
    [Description("Timesheets the facility rejected and the clinician has not resubmitted.")]
    RejectedTimesheets = 1,

    [Display(Name = "Waiting more than 7 days")]
    [Description("Submitted timesheets that have waited over seven days for the facility to approve.")]
    StaleSubmitted = 2,

    [Display(Name = "Draft invoice")]
    [Description("A draft invoice that has been built but not issued. One row per invoice.")]
    DraftInvoice = 3,

    [Display(Name = "Pending corrections")]
    [Description("Corrections to approved time that nobody has approved or rejected yet.")]
    PendingCorrections = 4,
}
