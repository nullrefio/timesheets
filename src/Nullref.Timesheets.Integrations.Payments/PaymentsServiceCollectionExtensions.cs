using Microsoft.Extensions.DependencyInjection;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;

namespace Nullref.Timesheets.Integrations.Payments;

public static class PaymentsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the (already bound) <c>Stripe</c> and <c>QuickBooks</c> settings and, only when each is configured, its adapter. Without Stripe an invoice is
    /// issued with no payment page; without QuickBooks the Invoices page offers the import files instead of an API sync.
    /// </summary>
    public static IServiceCollection AddPaymentsIntegration(this IServiceCollection services, StripeSettings stripe, QuickBooksSettings quickBooks)
    {
        services.AddSingleton(stripe);
        services.AddSingleton(quickBooks);

        if (stripe.IsConfigured)
        {
            services.AddHttpClient(StripePaymentLinkProvider.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(20));
            services.AddScoped<IPaymentLinkProvider, StripePaymentLinkProvider>();
        }

        // TODO(next-phase): register the QBO app and switch on API sync.
        if (quickBooks.IsConfigured)
        {
            services.AddHttpClient(QuickBooksOnlineSync.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(30));
            services.AddScoped<IAccountingSync, QuickBooksOnlineSync>();
        }

        return services;
    }
}
