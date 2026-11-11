# Hostpanel Authorize.Net plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Discord](https://discord.gg/NfqTkyTgD)

**Configuration.** The settings are listed below. For how payment gateways are set up and how online payments are confirmed, see the [payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) in the Hostpanel documentation.

A payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse. Clients pay an invoice on Authorize.Net's
Accept Hosted payment form; the plugin reports the payment's state to the host and refunds a settled card payment on request. It is an external plugin: a
separate .NET class library that references only the published `Hostpanel.Sdk` package.

- Plugin id: `authorizenet`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.5.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- API: the Authorize.Net JSON API, `https://apitest.authorize.net/xml/v1/request.api` (sandbox) and `https://api.authorize.net/xml/v1/request.api` (production).
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

| Host operation | Authorize.Net API | Notes |
|---|---|---|
| Start a payment | `getHostedPaymentPageRequest` | One `authCaptureTransaction` with the amount, the currency, the order number as `invoiceNumber` and the invoice text as description (cut to 255 characters). The return address is sent as the receipt and the cancel address of the payment form. The order number is the gateway order id, so it must be one to twenty letters, digits, dots, hyphens or underscores; anything else is refused before a call. The return address must be an absolute `https` address. The payer is sent to the payment page of the mode (`https://test.authorize.net/payment/payment` or `https://accept.authorize.net/payment/payment`) with the form token in the query. The address is built from the mode and never taken from an answer. See "The payment page and the form POST" below. |
| Read the status | `getUnsettledTransactionListRequest`, `getSettledBatchListRequest`, `getTransactionListRequest`, then `getTransactionDetailsRequest` | Authorize.Net cannot be searched by invoice number, so the plugin reads the unsettled transactions and the batches settled in the last thirty days page by page and keeps the lines made under the payment's invoice number. A list the client will not read to its end (more than ten pages of 1000 lines, a full page without a total) is raised, never read as "not there". A captured transaction (`capturedPendingSettlement` or `settledSuccessfully`) is read in detail and is `Paid` only when its transaction id and invoice number are the ones asked for, its amount reads exactly and is above zero, and its currency is the configured one. Anything else that says captured is `Pending` and logs a warning, so it credits nothing. A payment nobody has paid has no transaction at Authorize.Net and is `Pending`, never `Declined`. `declined`, `voided`, `expired`, `failedReview` and `generalError` are `Declined` when every transaction of the payment is one of them. Reviews, held payments, a failed settlement and every unknown status are `Pending`. Two different captured transactions under one invoice number, and a refusal or an outage while reading, are raised so the host asks again. |
| Refund | lists as above, `getTransactionDetailsRequest`, then `createTransactionRequest` with `refundTransaction` | Full or partial, in the payment's currency, only for a payment that has settled (`settledSuccessfully`) and was paid by card: the refund carries the last four digits of the card, `XXXX` as the expiration date and the transaction id. A payment that is captured but not yet settled is refused until it settles. A refund is refused when it, with what the host has already refunded, is more than the payment holds, or when the amount of the payment cannot be read. Authorize.Net has no idempotency key: the host's refund id is digested into a reference of twenty characters (`R` and nineteen hexadecimal digits) that is sent as the refund's `invoiceNumber`, and every call first looks that number up in the same lists and answers the transaction id of a refund it finds without sending anything. A lookup that fails sends nothing. The overload without a refund id gives every call its own, so two refunds of one amount are both made. |

Amounts: the host's minor units are converted with the currency's ISO 4217 exponent (two decimals for every currency the plugin offers). Authorize.Net takes the
value as text with those decimals (`10.50`). An amount it reports with more decimals is not rounded and is not credited.

The transaction details do not repeat the currency of a transaction, so a paid status carries the currency this plugin charges in, which is the one it asked for.
It must be the currency of the Authorize.Net merchant account; the plugin cannot see a mismatch.

## The payment page and the form POST

Authorize.Net documents that the payer is sent to the payment page by an HTML POST of the form token to `https://accept.authorize.net/payment/payment`. The SDK
contract cannot express a POST: `PaymentSession` is a gateway order id and a redirect address, `PaymentInstruction` carries no way to ask for another method, the
host redirects the browser to the address it gets, and a plugin page served through the callback door is answered with a policy that lets nothing run. This
plugin therefore does the one thing the contract allows and sends the payer to the payment page address with the token as a query value. Whether the payment page
accepts a token that way has not been checked against Authorize.Net (see the assumptions below). If it does not, the payment page will not open from the host
until the SDK can carry a form POST; no workaround is built into the plugin.

