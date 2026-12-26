using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.OvertimeRule.Models;

/// <summary>One shift of a worked example: a weekday number (0 is Monday), the hour it starts and its length.</summary>
[ReadOnly(true)]
public class OvertimeExampleShiftModel : AbstractValidatableModel, IModel
{
    [Required]
    [Range(0, 6)]
    public int Day { get; internal set; }

    [Required]
    [Range(0, 23)]
    public int StartHour { get; internal set; }

    [Required]
    [Range(1, 24)]
    public int Hours { get; internal set; }
}

/// <summary>Minutes the engine classified into one rate type.</summary>
[ReadOnly(true)]
public class OvertimeExampleLineModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(RateTypeConstants))]
    public RateTypeConstants RateType { get; internal set; }

    [Required]
    public int Minutes { get; internal set; }
}

/// <summary>A worked example, run through the real pay engine.</summary>
[ReadOnly(true)]
public class OvertimeExampleModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(300)]
    public string Description { get; internal set; } = string.Empty;

    [Required]
    public List<OvertimeExampleShiftModel> Shifts { get; internal set; } = [];

    /// <summary>The regular hourly pay rate the example assumes, for rules that compare it with a wage.</summary>
    [Required]
    public decimal RegularPayRate { get; internal set; }

    /// <summary>For a 14-day period rule: regular minutes the first week of the period already used.</summary>
    [Required]
    public int PriorPeriodRegularMinutes { get; internal set; }

    [Required]
    public List<OvertimeExampleLineModel> Result { get; internal set; } = [];
}

/// <summary>One overtime preset, with its thresholds and a worked example, all written from the definition the engine uses.</summary>
[ReadOnly(true)]
public class OvertimeRuleModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(OvertimeRuleConstants))]
    public OvertimeRuleConstants Rule { get; internal set; }

    [Required]
    [MaxLength(60)]
    public string Name { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string Summary { get; internal set; } = string.Empty;

    [Required]
    public List<string> Thresholds { get; internal set; } = [];

    /// <summary>True for the 8/80 rule: the assignment needs the date its 14-day period starts.</summary>
    [Required]
    public bool NeedsPeriodAnchor { get; internal set; }

    /// <summary>True for the Nevada rule: it compares the regular rate with the Nevada minimum wage.</summary>
    [Required]
    public bool NeedsMinimumWage { get; internal set; }

    [Required]
    public OvertimeExampleModel Example { get; internal set; } = new();
}

/// <summary>The preset a facility's state starts with, and why.</summary>
[ReadOnly(true)]
public class OvertimeDefaultModel : AbstractValidatableModel, IModel
{
    [MaxLength(2)]
    public string? State { get; internal set; }

    [Required]
    [EnumDataType(typeof(OvertimeRuleConstants))]
    public OvertimeRuleConstants Rule { get; internal set; }

    [Required]
    [MaxLength(500)]
    public string Reason { get; internal set; } = string.Empty;
}
