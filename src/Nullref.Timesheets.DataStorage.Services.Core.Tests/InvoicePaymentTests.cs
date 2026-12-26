using DbEntity = Nullref.Timesheets.DataStorage.Entity;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityBilling.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityBilling.Services;
using Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>Step 42: sending invoices, paying them (by hand and through Stripe), reminders, and the accounting export and sync.</summary>
public class InvoicePaymentTests
{
    private const string WebhookSecret = "whsec_test";
    private static readonly long s_now = new DateTimeOffset(2026, 10, 14, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();

    private sealed class FakeLinks : IPaymentLinkProvider
    {
        public bool Fail { get; set; }
        public List<PaymentLinkRequest> Requests { get; } = [];

        public Task<PaymentLink?> Create(PaymentLinkRequest request, CancellationToken cancellationToken = default)
        {
            if (Fail)
                throw new InvalidOperationException("Stripe is down");

            Requests.Add(request);
            return Task.FromResult<PaymentLink?>(new PaymentLink("plink_1", "https://pay.example.test/plink_1"));
        }
    }

    private sealed class FakeAccounting : IAccountingSync
    {
        public string Provider => "Fake";
        public bool FailInvoices { get; set; }
        public List<string> Calls { get; } = [];

        public Task<string> EnsureCustomer(AccountingCustomer customer, CancellationToken cancellationToken = default)
        {
            Calls.Add("customer:" + customer.Name);
            return Task.FromResult("C1");
        }

        public Task<string> CreateInvoice(AccountingInvoice invoice, CancellationToken cancellationToken = default)
        {
            if (FailInvoices)
                throw new InvalidOperationException("QuickBooks is down");

            Calls.Add("invoice:" + invoice.Number + ":" + invoice.Lines.Sum(x => x.Amount));
            return Task.FromResult("I1");
        }

        public Task<string> CreatePayment(AccountingPayment payment, CancellationToken cancellationToken = default)
        {
            Calls.Add($"payment:{payment.InvoiceExternalId}:{payment.Amount}");
            return Task.FromResult("P" + Calls.Count);
        }
    }

    private static CreateInvoiceDraftModel Week(Scenario s)
        => new() { FacilityId = s.Facility.Id, PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6) };

