using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;

namespace Nullref.Timesheets.Integrations.Payments;

/// <summary>
/// Pushes customers, invoices and payments to QuickBooks Online over its REST API with OAuth 2. The refresh token rotates on every use, so the new one
/// is stored (<see cref="IAccountingConnectionStore"/>) before the access token is used; with nothing stored the configured token seeds it.
/// </summary>
/// <remarks>
/// Every invoice line goes to one service item (<c>Staffing Services</c>, created on first use under the first income account) with the line's
/// quantity and rate; the accountant can remap items in QuickBooks. A payment is linked to its invoice so the invoice shows paid there.
/// </remarks>
public sealed class QuickBooksOnlineSync : IAccountingSync
{
    public const string HttpClientName = "quickbooks";
    public const string ProviderName = "QuickBooksOnline";
    private const string MinorVersion = "75";
    private const string ItemName = "Staffing Services";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly QuickBooksSettings _settings;
    private readonly IAccountingConnectionStore _store;
    private readonly ILogger<QuickBooksOnlineSync> _logger;

    private string? _accessToken;
    private string? _realmId;
    private string? _itemId;

    public QuickBooksOnlineSync(IHttpClientFactory httpClientFactory, QuickBooksSettings settings, IAccountingConnectionStore store, ILogger<QuickBooksOnlineSync> logger)
    {
        _httpClientFactory = httpClientFactory;
        _settings = settings;
        _store = store;
        _logger = logger;
    }

    public string Provider => ProviderName;

    public async Task<string> EnsureCustomer(AccountingCustomer customer, CancellationToken cancellationToken = default)
    {
        var found = await Query($"select Id from Customer where DisplayName = '{Escape(customer.Name)}'", cancellationToken);
        if (found?["Customer"]?.AsArray().FirstOrDefault()?["Id"]?.GetValue<string>() is { } id)
            return id;

        var body = new JsonObject { ["DisplayName"] = customer.Name };
        if (!string.IsNullOrWhiteSpace(customer.Email))
            body["PrimaryEmailAddr"] = new JsonObject { ["Address"] = customer.Email };

        var created = await Post("customer", body, cancellationToken);
        return created["Customer"]!["Id"]!.GetValue<string>();
    }

    public async Task<string> CreateInvoice(AccountingInvoice invoice, CancellationToken cancellationToken = default)
    {
        var item = await EnsureItem(cancellationToken);
        var lines = new JsonArray();
        foreach (var line in invoice.Lines)
        {
            lines.Add(new JsonObject
            {
                ["DetailType"] = "SalesItemLineDetail",
                ["Amount"] = line.Amount,
                ["Description"] = line.Description,
                ["SalesItemLineDetail"] = new JsonObject
                {
                    ["ItemRef"] = new JsonObject { ["value"] = item },
                    ["Qty"] = line.Quantity,
                    ["UnitPrice"] = line.UnitPrice,
                },
            });
        }

        var body = new JsonObject
        {
            ["DocNumber"] = invoice.Number,
            ["CustomerRef"] = new JsonObject { ["value"] = invoice.CustomerId },
            ["TxnDate"] = invoice.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["Line"] = lines,
        };
        if (invoice.DueDate is { } due)
            body["DueDate"] = due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (!string.IsNullOrWhiteSpace(invoice.Memo))
            body["CustomerMemo"] = new JsonObject { ["value"] = invoice.Memo };

        var created = await Post("invoice", body, cancellationToken);
        return created["Invoice"]!["Id"]!.GetValue<string>();
    }

    public async Task<string> CreatePayment(AccountingPayment payment, CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["CustomerRef"] = new JsonObject { ["value"] = payment.CustomerId },
            ["TotalAmt"] = payment.Amount,
            ["TxnDate"] = payment.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["Line"] = new JsonArray(new JsonObject
            {
                ["Amount"] = payment.Amount,
                ["LinkedTxn"] = new JsonArray(new JsonObject { ["TxnId"] = payment.InvoiceExternalId, ["TxnType"] = "Invoice" }),
            }),
        };
        if (!string.IsNullOrWhiteSpace(payment.Reference))
            body["PaymentRefNum"] = payment.Reference.Length > 21 ? payment.Reference[..21] : payment.Reference;

