using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollExportSetting.Models;

[ReadOnly(true)]
public class PayrollCodeModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.PayrollCodeMap.MaxLengthValues.Key)]
    public string Key { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(ModelMaxLengthValues.Label)]
    public string Label { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(PayrollCodeSlotConstants))]
    public PayrollCodeSlotConstants Slot { get; internal set; }

    /// <summary>The code in use: the saved one, or the built-in one when none is saved. Empty means "no code".</summary>
    [Required]
    [MaxLength(DbEntity.PayrollCodeMap.MaxLengthValues.Code)]
    public string Code { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.PayrollCodeMap.MaxLengthValues.Code)]
    public string DefaultCode { get; internal set; } = string.Empty;
}

[ReadOnly(true)]
public class PayrollExportSettingModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.PayrollExportSetting.MaxLengthValues.CompanyCode)]
    public string CompanyCode { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.PayrollExportSetting.MaxLengthValues.BatchIdPrefix)]
    public string BatchIdPrefix { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.PayrollExportSetting.MaxLengthValues.Account)]
    public string ContractorAccount { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.PayrollExportSetting.MaxLengthValues.Account)]
    public string ExpenseAccount { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(PayFrequencyConstants))]
    public PayFrequencyConstants PayFrequency { get; internal set; }

    [LocalDateRange]
    public LocalDate? PayAnchorDate { get; internal set; }

    /// <summary>The next pay date on or after today from the schedule. Null when no schedule is entered.</summary>
    [LocalDateRange]
    public LocalDate? NextPayDate { get; internal set; }

    [Required]
    public List<PayrollCodeModel> Codes { get; internal set; } = [];
}

public class SavePayrollCodeModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.PayrollCodeMap.MaxLengthValues.Key)]
    public string Key { get; set; } = string.Empty;

    [MaxLength(DbEntity.PayrollCodeMap.MaxLengthValues.Code)]
    [AutoTrim]
    public string? Code { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrEmpty(Code) && !System.Text.RegularExpressions.Regex.IsMatch(Code, "^[A-Za-z0-9_]{1,10}$"))
            yield return new ValidationResult($"The code for {Key} is up to ten letters, digits or underscores.", [nameof(Code)]);
    }
}

public class SavePayrollExportSettingModel : IValidatableObject, IModel
{
    /// <summary>The provider's company code: two or three letters or digits, or empty to clear it.</summary>
    [MaxLength(DbEntity.PayrollExportSetting.MaxLengthValues.CompanyCode)]
    [AutoTrim]
    public string? CompanyCode { get; set; }

    [MaxLength(DbEntity.PayrollExportSetting.MaxLengthValues.BatchIdPrefix)]
    [AutoTrim]
    public string? BatchIdPrefix { get; set; }

    [MaxLength(DbEntity.PayrollExportSetting.MaxLengthValues.Account)]
    [AutoTrim]
    public string? ContractorAccount { get; set; }

    [MaxLength(DbEntity.PayrollExportSetting.MaxLengthValues.Account)]
    [AutoTrim]
    public string? ExpenseAccount { get; set; }

    [Required]
    [EnumDataType(typeof(PayFrequencyConstants))]
    public PayFrequencyConstants PayFrequency { get; set; }

    /// <summary>A real pay date, needed for a weekly or every-two-weeks schedule.</summary>
    [LocalDateRange]
    public LocalDate? PayAnchorDate { get; set; }

    [Required]
    public List<SavePayrollCodeModel> Codes { get; set; } = [];

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (PayFrequency is PayFrequencyConstants.Weekly or PayFrequencyConstants.BiWeekly && PayAnchorDate is null)
            yield return new ValidationResult("A weekly or every-two-weeks schedule needs one pay date to count from.", [nameof(PayAnchorDate)]);

        if (!string.IsNullOrEmpty(CompanyCode) && !System.Text.RegularExpressions.Regex.IsMatch(CompanyCode, "^[A-Za-z0-9]{2,3}$"))
            yield return new ValidationResult("A company code is two or three letters or digits.", [nameof(CompanyCode)]);

        if (!string.IsNullOrEmpty(BatchIdPrefix) && !System.Text.RegularExpressions.Regex.IsMatch(BatchIdPrefix, "^[A-Za-z0-9]{1,4}$"))
            yield return new ValidationResult("A batch id prefix is up to four letters or digits.", [nameof(BatchIdPrefix)]);

        foreach (var code in Codes)
        {
            if (!string.IsNullOrEmpty(code.Code) && !System.Text.RegularExpressions.Regex.IsMatch(code.Code, "^[A-Za-z0-9_]{1,10}$"))
                yield return new ValidationResult($"The code for {code.Key} is up to ten letters, digits or underscores.", [nameof(Codes)]);
        }

        if (Codes.GroupBy(x => x.Key).Any(g => g.Count() > 1))
            yield return new ValidationResult("A code is given twice.", [nameof(Codes)]);
    }
}
