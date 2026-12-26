using System.ComponentModel;
using System.Reflection;
using Nullref.Timesheets.DataStorage.Services.Core.Features.OvertimeRule.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.OvertimeRule.Utilities;
using Nullref.Timesheets.Infrastructure.PayEngine;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.OvertimeRule.Services;

public interface IOvertimeRuleService
{
    [QueryMethod]
    Task<List<OvertimeRuleModel>> List();
    [QueryMethod]
    Task<OvertimeDefaultModel> Default(string? state);
}

/// <summary>
/// The overtime presets as the engine defines them, and the preset a facility's state starts with. Nothing here is typed twice: thresholds and the
/// worked examples are built by <see cref="OvertimeRules"/> from the same <see cref="OvertimeRuleDefinition"/> the pay engine runs.
/// </summary>
[ScopedLifetime]
public class OvertimeRuleService : ServiceBase, IOvertimeRuleService
{
    public OvertimeRuleService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    /// <summary>The catalog is public information, shown on the signed-out Pay rules page, so it needs no permission.</summary>
    public Task<List<OvertimeRuleModel>> List()
        => Task.FromResult(OvertimeRules.Presets.Select(x => x.ToModel()).ToList());

    public async Task<OvertimeDefaultModel> Default(string? state)
    {
        await GetCaller();
        var (rule, reason) = await StateOvertimeDefaults.Resolve(_context, state);
        return new OvertimeDefaultModel { State = StateOvertimeDefaults.Normalise(state), Rule = rule, Reason = reason };
    }
}