The form token is issued for one payment and lapses after fifteen minutes. It is a part of the address the payer is sent to, and it is never written to a log.

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `mode` | select: `sandbox`, `production` | yes | Which environment is used: its API address, its payment page and its credentials. An empty value or any other value is refused, so the plugin never guesses an environment. |
| `sandbox_login_id` | text | for sandbox mode | The API login ID of the sandbox account. |
| `sandbox_transaction_key` | secret | for sandbox mode | The transaction key of the sandbox account. Stored encrypted by the host and never logged. |
| `production_login_id` | text | for production mode | The API login ID of the production account. |
| `production_transaction_key` | secret | for production mode | The transaction key of the production account. Stored encrypted by the host and never logged. |
| `currency` | select (10 currencies) | yes | The one currency the plugin charges in: AUD, CAD, DKK, EUR, GBP, NOK, NZD, PLN, SEK or USD. It must be the currency of the merchant account. The host offers Authorize.Net only for invoices in this currency. |

Each mode reads the credentials of its own environment and of no other: a sandbox call can never carry production credentials, and a missing credential is refused
naming the setting. Pasted values are trimmed.

## State kept by the plugin

When a status read finds a payment captured, the plugin keeps the transaction id in the host's plugin store under `authorizenet:transaction:<reference>`. A later
status read and a refund use it, so a refund does not depend on how far back the transaction lists reach (thirty days of settlements). A payment the plugin never saw
paid is found through the lists as long as they reach. The refund lookup and a status read of a payment that is not in the store read the lists, which is one call for
the unsettled transactions, one for the batch list and one for every batch settled in the last thirty days; the host's reconciliation backs off between its asks.

## No webhook

The plugin has no webhook route and declares no capability and no external origin. Settlement is the host's polling of `GetStatusAsync`, which always reads
Authorize.Net's own state.

## Assumptions to verify in the sandbox

These follow Authorize.Net's published documentation and have not been run against Authorize.Net from this repository, because the tests never reach the network:

- The payment page opens from an address with the token in the query. Authorize.Net documents an HTML POST. This is the one assumption the plugin cannot work
  without, and it cannot be settled from the plugin: see "The payment page and the form POST".
- The JSON answers are not wrapped in the name of the request (`token`, `transaction`, `transactions`, `batchList` and `transactionResponse` are top-level members), start
  with a byte order mark that the client removes, and carry `messages.message` as a list.
- The unsettled list and the batch transaction list carry the `invoiceNumber` of every transaction, and a list without a total (`totalNumInResultSet`) holds the whole
  of a page shorter than 1000 lines. An empty list may omit its `transactions`.
- A refund sent with `order.invoiceNumber` keeps it, and is listed under it with the status `refundPendingSettlement` or `refundSettledSuccessfully`. The retry lookup
  relies on this.
- A refund of a settled card transaction needs only the transaction id, the last four digits and a masked expiration date, and the card number in the transaction
  details ends in the four digits (`XXXX1111`).
- The members of every JSON object are read in the order Authorize.Net's schema lists them, which is the order the plugin writes them in.
- `hostedPaymentReturnOptions` with a return address and a cancel address sends the payer back to the host from the receipt page and from the cancel button, and the
  hosted request takes `currencyCode`.
- The details of a captured transaction carry a `settleAmount` or an `authAmount`, and that amount is the amount paid.

## Marketplace listing

The cover and three screenshots, each 1600 by 1000 pixels, are in `screenshots/` and ship in the package; their editable SVG sources are in `design/`. Only generic
example data is shown.

## Brand assets

The plugin icon, the cover and the screenshots show the official Authorize.Net logo, unaltered. It comes from the Authorize.Net website, which offers no brand page or
logo pack: https://www.authorize.net/content/dam/anet2021/images/logos/anet-logo-white.svg (dark letters, for the icon and the light screenshots) and
https://www.authorize.net/content/dam/anet2021/images/logos/anet-logo-footer.svg (white letters, for the dark cover and hero). The icon adds only a `role` and a `title`
to the file. The line "A Visa Solution" is a part of the official logo. The Authorize.Net name and logo belong to their owner and are used here only to identify the
service this plugin connects to; they are not licensed under this repository's license.

## Development

Rules for changing this repository are in [rules/](rules/README.md). Build and test in a container with the repository's `.editorconfig`; warnings are errors:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

Releases are made only by a maintainer, as described in [rules/plugin.md](rules/plugin.md).