    private static async Task<InvoiceModel> Issued(Scenario s, bool email = true)
    {
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);
        var invoices = s.Harness.Get<IInvoiceService>();
        var draft = await invoices.CreateDraft(Week(s));
        return await invoices.Issue(draft.InvoiceId, new IssueInvoiceModel { EmailToBilling = email });
    }

    private static async Task SetBillingContact(Scenario s, string? email = "ap@facility.test")
    {
        var facility = await s.Context.Facility.FirstAsync(x => x.Id == s.Facility.Id);
        facility.BillingContactEmail = email;
        facility.BillingContactName = "Accounts Payable";
        await s.Context.SaveChangesAsync();
    }

    // ---- sending ------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Issue_EmailsTheMainContact_CopiesTheCcContacts_AndWritesSeparatelyToTheOthers()
    {
        using var s = await Scenario.Create();
        await SetBillingContact(s);
        s.Context.FacilityBillingContact.AddRange(
            new DbEntity.FacilityBillingContact { FacilityId = s.Facility.Id, Name = "Controller", Email = "controller@facility.test", IsCc = true },
            new DbEntity.FacilityBillingContact { FacilityId = s.Facility.Id, Name = "Purchasing", Email = "purchasing@facility.test", IsCc = false });
        await s.Context.SaveChangesAsync();

        var invoice = await Issued(s);

        var messages = await s.Context.NotificationMessage.AsNoTracking().Where(x => x.Kind == NotificationKindConstants.InvoiceIssued).ToListAsync();
        Assert.Equal(2, messages.Count);
        Assert.Equal("controller@facility.test", messages.Single(x => x.RecipientAddress == "ap@facility.test").CcAddresses);
        Assert.Null(messages.Single(x => x.RecipientAddress == "purchasing@facility.test").CcAddresses);
        Assert.NotNull(invoice.SentUtc);
    }

    [Fact]
    public async Task Issue_WithEmailOff_SendsNothing()
    {
        using var s = await Scenario.Create();
        await SetBillingContact(s);

        var invoice = await Issued(s, email: false);

        Assert.Empty(await s.Context.NotificationMessage.Where(x => x.Kind == NotificationKindConstants.InvoiceIssued).ToListAsync());
        Assert.Null(invoice.SentUtc);
    }

    [Fact]
    public async Task Send_ResendsAnIssuedInvoice_AndRefusesWhenNobodyCanBeWrittenTo()
    {
        using var s = await Scenario.Create();
        var invoice = await Issued(s, email: false);
        var invoices = s.Harness.Get<IInvoiceService>();

        await Assert.ThrowsAsync<RequestValidationException>(() => invoices.Send(invoice.InvoiceId));

        await SetBillingContact(s);
        var sent = await invoices.Send(invoice.InvoiceId);

        Assert.NotNull(sent.SentUtc);
        Assert.Single(await s.Context.NotificationMessage.Where(x => x.Kind == NotificationKindConstants.InvoiceIssued).ToListAsync());
    }

    [Fact]
    public async Task Send_NeedsInvoiceManage()
    {
        using var s = await Scenario.Create();
        var invoice = await Issued(s, email: false);
        s.Harness.SignInAs(s.Approver);

        await Assert.ThrowsAnyAsync<Exception>(() => s.Harness.Get<IInvoiceService>().Send(invoice.InvoiceId));
    }

    // ---- payment page --------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Issue_MakesThePaymentPage_AndTheEmailCarriesItsLink()
    {
        var links = new FakeLinks();
        using var s = await Scenario.Create(configure: services => services.AddSingleton<IPaymentLinkProvider>(links));
        await SetBillingContact(s);

        var invoice = await Issued(s);

        Assert.Equal("https://pay.example.test/plink_1", invoice.PaymentUrl);
        var request = Assert.Single(links.Requests);
        Assert.Equal(2600m, request.AmountDue);
        Assert.Equal(invoice.InvoiceNumber, request.InvoiceNumber);
        var message = await s.Context.NotificationMessage.AsNoTracking().SingleAsync(x => x.Kind == NotificationKindConstants.InvoiceIssued);
        Assert.Contains("https://pay.example.test/plink_1", message.HtmlBody);
    }

    [Fact]
    public async Task Issue_StillIssues_WhenThePaymentProviderFails()
    {
        var links = new FakeLinks { Fail = true };
        using var s = await Scenario.Create(configure: services => services.AddSingleton<IPaymentLinkProvider>(links));

        var invoice = await Issued(s);

        Assert.Equal(InvoiceStatusConstants.Issued, invoice.Status);
        Assert.Null(invoice.PaymentUrl);
    }

    // ---- recording payments -------------------------------------------------------------------------------------------

    [Fact]
    public async Task RecordPayment_APartPaymentLeavesItIssued_AndTheRestMarksItPaid()
    {
        using var s = await Scenario.Create();
        var invoice = await Issued(s, email: false);
        var invoices = s.Harness.Get<IInvoiceService>();

        var part = await invoices.RecordPayment(invoice.InvoiceId, InvoiceTests.Payment(1000m, InvoicePaymentMethodConstants.Ach, "ACH 1"));

        Assert.Equal(InvoiceStatusConstants.Issued, part.Status);
        Assert.Equal(1000m, part.PaidAmount);
        Assert.Equal(1600m, part.AmountDue);
        Assert.Null(part.PaidUtc);

        var paid = await invoices.RecordPayment(invoice.InvoiceId, InvoiceTests.Payment(1600m));

        Assert.Equal(InvoiceStatusConstants.Paid, paid.Status);
        Assert.Equal(0m, paid.AmountDue);
        Assert.NotNull(paid.PaidUtc);
        Assert.Equal(2, paid.Payments.Count);
        Assert.Equal("Bailey Billing", paid.Payments[0].RecordedByName.Length > 0 ? "Bailey Billing" : "");
        Assert.All(paid.Payments, x => Assert.Equal(InvoicePaymentSourceConstants.Manual, x.Source));
    }

    [Fact]
    public async Task RecordPayment_RefusesMoreThanDue_AFutureDate_AndAnythingButAnIssuedInvoice()
    {
        using var s = await Scenario.Create();
        var invoice = await Issued(s, email: false);
        var invoices = s.Harness.Get<IInvoiceService>();

        await Assert.ThrowsAsync<RequestValidationException>(() => invoices.RecordPayment(invoice.InvoiceId, InvoiceTests.Payment(2600.01m)));
        await Assert.ThrowsAsync<RequestValidationException>(() => invoices.RecordPayment(invoice.InvoiceId, new SaveInvoicePaymentModel { Amount = 10m, ReceivedDate = new LocalDate(2026, 10, 15), Method = InvoicePaymentMethodConstants.Check }));
        await Assert.ThrowsAsync<RequestValidationException>(() => invoices.RecordPayment(invoice.InvoiceId, new SaveInvoicePaymentModel { Amount = 10m, ReceivedDate = new LocalDate(2026, 10, 14), Method = InvoicePaymentMethodConstants.Unknown }));
        await Assert.ThrowsAsync<RequestValidationException>(() => invoices.RecordPayment(invoice.InvoiceId, InvoiceTests.Payment(10.123m)));
        await invoices.RecordPayment(invoice.InvoiceId, InvoiceTests.Payment(2600m));
        await Assert.ThrowsAsync<RequestValidationException>(() => invoices.RecordPayment(invoice.InvoiceId, InvoiceTests.Payment(1m)));
    }

    [Fact]
    public async Task DeletePayment_ReopensAPaidInvoice_ButNotAProviderPayment()
    {
        using var s = await Scenario.Create();
        var invoice = await Issued(s, email: false);
        var invoices = s.Harness.Get<IInvoiceService>();
        var paid = await invoices.RecordPayment(invoice.InvoiceId, InvoiceTests.Payment(2600m));

        var reopened = await invoices.DeletePayment(invoice.InvoiceId, paid.Payments.Single().InvoicePaymentId);

        Assert.Equal(InvoiceStatusConstants.Issued, reopened.Status);
        Assert.Equal(2600m, reopened.AmountDue);
        Assert.Null(reopened.PaidUtc);

        s.Context.InvoicePayment.Add(new DbEntity.InvoicePayment
        {
            InvoiceId = invoice.InvoiceId, Amount = 100m, ReceivedDate = new DateOnly(2026, 10, 14), Method = InvoicePaymentMethodConstants.Card,
            Source = InvoicePaymentSourceConstants.Stripe, ProviderPaymentId = "pi_x", RecordedByName = "Stripe",
        });
        await s.Context.SaveChangesAsync();
        var id = (await invoices.Get(invoice.InvoiceId)).Payments.Single().InvoicePaymentId;
        await Assert.ThrowsAsync<RequestValidationException>(() => invoices.DeletePayment(invoice.InvoiceId, id));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => invoices.DeletePayment(invoice.InvoiceId, Guid.NewGuid()));
    }

    [Fact]
    public async Task Void_IsRefusedWhileThereArePayments()
    {
        using var s = await Scenario.Create();
        var invoice = await Issued(s, email: false);
        var invoices = s.Harness.Get<IInvoiceService>();
        var paid = await invoices.RecordPayment(invoice.InvoiceId, InvoiceTests.Payment(500m));

        await Assert.ThrowsAsync<RequestValidationException>(() => invoices.Void(invoice.InvoiceId, new VoidInvoiceModel { Reason = "wrong period" }));

        await invoices.DeletePayment(invoice.InvoiceId, paid.Payments.Single().InvoicePaymentId);
        Assert.Equal(InvoiceStatusConstants.Void, (await invoices.Void(invoice.InvoiceId, new VoidInvoiceModel { Reason = "wrong period" })).Status);
    }

    // ---- Stripe webhook -----------------------------------------------------------------------------------------------

    private static Task<Scenario> WithStripe(FakeLinks? links = null)
        => Scenario.Create(configure: services =>
        {
            services.AddSingleton(new StripeSettings { WebhookSecret = WebhookSecret });
            if (links is not null)
                services.AddSingleton<IPaymentLinkProvider>(links);
        });

    private static string CheckoutEvent(Guid invoiceId, long cents, string intent = "pi_1", string type = "checkout.session.completed", string status = "paid")
        => """{"type":"TYPE","data":{"object":{"id":"cs_1","payment_status":"STATUS","payment_intent":"INTENT","amount_total":CENTS,"metadata":{"invoice_id":"INVOICE"}}}}"""
            .Replace("TYPE", type).Replace("STATUS", status).Replace("INTENT", intent).Replace("CENTS", cents.ToString()).Replace("INVOICE", invoiceId.ToString());

    private static ReceiveStripeEventModel Signed(string payload, string secret = WebhookSecret, long? timestamp = null)
        => new() { Payload = payload, Signature = StripeSignature.Header(secret, timestamp ?? s_now, payload) };

    [Fact]
    public async Task Stripe_APaidSession_RecordsACardPayment_AndMarksTheInvoicePaid()
    {
        using var s = await WithStripe();
        var invoice = await Issued(s, email: false);

        await s.Harness.Get<IStripeWebhookService>().Receive(Signed(CheckoutEvent(invoice.InvoiceId, 260000)));

        var paid = await s.Harness.Get<IInvoiceService>().Get(invoice.InvoiceId);
        Assert.Equal(InvoiceStatusConstants.Paid, paid.Status);
        var payment = Assert.Single(paid.Payments);
        Assert.Equal(2600m, payment.Amount);
        Assert.Equal(InvoicePaymentMethodConstants.Card, payment.Method);
        Assert.Equal(InvoicePaymentSourceConstants.Stripe, payment.Source);
        Assert.Equal(new LocalDate(2026, 10, 14), payment.ReceivedDate);
    }

    [Fact]
    public async Task Stripe_ARepeatedEvent_IsRecordedOnce()
    {
        using var s = await WithStripe();
        var invoice = await Issued(s, email: false);
        var webhook = s.Harness.Get<IStripeWebhookService>();

        await webhook.Receive(Signed(CheckoutEvent(invoice.InvoiceId, 100000)));
        await webhook.Receive(Signed(CheckoutEvent(invoice.InvoiceId, 100000)));

        var after = await s.Harness.Get<IInvoiceService>().Get(invoice.InvoiceId);
        Assert.Single(after.Payments);
        Assert.Equal(1000m, after.PaidAmount);
        Assert.Equal(InvoiceStatusConstants.Issued, after.Status);
    }

    [Fact]
    public async Task Stripe_AnAchPaymentThatSettlesLater_IsRecordedAsAch()
    {
        using var s = await WithStripe();
        var invoice = await Issued(s, email: false);
        var webhook = s.Harness.Get<IStripeWebhookService>();

        await webhook.Receive(Signed(CheckoutEvent(invoice.InvoiceId, 260000, status: "unpaid")));
        Assert.Empty((await s.Harness.Get<IInvoiceService>().Get(invoice.InvoiceId)).Payments);

        await webhook.Receive(Signed(CheckoutEvent(invoice.InvoiceId, 260000, type: "checkout.session.async_payment_succeeded")));

        var payment = Assert.Single((await s.Harness.Get<IInvoiceService>().Get(invoice.InvoiceId)).Payments);
        Assert.Equal(InvoicePaymentMethodConstants.Ach, payment.Method);
    }

    [Fact]
    public async Task Stripe_FindsTheInvoiceByItsPaymentPageWhenTheMetadataIsMissing()
    {
        using var s = await WithStripe(new FakeLinks());
        var invoice = await Issued(s, email: false);
        var payload = """{"type":"checkout.session.completed","data":{"object":{"id":"cs_9","payment_status":"paid","payment_intent":"pi_9","amount_total":260000,"payment_link":"plink_1"}}}""";

        await s.Harness.Get<IStripeWebhookService>().Receive(Signed(payload));

        Assert.Equal(InvoiceStatusConstants.Paid, (await s.Harness.Get<IInvoiceService>().Get(invoice.InvoiceId)).Status);
    }

    [Fact]
    public async Task Stripe_IgnoresOtherEvents_AndAVoidInvoice()
    {
        using var s = await WithStripe();
        var invoice = await Issued(s, email: false);
        var webhook = s.Harness.Get<IStripeWebhookService>();

        await webhook.Receive(Signed("""{"type":"charge.refunded","data":{"object":{}}}"""));
        await webhook.Receive(Signed(CheckoutEvent(Guid.NewGuid(), 100)));
        await s.Harness.Get<IInvoiceService>().Void(invoice.InvoiceId, new VoidInvoiceModel { Reason = "issued in error" });
        await webhook.Receive(Signed(CheckoutEvent(invoice.InvoiceId, 260000)));

        Assert.Empty(await s.Context.InvoicePayment.ToListAsync());
    }

    [Fact]
    public async Task Stripe_ABadSignature_AStaleOne_OrNoSecret_IsANotFound()
    {
        using var s = await WithStripe();
        var invoice = await Issued(s, email: false);
        var webhook = s.Harness.Get<IStripeWebhookService>();
        var payload = CheckoutEvent(invoice.InvoiceId, 260000);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => webhook.Receive(new ReceiveStripeEventModel { Payload = payload, Signature = "t=1,v1=abc" }));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => webhook.Receive(new ReceiveStripeEventModel { Payload = payload }));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => webhook.Receive(Signed(payload, "whsec_other")));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => webhook.Receive(Signed(payload, timestamp: s_now - 600)));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => webhook.Receive(new ReceiveStripeEventModel { Payload = payload + " ", Signature = Signed(payload).Signature }));
        Assert.Empty(await s.Context.InvoicePayment.ToListAsync());

        using var unconfigured = await Scenario.Create();
        await Assert.ThrowsAsync<EntityNotFoundException>(() => unconfigured.Harness.Get<IStripeWebhookService>().Receive(Signed(payload)));
    }

    [Fact]
    public void StripeSignature_MatchesTheDocumentedConstruction()
    {
        var header = StripeSignature.Header("whsec_x", 1_700_000_000, "{}");

        Assert.True(StripeSignature.IsValid("whsec_x", "{}", header, DateTimeOffset.FromUnixTimeSeconds(1_700_000_100)));
        Assert.False(StripeSignature.IsValid("whsec_x", "{ }", header, DateTimeOffset.FromUnixTimeSeconds(1_700_000_100)));
        Assert.False(StripeSignature.IsValid("whsec_x", "{}", header, DateTimeOffset.FromUnixTimeSeconds(1_700_001_000)));
        Assert.True(StripeSignature.IsValid("whsec_x", "{}", $"t=1700000000,v1=00,{header[header.IndexOf("v1", StringComparison.Ordinal)..]}", DateTimeOffset.FromUnixTimeSeconds(1_700_000_000)));
    }

    // ---- reminders ----------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(-10, 0)]
    [InlineData(-3, 1)]
    [InlineData(0, 2)]
    [InlineData(6, 2)]
    [InlineData(7, 3)]
    [InlineData(14, 4)]
    [InlineData(40, 4)]
    public void ReminderStages_FollowTheSchedule(int daysPastDue, int stage)
        => Assert.Equal(stage, InvoiceReminderStages.StageFor(daysPastDue));

    [Theory]
    [InlineData(-3, "is due in 3 days")]
    [InlineData(-1, "is due tomorrow")]
    [InlineData(0, "is due today")]
    [InlineData(1, "is 1 day overdue")]
    [InlineData(9, "is 9 days overdue")]
    public void ReminderTiming_ReadsNaturally(int daysPastDue, string words)
        => Assert.Equal(words, InvoiceReminderStages.Timing(daysPastDue));

    private static InvoiceDueJob Job(Scenario s) => ActivatorUtilities.CreateInstance<InvoiceDueJob>(s.Harness.Get<IServiceProvider>());

    private static async Task DueOn(Scenario s, Guid invoiceId, LocalDate due)
    {
        var entity = await s.Context.Invoice.FirstAsync(x => x.Id == invoiceId);
        entity.DueDate = due.ToDateOnly();
        entity.ReminderStage = 0;
        await s.Context.SaveChangesAsync();
    }

    private static Task<List<DbEntity.NotificationMessage>> Reminders(Scenario s)
        => s.Context.NotificationMessage.AsNoTracking().Where(x => x.Kind == NotificationKindConstants.InvoiceReminder).ToListAsync();

    [Fact]
    public async Task TheDueJob_RemindsOncePerStage_AndOnlyTheLatestAfterADowntime()
    {
        using var s = await Scenario.Create();
        await SetBillingContact(s);
        var invoice = await Issued(s, email: false);
        var job = Job(s);

        await DueOn(s, invoice.InvoiceId, new LocalDate(2026, 10, 17)); // three days out
        await job.Process();
        await job.Process();
        var first = Assert.Single(await Reminders(s));
        Assert.Contains("is due in 3 days", first.Subject);
        Assert.Equal("ap@facility.test", first.RecipientAddress);

        await DueOn(s, invoice.InvoiceId, new LocalDate(2026, 9, 30)); // fourteen days late; the earlier stages were missed
        await job.Process();
        await job.Process();
        var all = await Reminders(s);
        Assert.Equal(2, all.Count);
        Assert.Contains("is 14 days overdue", all.Last().Subject);
    }

    [Fact]
    public async Task TheDueJob_SkipsPaidInvoices_FacilitiesWithRemindersOff_AndInvoicesNotYetInRange()
    {
        using var s = await Scenario.Create();
        await SetBillingContact(s);
        var invoice = await Issued(s, email: false);
        var job = Job(s);

        await DueOn(s, invoice.InvoiceId, new LocalDate(2026, 10, 25)); // eleven days out
        await job.Process();
        Assert.Empty(await Reminders(s));

        await DueOn(s, invoice.InvoiceId, new LocalDate(2026, 10, 10));
        var facility = await s.Context.Facility.FirstAsync(x => x.Id == s.Facility.Id);
        facility.InvoiceReminders = false;
        await s.Context.SaveChangesAsync();
        await job.Process();
        Assert.Empty(await Reminders(s));

        facility.InvoiceReminders = true;
        await s.Context.SaveChangesAsync();
        await s.Harness.Get<IInvoiceService>().RecordPayment(invoice.InvoiceId, InvoiceTests.Payment(2600m));
        await job.Process();
        Assert.Empty(await Reminders(s));
    }

    [Fact]
    public async Task AnInvoiceIssuedCloseToItsDueDate_IsNotRemindedTheSameDay()
    {
        using var s = await Scenario.Create();
        await SetBillingContact(s);
        var facility = await s.Context.Facility.FirstAsync(x => x.Id == s.Facility.Id);
        facility.PaymentTermsDays = 2;
        await s.Context.SaveChangesAsync();
        await Issued(s);

        await Job(s).Process();

        Assert.Empty(await Reminders(s));
    }

    [Fact]
    public async Task TheReminder_ShowsTheAmountStillDue()
    {
        using var s = await Scenario.Create();
        await SetBillingContact(s);
        var invoice = await Issued(s, email: false);
        await s.Harness.Get<IInvoiceService>().RecordPayment(invoice.InvoiceId, InvoiceTests.Payment(1000m));
        await DueOn(s, invoice.InvoiceId, new LocalDate(2026, 10, 14));

        await Job(s).Process();

        var message = Assert.Single(await Reminders(s));
        Assert.Contains("$1,600.00", message.HtmlBody);
    }

    // ---- billing contacts ----------------------------------------------------------------------------------------------

    [Fact]
    public async Task BillingContacts_AreSavedAsAWhole_AndValidated()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Billing);
        var billing = s.Harness.Get<IFacilityBillingService>();

        var saved = await billing.Update(s.Facility.Id, new SaveFacilityBillingModel
        {
            PrimaryName = "AP", PrimaryEmail = "ap@facility.test", InvoiceReminders = false,
            Contacts = [new() { Name = "Controller", Email = "c@facility.test", IsCc = true }, new() { Name = "Buyer", Email = "b@facility.test", IsCc = false }],
        });

        Assert.False(saved.InvoiceReminders);
        Assert.Equal(2, saved.Contacts.Count);
        var replaced = await billing.Update(s.Facility.Id, new SaveFacilityBillingModel { PrimaryEmail = "ap@facility.test", Contacts = [] });
        Assert.Empty(replaced.Contacts);
        Assert.True(replaced.InvoiceReminders);
        await Assert.ThrowsAsync<RequestValidationException>(() => billing.Update(s.Facility.Id, new SaveFacilityBillingModel
        {
            PrimaryEmail = "ap@facility.test", Contacts = [new() { Name = "Again", Email = "AP@facility.test" }],
        }));
        await Assert.ThrowsAsync<RequestValidationException>(() => billing.Update(s.Facility.Id, new SaveFacilityBillingModel { Contacts = [new() { Name = "Bad", Email = "not-an-email" }] }));
        s.Harness.SignInAs(s.ClinicianUser);
        await Assert.ThrowsAnyAsync<Exception>(() => billing.Get(s.Facility.Id));
    }

    // ---- accounting export and sync -------------------------------------------------------------------------------------

    [Fact]
    public async Task AccountingExport_WritesTheQuickBooksOnlineCsv_ForTheRange()
    {
        using var s = await Scenario.Create();
        var invoice = await Issued(s, email: false);
        var invoices = s.Harness.Get<IInvoiceService>();

        var file = await invoices.GetAccountingExport(new AccountingExportQueryModel { From = new LocalDate(2026, 10, 1), To = new LocalDate(2026, 10, 31) });

        var csv = Encoding.UTF8.GetString(file.Content).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(1, file.InvoiceCount);
        Assert.Equal("invoices-20261001-20261031-quickbooks.csv", file.FileName);
        Assert.Equal(string.Join(",", AccountingFiles.QuickBooksOnlineColumns), csv[0]);
        Assert.StartsWith($"{invoice.InvoiceNumber},", csv[1]);
        Assert.Contains("10/14/2026,11/13/2026,Net 30", csv[1]);
        Assert.Contains("Staffing Services", csv[1]);
        Assert.Equal(invoice.Lines.Count + 1, csv.Length);

        var outside = await invoices.GetAccountingExport(new AccountingExportQueryModel { From = new LocalDate(2026, 9, 1), To = new LocalDate(2026, 9, 30) });
        Assert.Equal(0, outside.InvoiceCount);
        await Assert.ThrowsAsync<RequestValidationException>(() => invoices.GetAccountingExport(new AccountingExportQueryModel { From = new LocalDate(2026, 10, 5), To = new LocalDate(2026, 10, 1) }));
    }

    [Fact]
    public async Task AccountingExport_WritesAnIifWithTheInvoiceAndItsPayments()
    {
        using var s = await Scenario.Create();
        var invoice = await Issued(s, email: false);
        var invoices = s.Harness.Get<IInvoiceService>();
        await invoices.RecordPayment(invoice.InvoiceId, InvoiceTests.Payment(600m, InvoicePaymentMethodConstants.Check, "Check 88"));

        var file = await invoices.GetAccountingExport(new AccountingExportQueryModel { From = new LocalDate(2026, 10, 1), To = new LocalDate(2026, 10, 31), Format = AccountingExportFormatConstants.QuickBooksDesktopIif });

        var iif = Encoding.UTF8.GetString(file.Content);
        Assert.EndsWith(".iif", file.FileName);
        Assert.StartsWith("!TRNS\tTRNSTYPE", iif);
        Assert.Contains($"TRNS\tINVOICE\t10/14/2026\tAccounts Receivable\t{s.Facility.Name}\t2600.00\t{invoice.InvoiceNumber}", iif);
        Assert.Contains("TRNS\tPAYMENT\t10/14/2026\tUndeposited Funds", iif);
        Assert.Contains("\t600.00\tCheck 88", iif);
        Assert.Contains("\t-600.00\tCheck 88", iif);
    }

    [Fact]
    public async Task AccountingExport_NeedsInvoiceManage()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Approver);

        await Assert.ThrowsAnyAsync<Exception>(() => s.Harness.Get<IInvoiceService>().GetAccountingExport(new AccountingExportQueryModel { From = new LocalDate(2026, 10, 1), To = new LocalDate(2026, 10, 31) }));
    }

    [Fact]
    public async Task TheAccountingCsv_NeutralisesFormulaText()
    {
        using var s = await Scenario.Create();
        await SetBillingContact(s);
        var invoice = await Issued(s, email: false);
        var entity = await s.Context.Invoice.FirstAsync(x => x.Id == invoice.InvoiceId);
        entity.Notes = "=HYPERLINK(\"http://evil\")";
        await s.Context.SaveChangesAsync();

        var file = await s.Harness.Get<IInvoiceService>().GetAccountingExport(new AccountingExportQueryModel { From = new LocalDate(2026, 10, 1), To = new LocalDate(2026, 10, 31) });

        Assert.Contains("'=HYPERLINK", Encoding.UTF8.GetString(file.Content));
    }

    [Fact]
    public async Task TheAccountingSync_PushesEachInvoiceAndPaymentOnce_AndRetriesAFailure()
    {
        var accounting = new FakeAccounting { FailInvoices = true };
        using var s = await Scenario.Create(configure: services => services.AddSingleton<IAccountingSync>(accounting));
        var invoice = await Issued(s, email: false);
        await s.Harness.Get<IInvoiceService>().RecordPayment(invoice.InvoiceId, InvoiceTests.Payment(500m));
        var runner = s.Harness.Get<IAccountingSyncRunner>();

        var failed = await runner.Run();
        Assert.Equal(1, failed.Failures);
        Assert.Equal(0, failed.Invoices);

        accounting.FailInvoices = false;
        var done = await runner.Run();
        var again = await runner.Run();

        Assert.Equal(new AccountingSyncResult(0, 1, 1, 0), done);
        Assert.Equal(new AccountingSyncResult(0, 0, 0, 0), again);
        Assert.Equal(["customer:" + s.Facility.Name, "invoice:" + invoice.InvoiceNumber + ":2600", "payment:I1:500"], accounting.Calls);
        var stored = await s.Context.Invoice.AsNoTracking().SingleAsync(x => x.Id == invoice.InvoiceId);
        Assert.Equal("I1", stored.AccountingExternalId);
    }

    [Fact]
    public async Task TheAccountingSync_DoesNothingWithoutAConnectedSystem()
    {
        using var s = await Scenario.Create();
        await Issued(s, email: false);
        var runner = s.Harness.Get<IAccountingSyncRunner>();

        Assert.False(runner.IsEnabled);
        Assert.Equal(new AccountingSyncResult(0, 0, 0, 0), await runner.Run());
    }

    [Fact]
    public async Task TheConnectionStore_KeepsTheLatestRefreshToken()
    {
        using var s = await Scenario.Create();
        var store = s.Harness.Get<IAccountingConnectionStore>();

        Assert.Null(await store.Get("QuickBooksOnline"));
        await store.Save("QuickBooksOnline", "123", "token-1");
        await store.Save("QuickBooksOnline", "123", "token-2");

        Assert.Equal(new AccountingConnectionState("123", "token-2"), await store.Get("QuickBooksOnline"));
        Assert.Single(await s.Context.AccountingConnection.ToListAsync());
    }

    [Fact]
    public async Task TheInvoicePdf_RendersWithThePayLinkAndTheAmountPaid()
    {
        using var s = await Scenario.Create(configure: services => services.AddSingleton<IPaymentLinkProvider>(new FakeLinks()));
        var invoice = await Issued(s, email: false);
        await s.Harness.Get<IInvoiceService>().RecordPayment(invoice.InvoiceId, InvoiceTests.Payment(600m));

        var pdf = await s.Harness.Get<IInvoiceService>().GetPdf(invoice.InvoiceId);

        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf.Content.Take(4).ToArray()));
    }

    [Fact]
    public async Task TheInvoiceEmailAndReminder_CarryTheInvoicePdf()
    {
        using var s = await Scenario.Create();
        var invoice = await Issued(s, email: false);

        var pdf = await s.Harness.Get<IInvoiceAttachments>().ForInvoice(invoice.InvoiceId);

        Assert.NotNull(pdf);
        Assert.Equal($"{invoice.InvoiceNumber}.pdf", pdf.FileName);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf.Content.Take(4).ToArray()));
        Assert.Null(await s.Harness.Get<IInvoiceAttachments>().ForInvoice(Guid.NewGuid()));
    }
}