        var created = await Post("payment", body, cancellationToken);
        return created["Payment"]!["Id"]!.GetValue<string>();
    }

    private async Task<string> EnsureItem(CancellationToken cancellationToken)
    {
        if (_itemId is not null)
            return _itemId;

        var found = await Query($"select Id from Item where Name = '{ItemName}'", cancellationToken);
        if (found?["Item"]?.AsArray().FirstOrDefault()?["Id"]?.GetValue<string>() is { } id)
            return _itemId = id;

        var accounts = await Query("select Id from Account where AccountType = 'Income' maxresults 1", cancellationToken);
        var income = accounts?["Account"]?.AsArray().FirstOrDefault()?["Id"]?.GetValue<string>()
            ?? throw new InvalidOperationException("QuickBooks has no income account to book the invoices to.");

        var created = await Post("item", new JsonObject
        {
            ["Name"] = ItemName,
            ["Type"] = "Service",
            ["IncomeAccountRef"] = new JsonObject { ["value"] = income },
        }, cancellationToken);
        return _itemId = created["Item"]!["Id"]!.GetValue<string>();
    }

    private async Task<JsonNode?> Query(string sql, CancellationToken cancellationToken)
    {
        var text = await Send(HttpMethod.Get, $"query?query={Uri.EscapeDataString(sql)}", null, cancellationToken);
        return JsonNode.Parse(text)?["QueryResponse"];
    }

    private async Task<JsonNode> Post(string path, JsonObject body, CancellationToken cancellationToken)
        => JsonNode.Parse(await Send(HttpMethod.Post, path, body, cancellationToken))!;

    private async Task<string> Send(HttpMethod method, string path, JsonObject? body, CancellationToken cancellationToken)
    {
        await EnsureAccessToken(cancellationToken);

        var separator = path.Contains('?') ? '&' : '?';
        var url = new Uri($"{_settings.BaseUrl.TrimEnd('/')}/v3/company/{Uri.EscapeDataString(_realmId!)}/{path}{separator}minorversion={MinorVersion}");
        using var message = new HttpRequestMessage(method, url);
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (body is not null)
            message.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");

        using var response = await _httpClientFactory.CreateClient(HttpClientName).SendAsync(message, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("QuickBooks answered {Status} for {Path}: {Body}", (int)response.StatusCode, path, text);
            throw new InvalidOperationException($"QuickBooks answered {(int)response.StatusCode}.");
        }

        return text;
    }

    private async Task EnsureAccessToken(CancellationToken cancellationToken)
    {
        if (_accessToken is not null)
            return;

        var state = await _store.Get(ProviderName);
        var refresh = state?.RefreshToken ?? _settings.RefreshToken;
        _realmId = state?.RealmId ?? _settings.RealmId;
        if (string.IsNullOrWhiteSpace(refresh))
            throw new InvalidOperationException("QuickBooks is not connected: there is no refresh token.");

        using var message = new HttpRequestMessage(HttpMethod.Post, _settings.TokenUrl)
        {
            Content = new FormUrlEncodedContent(
            [
                new KeyValuePair<string, string>("grant_type", "refresh_token"),
                new KeyValuePair<string, string>("refresh_token", refresh),
            ]),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_settings.ClientId}:{_settings.ClientSecret}")));
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await _httpClientFactory.CreateClient(HttpClientName).SendAsync(message, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("QuickBooks refused the token refresh with {Status}", (int)response.StatusCode);
            throw new InvalidOperationException($"QuickBooks refused the token refresh ({(int)response.StatusCode}). Authorise the app again.");
        }

        using var document = JsonDocument.Parse(text);
        var access = document.RootElement.GetProperty("access_token").GetString()!;
        var rotated = document.RootElement.TryGetProperty("refresh_token", out var next) ? next.GetString() : null;

        // The old refresh token stops working once the new one is issued, so keep the new one before anything else can fail.
        if (!string.IsNullOrEmpty(rotated))
            await _store.Save(ProviderName, _realmId, rotated);

        _accessToken = access;
    }

    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("'", "\\'");
}
