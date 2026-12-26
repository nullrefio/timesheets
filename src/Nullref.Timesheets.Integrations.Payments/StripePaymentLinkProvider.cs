using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;

namespace Nullref.Timesheets.Integrations.Payments;

/// <summary>
/// Makes a Stripe Payment Link for an invoice (card and ACH bank debit): a one-off price for the amount due, then a link to it carrying the invoice's id
/// as metadata, which comes back on the webhook. Plain <see cref="HttpClient"/> against the REST API, no SDK. The idempotency keys make issuing the same
/// invoice twice in a day reuse the same link.
/// </summary>
public sealed class StripePaymentLinkProvider : IPaymentLinkProvider
{
    public const string HttpClientName = "stripe";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly StripeSettings _settings;
    private readonly ILogger<StripePaymentLinkProvider> _logger;

    public StripePaymentLinkProvider(IHttpClientFactory httpClientFactory, StripeSettings settings, ILogger<StripePaymentLinkProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _settings = settings;
        _logger = logger;
    }

    public async Task<PaymentLink?> Create(PaymentLinkRequest request, CancellationToken cancellationToken = default)
    {
        var cents = (long)decimal.Round(request.AmountDue * 100m, 0, MidpointRounding.AwayFromZero);
        if (cents <= 0)
            return null;

        var key = $"{request.InvoiceId:N}-{cents}";
        var price = await Post("v1/prices", $"price-{key}",
        [
            new("currency", "usd"),
            new("unit_amount", cents.ToString(CultureInfo.InvariantCulture)),
            new("product_data[name]", $"Invoice {request.InvoiceNumber} - {request.FacilityName}"),
        ], cancellationToken);

        var link = await Post("v1/payment_links", $"link-{key}",
        [
            new("line_items[0][price]", price.GetProperty("id").GetString()!),
            new("line_items[0][quantity]", "1"),
            new("payment_method_types[0]", "card"),
            new("payment_method_types[1]", "us_bank_account"),
            new("metadata[invoice_id]", request.InvoiceId.ToString()),
            new("metadata[invoice_number]", request.InvoiceNumber),
            new("payment_intent_data[metadata][invoice_id]", request.InvoiceId.ToString()),
        ], cancellationToken);

        return new PaymentLink(link.GetProperty("id").GetString()!, link.GetProperty("url").GetString()!);
    }

    private async Task<JsonElement> Post(string path, string idempotencyKey, List<KeyValuePair<string, string>> form, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(_settings.BaseUrl.TrimEnd('/') + "/"), path))
        {
            Content = new FormUrlEncodedContent(form),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.SecretKey);
        message.Headers.Add("Idempotency-Key", idempotencyKey);

        using var response = await _httpClientFactory.CreateClient(HttpClientName).SendAsync(message, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Stripe answered {Status} for {Path}: {Body}", (int)response.StatusCode, path, text);
            throw new InvalidOperationException($"Stripe answered {(int)response.StatusCode}.");
        }

        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }
}
