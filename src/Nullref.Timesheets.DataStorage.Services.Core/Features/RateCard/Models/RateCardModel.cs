using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Models;

/// <summary>
/// One rate of a rate card. Rates the caller may not see are null: a clinician never receives
/// <see cref="BillRate"/>, a facility approver never receives <see cref="PayRate"/>.
/// </summary>
[ReadOnly(true)]
public class RateLineModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(RateTypeConstants))]
    public RateTypeConstants RateType { get; internal set; }

    /// <summary>Per hour (or per flat unit for flat shifts). Null when the caller cannot see pay rates.</summary>
    public decimal? PayRate { get; internal set; }

    /// <summary>Per hour (or per flat unit for flat shifts). Null when the caller cannot see bill rates.</summary>
    public decimal? BillRate { get; internal set; }

    /// <summary>For a stipend rate type: whether the rate is per worked day or per week. Null for every other type.</summary>
    [EnumDataType(typeof(StipendUnitConstants))]
    public StipendUnitConstants? StipendUnit { get; internal set; }
}

/// <summary>The rates in force for an assignment from <see cref="EffectiveFrom"/> to <see cref="EffectiveTo"/>.</summary>
[ReadOnly(true)]
public class RateCardModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid RateCardId { get; internal set; }

    [Required]
    public Guid AssignmentId { get; internal set; }

    [MaxLength(DbEntity.RateCard.MaxLengthValues.Name)]
    public string? Name { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate EffectiveFrom { get; internal set; }

    /// <summary>Null means open-ended.</summary>
    [LocalDateRange]
    public LocalDate? EffectiveTo { get; internal set; }

    [Required]
    public List<RateLineModel> Lines { get; internal set; } = [];
}
