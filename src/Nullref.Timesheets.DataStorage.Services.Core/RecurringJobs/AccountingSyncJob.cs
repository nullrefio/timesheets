using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

/// <summary>Pushes new invoices and payments to the connected accounting system. Does nothing until one is connected.</summary>
[ScopedLifetime]
public class AccountingSyncJob : RecurringJobBase
{
    private readonly IAccountingSyncRunner _runner;

    public AccountingSyncJob(IServiceConfiguration serviceConfiguration, IAccountingSyncRunner runner)
        : base(serviceConfiguration)
    {
        _runner = runner.ThrowIfArgumentNull();
    }

    // Every hour at 15 minutes past.
    public override string CronExpression => "0 15 * * * *";

    public override async Task Process()
    {
        if (!_runner.IsEnabled)
            return;

        var result = await _runner.Run();
        _logger.LogInformation(
            "Accounting sync: {Customers} customers, {Invoices} invoices, {Payments} payments, {Failures} failures.",
            result.Customers, result.Invoices, result.Payments, result.Failures);
    }
}
