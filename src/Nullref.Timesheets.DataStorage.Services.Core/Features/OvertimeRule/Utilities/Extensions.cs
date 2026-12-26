using System.ComponentModel;
using System.Reflection;
using Nullref.Timesheets.DataStorage.Services.Core.Features.OvertimeRule.Models;
using Nullref.Timesheets.Infrastructure.PayEngine;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.OvertimeRule.Utilities;

public static class Extensions
{
    public static OvertimeRuleModel ToModel(this OvertimeRuleConstants rule)
    {
        var example = OvertimeRules.ExampleFor(rule);
        var summary = typeof(OvertimeRuleConstants).GetField(rule.ToString())!.GetCustomAttribute<DescriptionAttribute>()!.Description;

        return new OvertimeRuleModel
        {
            Rule = rule,
            Name = OvertimeRules.NameOf(rule),
            Summary = summary,
            Thresholds = OvertimeRules.Describe(rule).ToList(),
            NeedsPeriodAnchor = OvertimeRules.NeedsPeriodAnchor(rule),
            NeedsMinimumWage = OvertimeRules.NeedsMinimumWage(rule),
            Example = new OvertimeExampleModel
            {
                Description = example.Description,
                RegularPayRate = example.RegularPayRate,
                PriorPeriodRegularMinutes = example.PriorPeriodRegularMinutes,
                Shifts = example.Shifts.Select(s => new OvertimeExampleShiftModel { Day = s.Day, StartHour = s.StartHour, Hours = s.Hours }).ToList(),
                Result = example.Result.Select(r => new OvertimeExampleLineModel { RateType = r.RateType, Minutes = r.Minutes }).ToList(),
            },
        };
    }
}
