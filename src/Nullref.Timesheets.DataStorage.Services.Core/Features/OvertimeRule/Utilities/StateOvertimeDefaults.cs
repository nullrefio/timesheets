using Nullref.Timesheets.Infrastructure.PayEngine;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.OvertimeRule.Utilities;

/// <summary>
/// The overtime preset a new or imported assignment starts with, from the facility's state (step 36). A <c>state_overtime_default</c> row replaces the
/// built-in default for its state; a state with neither gets the federal weekly rule. Staff can always choose another rule on the assignment, and
/// the choice is recorded in its history.
/// </summary>
public static class StateOvertimeDefaults
{
    /// <summary>The states whose own rule is built in. Every other state gets <see cref="OvertimeRuleConstants.Weekly40"/>.</summary>
    private static readonly Dictionary<string, (OvertimeRuleConstants Rule, string Reason)> BuiltIn = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CA"] = (OvertimeRuleConstants.CaliforniaDaily, "California (Labor Code section 510): overtime over 8 hours in a day, double time over 12, the seventh consecutive day, and over 40 hours in a week."),
        ["AK"] = (OvertimeRuleConstants.AlaskaDaily, "Alaska (AS 23.10.060): overtime over 8 hours in a day and over 40 in a week. The state rule does not cover a hospital employee who provides medical services; choose Weekly 40 for those."),
        ["CO"] = (OvertimeRuleConstants.ColoradoDaily, "Colorado (COMPS Order, rule 4): overtime over 12 hours in a day, over 12 consecutive hours, and over 40 in a week."),
        ["NV"] = (OvertimeRuleConstants.NevadaDaily, "Nevada (NRS 608.018): overtime over 8 hours in a day when paid under 1.5 times the minimum wage, otherwise over 40 in a week."),
    };

    /// <summary>The built-in rule for a state, ignoring any <c>state_overtime_default</c> row. Demo data uses it to place its assignments.</summary>
    public static OvertimeRuleConstants BuiltInRule(string? state)
        => Normalise(state) is { } code && BuiltIn.TryGetValue(code, out var builtIn) ? builtIn.Rule : OvertimeRuleConstants.Weekly40;

    public static string? Normalise(string? state) => string.IsNullOrWhiteSpace(state) ? null : state.Trim().ToUpperInvariant();

    /// <summary>The rule and the reason for it, for a facility in <paramref name="state"/>.</summary>
    public static async Task<(OvertimeRuleConstants Rule, string Reason)> Resolve(DataContext context, string? state)
    {
        var code = Normalise(state);
        if (code is null)
            return (OvertimeRuleConstants.Weekly40, "The facility has no state on file, so the federal weekly rule (over 40 hours in a week) applies.");

        var row = await context.StateOvertimeDefault.AsNoTracking().FirstOrDefaultAsync(x => x.State == code);
        if (row is not null)
            return (row.Rule, string.IsNullOrWhiteSpace(row.Note) ? $"Set for {code}: {OvertimeRules.NameOf(row.Rule)}." : row.Note);

        if (BuiltIn.TryGetValue(code, out var builtIn))
            return builtIn;

        return (OvertimeRuleConstants.Weekly40, $"No daily overtime rule is on file for {code}, so the federal weekly rule (over 40 hours in a week) applies.");
    }
}
