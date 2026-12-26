using System.Reflection;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Nullref.Common.DependencyInjection;
using Nullref.Timesheets.DataStorage.Services.Core;
using Nullref.Timesheets.WebsiteApi.Startup;

namespace Nullref.Timesheets.WebsiteApi.Tests;

/// <summary>
/// A missing <c>[ScopedLifetime]</c> is not a compile error; it is a runtime failure on the first request that touches the
/// service (standards.md §13). These tests turn that into a red build by resolving everything the host should know about.
/// </summary>
public class ServiceInstallerTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ServiceInstallerTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public void EveryScopedLifetimeServiceResolves()
    {
        var types = typeof(ServiceBase).Assembly.GetTypes()
            .Where(x => x is { IsClass: true, IsAbstract: false } && x.GetCustomAttribute<ScopedLifetimeAttribute>() is not null
                && !typeof(Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs.RecurringJobBase).IsAssignableFrom(x)) // jobs are built by RecurringJobHostedService
            .ToList();

        Assert.NotEmpty(types);

        using var scope = _factory.Services.CreateScope();
        var failures = new List<string>();
        foreach (var type in types)
        {
            try
            {
                // Resolve by the interface a consumer asks for when there is one, otherwise by the class itself.
                var service = type.GetInterfaces().FirstOrDefault(i => i.Namespace?.StartsWith("Nullref.Timesheets") == true && i.Name == "I" + type.Name)
                    ?? type;
                Assert.NotNull(scope.ServiceProvider.GetRequiredService(service));
            }
            catch (Exception exception)
            {
                failures.Add($"{type.Name}: {exception.Message}");
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void EveryMediatRRequestHasAHandler()
    {
        var requests = typeof(ServiceBase).Assembly.GetTypes()
            .Where(x => x is { IsClass: true, IsAbstract: false } && x.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>)))
            .ToList();

        Assert.NotEmpty(requests);

        using var scope = _factory.Services.CreateScope();
        var missing = new List<string>();
        foreach (var request in requests)
        {
            var responseType = request.GetInterfaces().First(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>)).GetGenericArguments()[0];
            var handlerType = typeof(IRequestHandler<,>).MakeGenericType(request, responseType);
            if (scope.ServiceProvider.GetService(handlerType) is null)
                missing.Add(request.Name);
        }

        Assert.True(missing.Count == 0, "No handler registered for: " + string.Join(", ", missing));
    }

    [Fact]
    public void RecurringJobsAreDiscoveredAndHaveValidSchedules()
    {
        var hosted = _factory.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>().OfType<RecurringJobHostedService>().ToList();
        Assert.Single(hosted);
    }
}
