using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Models;

public class SaveRateLineModel : IValidatableObject, IModel
{
    [Required]
    [EnumDataType(typeof(RateTypeConstants))]
    public RateTypeConstants RateType { get; set; }

    [Range(0, 100000)]
    public decimal PayRate { get; set; }

    [Range(0, 100000)]
    public decimal BillRate { get; set; }

    /// <summary>Required for a stipend rate type (Day or Week); ignored for every other type.</summary>
    [EnumDataType(typeof(StipendUnitConstants))]
    public StipendUnitConstants? StipendUnit { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (RateType == RateTypeConstants.Unknown)
            yield return new ValidationResult("Choose a rate type.", [nameof(RateType)]);

        if (Nullref.Timesheets.Infrastructure.PayEngine.PayCalculator.IsStipend(RateType) && StipendUnit is not (StipendUnitConstants.Day or StipendUnitConstants.Week))
            yield return new ValidationResult("Choose whether the stipend is paid per day or per week.", [nameof(StipendUnit)]);

        if (decimal.Round(PayRate, 2) != PayRate)
            yield return new ValidationResult("Rates have at most two decimal places.", [nameof(PayRate)]);

        if (decimal.Round(BillRate, 2) != BillRate)
            yield return new ValidationResult("Rates have at most two decimal places.", [nameof(BillRate)]);
    }
}

public class SaveRateCardModel : IValidatableObject, IModel
{
    [MaxLength(DbEntity.RateCard.MaxLengthValues.Name)]
    [AutoTrim]
    public string? Name { get; set; }

    [Required]
    [LocalDateRange]
    public LocalDate EffectiveFrom { get; set; }

    [LocalDateRange]
    public LocalDate? EffectiveTo { get; set; }

    /// <summary>One line per rate type; <c>Regular</c> is required.</summary>
    [Required]
    [MinLength(1)]
    public List<SaveRateLineModel> Lines { get; set; } = [];

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (EffectiveTo is not null && EffectiveTo < EffectiveFrom)
            yield return new ValidationResult("The end date is before the start date.", [nameof(EffectiveTo)]);

        if (Lines.GroupBy(x => x.RateType).Any(g => g.Count() > 1))
            yield return new ValidationResult("A rate type can appear only once on a card.", [nameof(Lines)]);

        if (!Lines.Any(x => x.RateType == RateTypeConstants.Regular))
            yield return new ValidationResult("A rate card needs a Regular rate.", [nameof(Lines)]);
    }
}
