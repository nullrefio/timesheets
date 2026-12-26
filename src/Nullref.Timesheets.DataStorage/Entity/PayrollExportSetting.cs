namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// How payroll files identify the company to the provider. At most one row; with none, the layouts that need these values
/// refuse to export and say so, and the contractor layout uses its built-in account names.
/// </summary>
public class PayrollExportSetting : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int CompanyCode = 10;
        public const int BatchIdPrefix = 10;
        public const int Account = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The provider's company code (ADP: two or three letters or digits).</summary>
    [MaxLength(MaxLengthValues.CompanyCode)]
    public string? CompanyCode { get; set; }

    /// <summary>Starts every batch id in a file, so ids from this system are recognisable in the provider's import history.</summary>
    [MaxLength(MaxLengthValues.BatchIdPrefix)]
    public string? BatchIdPrefix { get; set; }

    /// <summary>The bill account for contractor time in the contractor payments file. Null means the built-in name.</summary>
    [MaxLength(MaxLengthValues.Account)]
    public string? ContractorAccount { get; set; }

    /// <summary>The bill account for contractor expense reimbursements. Null means the built-in name.</summary>
    [MaxLength(MaxLengthValues.Account)]
    public string? ExpenseAccount { get; set; }

    /// <summary>How often clinicians are paid. <see cref="PayFrequencyConstants.Unknown"/> until the agency enters it; the earnings page shows no pay date until then.</summary>
    [Required]
    [EnumConstraint(typeof(PayFrequencyConstants))]
    public PayFrequencyConstants PayFrequency { get; set; } = PayFrequencyConstants.Unknown;

    /// <summary>One real pay date. A weekly or every-two-weeks schedule counts forward and back from it. Unused for twice a month.</summary>
    public DateOnly? PayAnchorDate { get; set; }
}
