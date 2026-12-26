# AGENTS.md

## What this is

The payment and accounting adapters behind invoicing (PLAN.md step 42). Interfaces live in `Services.Core/Features/Invoice/Services/InvoiceIntegrations.cs`.

- `StripePaymentLinkProvider` implements `IPaymentLinkProvider`: a Stripe Price for the amount due, then a Payment Link (card and `us_bank_account`) whose
  `metadata[invoice_id]` comes back on the webhook. Registered only when `Stripe:SecretKey` is set. The webhook itself (`StripeWebhookService`,
  `POST api/v1/integration/stripe/event`) is in Services.Core and needs `Stripe:WebhookSecret`.
- `QuickBooksOnlineSync` implements `IAccountingSync`: customers, invoices and payments over the QuickBooks Online API with OAuth 2. Registered only when
  `QuickBooks:ClientId`, `ClientSecret` and `RealmId` are set. The refresh token rotates on each use and the newest is kept in `accounting_connection`.

## Rules

- Set `Stripe__SecretKey`, `Stripe__WebhookSecret`, `QuickBooks__ClientSecret` and `QuickBooks__RefreshToken` as secrets; never commit a value.
- Both adapters throw on any HTTP or shape problem. `InvoiceService` catches that when it makes a payment page (the invoice is issued without one);
  `AccountingSyncRunner` catches it per invoice and tries again on its next run. Neither ever fails issuing an invoice.
- Without these settings nothing is registered, the Invoices page offers the QuickBooks import files, and payments are recorded by hand.
- // TODO(next-phase): register the QBO app and switch on API sync (the adapter is written against the documented API and has only been run against a fake).

## Tests

`Nullref.Timesheets.Integrations.Payments.Tests` drives both adapters through a fake `HttpMessageHandler`. No test reaches Stripe or Intuit.
