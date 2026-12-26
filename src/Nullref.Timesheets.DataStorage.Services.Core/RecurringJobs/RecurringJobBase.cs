namespace Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

/// <summary>
/// A scheduled piece of work. The platform feed has no scheduler package, so a job here is a plain scoped
/// service that declares when it should run; the API host (step 12) runs every job on a
/// <c>PeriodicTimer</c>-based hosted service in a fresh DI scope and calls <see cref="Process"/>.
/// </summary>
/// <remarks>
/// The system is single-tenant, so there is no per-tenant fan-out: a job does its work directly through
/// services. <see cref="CronExpression"/> is documentation plus the contract for a real scheduler; the
/// hosted service honours it as a daily/hourly hint only (cron times are UTC).
/// </remarks>
public abstract class RecurringJobBase : ServiceBase
{
    protected RecurringJobBase(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    /// <summary>Six-field cron (seconds first), UTC. Comment the schedule in plain words on the override.</summary>
    public abstract string CronExpression { get; }

    public abstract Task Process();
}
