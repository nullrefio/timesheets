using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;

namespace Nullref.Timesheets.Integrations.Payments.Tests;

public class PaymentsTests
{
    private sealed class Recorded(HttpMethod method, string url, string? body, string? authorization, IReadOnlyDictionary<string, string> headers)
    {
        public HttpMethod Method { get; } = method;
        public string Url { get; } = url;
        public string? Body { get; } = body;
        public string? Authorization { get; } = authorization;
        public IReadOnlyDictionary<string, string> Headers { get; } = headers;
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, string?, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<Recorded> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new Recorded(request.Method, request.RequestUri!.ToString(), body, request.Headers.Authorization?.ToString(), request.Headers.ToDictionary(x => x.Key, x => string.Join(",", x.Value))));
            return respond(request, body);
        }
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }

    private sealed class MemoryStore : IAccountingConnectionStore
    {
        public AccountingConnectionState? State { get; set; }

        public Task<AccountingConnectionState?> Get(string provider) => Task.FromResult(State);

        public Task Save(string provider, string realmId, string refreshToken)
        {
            State = new AccountingConnectionState(realmId, refreshToken);
            return Task.CompletedTask;
        }
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK)
        => new(status) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    // ---- Stripe ------------------------------------------------------------------------------------------------------------

    private static readonly StripeSettings Stripe = new() { SecretKey = "sk_test_123", BaseUrl = "https://stripe.example.test" };

    private static StripePaymentLinkProvider Provider(FakeHandler handler)
        => new(new Factory(handler), Stripe, NullLogger<StripePaymentLinkProvider>.Instance);

    [Fact]
    public async Task Stripe_MakesAPriceThenALinkCarryingTheInvoiceId()
    {
        var handler = new FakeHandler((request, _) => request.RequestUri!.AbsolutePath.EndsWith("prices")
            ? Json("""{"id":"price_1"}""")
            : Json("""{"id":"plink_1","url":"https://buy.stripe.test/abc"}"""));
        var invoiceId = Guid.NewGuid();

        var link = await Provider(handler).Create(new PaymentLinkRequest(invoiceId, "INV-2026-00007", "Mercy General", 2600.50m, "ap@example.test"));

        Assert.Equal(new PaymentLink("plink_1", "https://buy.stripe.test/abc"), link);
        Assert.Equal(2, handler.Requests.Count);
        var price = handler.Requests[0];
        Assert.Equal("https://stripe.example.test/v1/prices", price.Url);
        Assert.Equal("Bearer sk_test_123", price.Authorization);
        Assert.Contains("unit_amount=260050", price.Body);
        Assert.Contains("currency=usd", price.Body);
        Assert.Contains("Idempotency-Key", price.Headers.Keys);
        var plink = handler.Requests[1];
        Assert.Equal("https://stripe.example.test/v1/payment_links", plink.Url);
        Assert.Contains("line_items%5B0%5D%5Bprice%5D=price_1", plink.Body);
        Assert.Contains("payment_method_types%5B0%5D=card", plink.Body);
        Assert.Contains("payment_method_types%5B1%5D=us_bank_account", plink.Body);
        Assert.Contains($"metadata%5Binvoice_id%5D={invoiceId}", plink.Body);
    }

    [Fact]
    public async Task Stripe_NothingToPay_MakesNoRequest()
    {
        var handler = new FakeHandler((_, _) => Json("{}"));

        Assert.Null(await Provider(handler).Create(new PaymentLinkRequest(Guid.NewGuid(), "INV-1", "F", 0m, null)));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Stripe_AnErrorAnswer_Throws()
    {
        var handler = new FakeHandler((_, _) => Json("""{"error":{"message":"bad key"}}""", HttpStatusCode.Unauthorized));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Provider(handler).Create(new PaymentLinkRequest(Guid.NewGuid(), "INV-1", "F", 10m, null)));
    }

    // ---- QuickBooks Online -------------------------------------------------------------------------------------------------

    private static readonly QuickBooksSettings QuickBooks = new()
    {
        ClientId = "client", ClientSecret = "secret", RealmId = "9130", RefreshToken = "seed-refresh",
        BaseUrl = "https://qbo.example.test", TokenUrl = "https://oauth.example.test/token",
    };

    private static HttpResponseMessage Qbo(HttpRequestMessage request, string? body)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (request.RequestUri.Host == "oauth.example.test")
            return Json("""{"access_token":"access-1","refresh_token":"rotated-refresh","expires_in":3600}""");
        if (path.EndsWith("/query"))
        {
            var query = Uri.UnescapeDataString(request.RequestUri.Query);
            if (query.Contains("from Customer")) return Json("""{"QueryResponse":{}}""");
            if (query.Contains("from Item")) return Json("""{"QueryResponse":{}}""");
            return Json("""{"QueryResponse":{"Account":[{"Id":"79"}]}}""");
        }

        return path.EndsWith("/customer") ? Json("""{"Customer":{"Id":"58"}}""")
            : path.EndsWith("/item") ? Json("""{"Item":{"Id":"12"}}""")
            : path.EndsWith("/invoice") ? Json("""{"Invoice":{"Id":"147"}}""")
            : Json("""{"Payment":{"Id":"201"}}""");
    }

    private static (QuickBooksOnlineSync Sync, FakeHandler Handler, MemoryStore Store) Quick(Func<HttpRequestMessage, string?, HttpResponseMessage>? respond = null)
    {
        var handler = new FakeHandler(respond ?? Qbo);
        var store = new MemoryStore();
        return (new QuickBooksOnlineSync(new Factory(handler), QuickBooks, store, NullLogger<QuickBooksOnlineSync>.Instance), handler, store);
    }

    [Fact]
    public async Task QuickBooks_RefreshesTheToken_KeepsTheRotatedOne_AndCreatesTheCustomer()
    {
        var (sync, handler, store) = Quick();

        var id = await sync.EnsureCustomer(new AccountingCustomer("O'Brien Medical", "ap@example.test", null));

        Assert.Equal("58", id);
        var token = handler.Requests[0];
        Assert.Equal("https://oauth.example.test/token", token.Url);
        Assert.Equal("Basic " + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("client:secret")), token.Authorization);
        Assert.Contains("refresh_token=seed-refresh", token.Body);
        Assert.Equal(new AccountingConnectionState("9130", "rotated-refresh"), store.State);
        var query = handler.Requests[1];
        Assert.Equal("Bearer access-1", query.Authorization);
        Assert.Contains("/v3/company/9130/query", query.Url);
        Assert.Contains("DisplayName = 'O\\'Brien Medical'", Uri.UnescapeDataString(query.Url));
        using var created = JsonDocument.Parse(handler.Requests[2].Body!);
        Assert.Equal("O'Brien Medical", created.RootElement.GetProperty("DisplayName").GetString());
        Assert.Equal("ap@example.test", created.RootElement.GetProperty("PrimaryEmailAddr").GetProperty("Address").GetString());
    }

    [Fact]
    public async Task QuickBooks_ReusesAFoundCustomer_AndTheStoredRefreshToken()
    {
        var (sync, handler, store) = Quick((request, body) => request.RequestUri!.AbsolutePath.EndsWith("/query")
            ? Json("""{"QueryResponse":{"Customer":[{"Id":"77"}]}}""")
            : Qbo(request, body));
        store.State = new AccountingConnectionState("5555", "stored-refresh");

        var id = await sync.EnsureCustomer(new AccountingCustomer("Mercy", null, null));

        Assert.Equal("77", id);
        Assert.Contains("refresh_token=stored-refresh", handler.Requests[0].Body);
        Assert.Contains("/v3/company/5555/", handler.Requests[1].Url);
        Assert.DoesNotContain(handler.Requests, x => x.Url.EndsWith("/customer?minorversion=75"));
    }

    [Fact]
    public async Task QuickBooks_CreatesTheServiceItemOnce_AndTheInvoiceWithItsLines()
    {
        var (sync, handler, _) = Quick();

        var id = await sync.CreateInvoice(new AccountingInvoice(
            "INV-2026-00001", "58", new DateOnly(2026, 10, 14), new DateOnly(2026, 11, 13), "Thank you",
            [new AccountingInvoiceLine("RN, Oct 5", 40m, 65m, 2600m), new AccountingInvoiceLine("Mileage", 1m, 30m, 30m)]));
        await sync.CreateInvoice(new AccountingInvoice("INV-2026-00002", "58", new DateOnly(2026, 10, 14), null, null, [new AccountingInvoiceLine("RN", 1m, 10m, 10m)]));

        Assert.Equal("147", id);
        Assert.Single(handler.Requests, x => x.Url.Contains("/item?"));
        var posts = handler.Requests.Where(x => x.Url.Contains("/invoice?")).ToList();
        Assert.Equal(2, posts.Count);
        using var body = JsonDocument.Parse(posts[0].Body!);
        var root = body.RootElement;
        Assert.Equal("INV-2026-00001", root.GetProperty("DocNumber").GetString());
        Assert.Equal("58", root.GetProperty("CustomerRef").GetProperty("value").GetString());
        Assert.Equal("2026-10-14", root.GetProperty("TxnDate").GetString());
        Assert.Equal("2026-11-13", root.GetProperty("DueDate").GetString());
        Assert.Equal("Thank you", root.GetProperty("CustomerMemo").GetProperty("value").GetString());
        var first = root.GetProperty("Line")[0];
        Assert.Equal("SalesItemLineDetail", first.GetProperty("DetailType").GetString());
        Assert.Equal(2600m, first.GetProperty("Amount").GetDecimal());
        Assert.Equal(40m, first.GetProperty("SalesItemLineDetail").GetProperty("Qty").GetDecimal());
        Assert.Equal("12", first.GetProperty("SalesItemLineDetail").GetProperty("ItemRef").GetProperty("value").GetString());
        using var second = JsonDocument.Parse(posts[1].Body!);
        Assert.False(second.RootElement.TryGetProperty("DueDate", out _));
    }

    [Fact]
    public async Task QuickBooks_LinksAPaymentToItsInvoice()
    {
        var (sync, handler, _) = Quick();

        var id = await sync.CreatePayment(new AccountingPayment("147", "58", 500m, new DateOnly(2026, 10, 20), "Check 4417 with a very long reference number"));

        Assert.Equal("201", id);
        using var body = JsonDocument.Parse(handler.Requests.Last().Body!);
        var root = body.RootElement;
        Assert.Equal(500m, root.GetProperty("TotalAmt").GetDecimal());
        Assert.Equal(21, root.GetProperty("PaymentRefNum").GetString()!.Length);
        var linked = root.GetProperty("Line")[0].GetProperty("LinkedTxn")[0];
        Assert.Equal("147", linked.GetProperty("TxnId").GetString());
        Assert.Equal("Invoice", linked.GetProperty("TxnType").GetString());
    }

    [Fact]
    public async Task QuickBooks_ARefusedRefresh_OrAnErrorAnswer_Throws()
    {
        var (refused, _, _) = Quick((_, _) => Json("""{"error":"invalid_grant"}""", HttpStatusCode.BadRequest));
        await Assert.ThrowsAsync<InvalidOperationException>(() => refused.EnsureCustomer(new AccountingCustomer("F", null, null)));

        var (failing, _, _) = Quick((request, body) => request.RequestUri!.Host == "oauth.example.test" ? Qbo(request, body) : Json("{}", HttpStatusCode.InternalServerError));
        await Assert.ThrowsAsync<InvalidOperationException>(() => failing.EnsureCustomer(new AccountingCustomer("F", null, null)));
    }

    [Fact]
    public async Task QuickBooks_WithNoRefreshToken_SaysItIsNotConnected()
    {
        var handler = new FakeHandler(Qbo);
        var sync = new QuickBooksOnlineSync(new Factory(handler), new QuickBooksSettings { ClientId = "c", ClientSecret = "s", RealmId = "1" }, new MemoryStore(), NullLogger<QuickBooksOnlineSync>.Instance);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => sync.EnsureCustomer(new AccountingCustomer("F", null, null)));

        Assert.Contains("not connected", error.Message);
        Assert.Empty(handler.Requests);
    }

    // ---- registration ------------------------------------------------------------------------------------------------------

    [Fact]
    public void Registration_AddsAnAdapterOnlyWhenItIsConfigured()
    {
        var none = new ServiceCollection().AddPaymentsIntegration(new StripeSettings(), new QuickBooksSettings());
        var both = new ServiceCollection().AddPaymentsIntegration(Stripe, QuickBooks);

        Assert.DoesNotContain(none, x => x.ServiceType == typeof(IPaymentLinkProvider));
        Assert.DoesNotContain(none, x => x.ServiceType == typeof(IAccountingSync));
        Assert.Contains(both, x => x.ServiceType == typeof(IPaymentLinkProvider) && x.ImplementationType == typeof(StripePaymentLinkProvider));
        Assert.Contains(both, x => x.ServiceType == typeof(IAccountingSync) && x.ImplementationType == typeof(QuickBooksOnlineSync));
    }
}
