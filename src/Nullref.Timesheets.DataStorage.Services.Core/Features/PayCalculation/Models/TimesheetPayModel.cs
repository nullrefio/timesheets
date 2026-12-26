using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayCalculation.Models;

/// <summary>
/// One calculated line. Pay figures are null for a caller who cannot see pay (a facility approver); bill
/// figures are null for a caller who cannot see bill (a clinician).
/// </summary>
[ReadOnly(true)]
public class CalculatedLineModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(RateTypeConstants))]
    public RateTypeConstants RateType { get; internal set; }

    /// <summary>Hours worked at this rate, in minutes. Zero for flat types.</summary>
    [Required]
    public int Minutes { get; internal set; }

    /// <summary>Flat shifts or days at this rate. Zero for hourly types.</summary>
    [Required]
    public decimal Units { get; internal set; }

    public decimal? PayRate { get; internal set; }
    public decimal? BillRate { get; internal set; }
    public decimal? PayAmount { get; internal set; }
    public decimal? BillAmount { get; internal set; }
}

/// <summary>The engine's result for one timesheet. Gross amounts only; tax and deductions are the payroll provider's.</summary>
[ReadOnly(true)]
public class TimesheetPayModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid TimesheetId { get; internal set; }

    [Required]
    public List<CalculatedLineModel> Lines { get; internal set; } = [];

    public decimal? TotalPay { get; internal set; }
    public decimal? TotalBill { get; internal set; }

    /// <summary>Billable expenses, passed through at cost. Null when the caller cannot see bill amounts.</summary>
    public decimal? BillableExpenseTotal { get; internal set; }

    /// <summary>All expenses, reimbursed to the clinician. Null when the caller cannot see pay amounts.</summary>
    public decimal? ExpenseTotal { get; internal set; }
}
