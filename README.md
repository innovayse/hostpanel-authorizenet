# Hostpanel Authorize.Net plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Discord](https://discord.gg/NfqTkyTgD)

**Configuration.** The settings are listed below. For how payment gateways are set up and how online payments are
confirmed, see the [payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) in the Hostpanel
documentation.

A payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse.
Clients pay an invoice on Authorize.Net's
Accept Hosted payment form; the plugin reports the payment's state to the host and refunds a settled card payment on
request. It is an external plugin: a
separate .NET class library that references only the published `Hostpanel.Sdk` package.

- Plugin id: `authorizenet`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- API: the Authorize.Net JSON API, `https://apitest.authorize.net/xml/v1/request.api` (sandbox) and
  `https://api.authorize.net/xml/v1/request.api` (production).
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

| Host operation | Authorize.Net API | Notes |
|---|---|---|
| Start a payment | `getHostedPaymentPageRequest` | One `authCaptureTransaction` with the amount, the currency, the order number as `invoiceNumber` and the invoice text as description (cut to 255 characters). The return address is sent as the receipt and the cancel address of the payment form. The order number is the gateway order id, so it must be one to twenty letters, digits, dots, hyphens or underscores; anything else is refused before a call. The return address must be an absolute `https` address. The payer's browser posts the form token, as the `token` field, to the payment page of the mode (`https://test.authorize.net/payment/payment` or `https://accept.authorize.net/payment/payment`); the session is a form post. The address is built from the mode and never taken from an answer. The hosted page takes cards only and always asks for the card code (`hostedPaymentPaymentOptions` with `cardCodeRequired`, `showCreditCard` and no `showBankAccount`), because a bank account payment could not be refunded by this plugin. The payer's e-mail address, when the host knows a plain one, is sent as `customer.email`, with the host's customer reference as `customer.id` when it is letters and digits within twenty characters (a longer one is left out, never cut). The payer's name (split at its last word), phone number (up to 25 characters) and billing country (a two letter code) prefill `billTo`. The invoice lines are sent as `lineItems` only when there are at most thirty and they add up to the amount exactly, otherwise they are left out. The labels of the receipt and cancel buttons follow `PaymentInstruction.Language` (English, Russian, Armenian, German, French, Spanish, Italian, Portuguese, Dutch and Polish; anything else gets English). |
| Read the status | `getUnsettledTransactionListRequest`, `getSettledBatchListRequest`, `getTransactionListRequest`, then `getTransactionDetailsRequest` | Authorize.Net cannot be searched by invoice number, so the plugin reads the unsettled transactions and the batches settled in the last thirty days page by page and keeps the lines made under the payment's invoice number. A list the client will not read to its end (more than ten pages of 1000 lines, a full page without a total) is raised, never read as "not there". A captured transaction (`capturedPendingSettlement` or `settledSuccessfully`) is read in detail and is `Paid` only when its transaction id and invoice number are the ones asked for, its amount reads exactly and is above zero, and its currency is the configured one. Anything else that says captured is `Pending` and logs a warning, so it credits nothing. A payment nobody has paid has no transaction at Authorize.Net and is `Pending`, never `Declined`. `declined`, `voided`, `expired`, `failedReview` and `generalError` are `Declined` when every transaction of the payment is one of them. Reviews, held payments, a failed settlement and every unknown status are `Pending`. Two different captured transactions under one invoice number, and a refusal or an outage while reading, are raised so the host asks again. |
| Test Connection | `getMerchantDetailsRequest` | The plugin reports its state through `IPluginStatus`: healthy when Authorize.Net accepts the credentials of the mode, degraded when the account does not list the configured currency or is in test mode while the plugin is in production mode, unavailable when the credentials are refused, a setting is missing or Authorize.Net cannot be asked. |
| Refund | the lists as above to find an earlier refund under the same reference (always), the transaction id the host holds (`RefundInstruction.TransactionId`) or else the lists to find the payment, then `getTransactionDetailsRequest`, then `createTransactionRequest` with `refundTransaction` | Full or partial, in the payment's currency, only for a payment that has settled (`settledSuccessfully`) and was paid by card: the refund carries the last four digits of the card, `XXXX` as the expiration date and the transaction id. A payment that is captured but not yet settled (`capturedPendingSettlement`) cannot be refunded in part and is refused until it settles, but a full refund of it (the whole amount, nothing refunded before) is sent as `voidTransaction`, which cancels it before the payer is charged; the reference of a void is the id of the transaction it cancelled, and a retry that finds the payment `voided` answers the same id and sends nothing. A refund is refused when it, with what the host has already refunded, is more than the payment holds, or when the amount of the payment cannot be read. Authorize.Net has no idempotency key: the host's refund id is digested into a reference of twenty characters (`R` and nineteen hexadecimal digits) that is sent as the refund's `invoiceNumber`, and every call first looks that number up in the same lists and answers the transaction id of a refund it finds without sending anything. A lookup that fails sends nothing. The overload without a refund id gives every call its own, so two refunds of one amount are both made. |

Amounts: the host's minor units are converted with the currency's ISO 4217 exponent (two decimals for every currency the
plugin offers). Authorize.Net takes the
value as text with those decimals (`10.50`). An amount it reports with more decimals is not rounded and is not credited.

The transaction details do not repeat the currency of a transaction, so a paid status carries the currency this plugin
charges in, which is the one it asked for.
It must be the currency of the Authorize.Net merchant account; Test Connection compares it with the currencies the
account lists.

## The payment page and the form POST

Authorize.Net documents that the payer is sent to the payment page by an HTML POST of the form token to
`https://accept.authorize.net/payment/payment`. The plugin answers a form post session (`PaymentSessionKind.FormPost`,
SDK 3.7.0): the action is the payment page address of the mode, built from the mode and never taken from an answer, and
the one field is `token`. The host renders the form and the payer's browser posts it.

The form token is issued for one payment and lapses after fifteen minutes. It is a hidden form field, and it is never
written to a log.

## Response codes

A refusal is classified only from an explicit table of the codes Authorize.Net documents at
https://developer.authorize.net/api/reference/responseCodes.html (`AuthorizeNetResponseCodes`). Every code in the table
is taken from that page. A refusal with a code that is not in the table is not understood: it is raised as an unusable
answer, and the text of the code is never repeated.

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `mode` | select: `sandbox`, `production` | yes | Which environment is used: its API address, its payment page and its credentials. An empty value or any other value is refused, so the plugin never guesses an environment. |
| `sandbox_login_id` | text | for sandbox mode | The API login ID of the sandbox account. |
| `sandbox_transaction_key` | secret | for sandbox mode | The transaction key of the sandbox account. Stored encrypted by the host and never logged. |
| `production_login_id` | text | for production mode | The API login ID of the production account. |
| `production_transaction_key` | secret | for production mode | The transaction key of the production account. Stored encrypted by the host and never logged. |
| `sandbox_signature_key` | secret | no | The Signature Key of the sandbox account, which verifies the webhook. Without it every webhook is refused. Stored encrypted by the host and never logged. |
| `production_signature_key` | secret | no | The Signature Key of the production account, which verifies the webhook. Without it every webhook is refused. Stored encrypted by the host and never logged. |
| `currency` | select (10 currencies) | yes | The one currency the plugin charges in: AUD, CAD, DKK, EUR, GBP, NOK, NZD, PLN, SEK or USD. It must be the currency of the merchant account. An empty value is refused like a wrong one; there is no default currency. The host offers Authorize.Net only for invoices in this currency. |

Each mode reads the credentials of its own environment and of no other: a sandbox call can never carry production
credentials, and a missing credential is refused
naming the setting. Pasted values are trimmed.

## State kept by the plugin

When a status read finds a payment captured, the plugin keeps the transaction id in the host's plugin store under
`authorizenet:transaction:<reference>`. A later status read and a refund without a host transaction id use it, so
finding the payment of a refund does not depend on how far back the transaction lists reach (thirty days of
settlements). The retry lookup of a refund still reads the lists. A payment the plugin never saw paid is found through
the lists as long as they reach. The refund lookup and a status read of a payment that is not in the store read the
lists, which is one call for the unsettled transactions, one for the batch list and one for every batch settled in the
last thirty days; the host's reconciliation backs off between its asks.

An entry is never removed. It only points at the transaction, and the transaction id of a payment does not change. The
state is not kept: every status read asks Authorize.Net for the details of the kept transaction, and a refund reads the
details too.

An entry also says that the host was told the payment was paid. A payment with an entry that Authorize.Net later voids
(`voided`), returns (`returnedItem`) or fails to settle (`settlementError`) is answered `Reversed`
(`GatewayPaymentState.Reversed`, SDK 3.19.0), and the host reverses the recorded payment and reopens the invoice after
its own read. A payment without an entry that reads the same is declined or pending, as it never took the money. The one
void the host asks for itself, the full refund of an unsettled payment, is marked in the store (`authorizenet:voided:`
followed by the reference) before it is sent, so the host's own refund is never read back as a reversal. Authorize.Net
has no charge-back status in a transaction; a charge-back is not seen by this plugin.

## Decisions and what is not built

- **Saved cards** are kept in a customer profile of the Customer Information Manager. The customer reference is the
  customer profile id (`createCustomerProfileRequest`, a client that has one gets it back) and the method reference is
  the payment profile id. The payer saves a card while paying: with `PaymentInstruction.SavePaymentMethod` and a
  customer reference, the hosted page request carries `transactionRequest.profile.customerProfileId` and
  `hostedPaymentCustomerOptions.addPaymentProfile`, and the paid status reports the card in `SavedMethod`. Cards are
  listed live (`getCustomerProfileRequest`, the card and its expiry are masked by Authorize.Net, so a method has no
  expiry), made the default (`updateCustomerPaymentProfileRequest` with the card masked) and removed
  (`deleteCustomerPaymentProfileRequest`). A card is charged with `createTransactionRequest` and the profile, with
  `processingOptions.isSubsequentAuth` set because the merchant starts the charge. `subsequentAuthInformation` is not
  sent: its reasons describe industry practice charges (resubmission, delayed charge, reauthorization, no show), and
  for a profile Authorize.Net keeps the network transaction id and the original amount of the first transaction
  itself and sends them to the card network. The charge is stamped with an invoice number made from the host's
  idempotency key, and a retry finds it there before it sends anything.
- **A card cannot be added on its own yet.** The page where the payer enters a card without paying
  (`getHostedProfilePageRequest`) opens with a form POST of a token, which `SaveMethodSession` cannot describe
  (`SaveMethodMode` is `EmbeddedToken` or `Redirect`; innovayse/hostpanel-sdk#95), so `BeginSaveMethodAsync` refuses
  with `NotSupportedException`.
- **The webhook does not feed the ledger.** An entry means the host was told the payment was paid, which is what makes a
  later void a reversal; an entry written from a delivery would make a payment voided before the host saw it paid look
  reversed. The webhook only asks the host to read the order, which is what reports a reversal sooner.
- **Recurring billing through Authorize.Net (`ARBCreateSubscriptionRequest`) is not planned.** The host creates its own
  renewal invoices and decides what to charge, so a second schedule at Authorize.Net would only disagree with it.
- **Held transactions** (`FDSPendingReview`, `FDSAuthorizedPendingReview`) stay `Pending`: the SDK has no held state
  yet, so the plugin has nothing to report and `updateHeldTransactionRequest` has no caller.
- **CAPTCHA, billing address options, Accept.js and eCheck** are not used. The hosted page asks for the card code only;
  a bank account payment is switched off because this plugin refunds cards only.

## Webhook

The webhook is a hint and never settles a payment. Settlement stays the host's polling of `GetStatusAsync`, which always
reads Authorize.Net's own state; the webhook only asks the host to make that read sooner.

To use it, create a Signature Key under Account, Settings, Security Settings, General Security Settings, API Credentials
and Keys, save it in the `sandbox_signature_key` or `production_signature_key` setting of the mode in use, and add a
webhook endpoint under Account, Settings, Webhooks that points at the plugin callback,
`https://<your panel>/api/plugins/authorizenet/callback/webhook`, subscribed to the payment events
(`net.authorize.payment.*`). The plugin declares the `endpoints` capability and that one callback route, and no
external origin.

What a delivery goes through, in this order:

1. A body larger than 256 KiB is refused before it is hashed.
2. Authorize.Net signs every delivery with `X-ANET-Signature: sha512=` followed by the HMAC SHA-512 of the raw body made
   with the Signature Key, used as text
   (https://developer.authorize.net/api/reference/features/webhooks.html). The plugin recomputes it from the raw bytes
   and compares in constant time. The hexadecimal digits are compared without regard to case. A missing header, a
   header sent twice, a wrong prefix, a wrong length or a wrong digest is refused with `400` and the plain text
   `Invalid webhook`, which says nothing about why. A plugin with no Signature Key for its mode refuses every delivery
   the same way.
3. A signed payment notification names the transaction by its id and carries no invoice number. The plugin reads that
   transaction (`getTransactionDetailsRequest`), checks the answer is for the id it asked about and that its invoice
   number is a payment reference this plugin could have issued, and asks the host to read that order. Nothing else is
   trusted from the body, and nothing is written to the plugin store.
4. Every other signed event, a payment event without a usable transaction id, a transaction of another origin and a host
   that does not offer the order read request are acknowledged with `200` and ignored, so Authorize.Net does not
   deliver them again.
5. If Authorize.Net cannot be reached or refuses the read, or the credentials are not saved, the delivery is answered
   with `503` and `Try again later`, so Authorize.Net delivers it again (three times at three minute intervals, then at
   longer ones). The log line holds the failure kind and code only.

A delivery repeated any number of times does the same thing each time: it asks the host to read the same order again.
That is safe because the read changes nothing and a paid state is decided only by Authorize.Net's own transaction.

## Assumptions to verify in the sandbox

These follow Authorize.Net's published documentation and have not been run against Authorize.Net from this repository,
because the tests never reach the network. Running them needs a sandbox account, which the last change did not have,
so each one stays listed until someone runs it; an assumption that fails is fixed in the code and covered by a test:

- The payment page opens from a POST of the `token` field to `https://accept.authorize.net/payment/payment`, as
  Authorize.Net documents. This has
  not been run against Authorize.Net from this repository.
- The JSON answers are not wrapped in the name of the request (`token`, `transaction`, `transactions`, `batchList` and
  `transactionResponse` are top-level members), start
  with a byte order mark that the client removes, and carry `messages.message` as a list.
- The unsettled list and the batch transaction list carry the `invoiceNumber` of every transaction, and a list without a
  total (`totalNumInResultSet`) holds the whole
  of a page shorter than 1000 lines. An empty list may omit its `transactions`.
- A refund sent with `order.invoiceNumber` keeps it, and is listed under it with the status `refundPendingSettlement` or
  `refundSettledSuccessfully`. The retry lookup
  relies on this.
- A refund of a settled card transaction needs only the transaction id, the last four digits and a masked expiration
  date, and the card number in the transaction
  details ends in the four digits (`XXXX1111`).
- The members of every JSON object are read in the order Authorize.Net's schema lists them, which is the order the
  plugin writes them in (`billTo`: first name, last name, country, phone number; `transactionRequest`: order, line
  items, customer, billing address).
- The hosted page request accepts `customer.id`, the `billTo` name, country and phone number, and `lineItems`, and
  Authorize.Net checks the line items against the amount: they must add up to it exactly, which the plugin
  guarantees before it sends them. This has not been run against Authorize.Net.
- The length limits used are the documented ones: name parts 50, phone number 25, customer id 20, customer e-mail 255,
  order description 255, item name 31, item description 255 and at most 30 line items. A text is cut to a limit
  without splitting a character; a value that would be wrong when cut is left out. Whether the page refuses any of
  them has not been checked.
- `hostedPaymentReturnOptions` with a return address and a cancel address sends the payer back to the host from the
  receipt page and from the cancel button, and the
  hosted request takes `currencyCode`.
- The details of a captured transaction carry a `settleAmount` or an `authAmount`, and that amount is the amount paid.
- `getMerchantDetailsRequest` answers `isTestMode` as a boolean and `currencies` as a list of alphabetic codes; an
  answer without `isTestMode` is treated as unusable.
- A `voidTransaction` of a `capturedPendingSettlement` transaction is approved with response code `1`, and its answer
  carries the id of the transaction it cancelled (the Authorize.Net reference shows the same id as `refTransId`); the
  voided transaction then reads `voided`.
- `hostedPaymentPaymentOptions` takes `cardCodeRequired`, `showCreditCard` and `showBankAccount` as booleans, and the
  button labels in `hostedPaymentReturnOptions` may hold non-Latin text.
- `customer.email` is accepted in the `transactionRequest` of the hosted page request, after `order`.
- A duplicate `createCustomerProfileRequest` (message `E00039`) answers the id of the existing profile as
  `customerProfileId`.
- `getTransactionDetailsRequest` carries `profile.customerProfileId` and `profile.customerPaymentProfileId` for a
  payment that saved its card, and `getCustomerProfileRequest` carries `payment.creditCard.cardNumber` masked as
  `XXXX` and the last four digits, `cardType` with `includeIssuerInfo`, and `defaultPaymentProfile`.
- An `updateCustomerPaymentProfileRequest` that sends the card masked (`XXXX1111`, `XXXX`) and
  `defaultPaymentProfile` keeps the stored card and only sets the default.
- A declined stored card charge answers the response code `2` and one held for review `4`, with the transaction id.
- `processingOptions.isSubsequentAuth` is written as the text `true`, as in Authorize.Net's examples, and comes after
  `order` in the `transactionRequest`.

## Marketplace listing

The cover and three screenshots, each 1600 by 1000 pixels, are in `screenshots/` and ship in the package; their editable
SVG sources are in `design/`. Only generic
example data is shown.

## Brand assets

The plugin icon is the official square Authorize.Net app icon, a PNG taken from the Authorize.Net website and used
unaltered. The cover and the screenshots show the official Authorize.Net logo, unaltered. It comes from the
Authorize.Net website, which offers no brand page or
logo pack: https://www.authorize.net/content/dam/anet2021/images/logos/anet-logo-white.svg (dark letters, for the light
screenshots) and
https://www.authorize.net/content/dam/anet2021/images/logos/anet-logo-footer.svg (white letters, for the dark cover and
hero). The line "A Visa Solution" is a part of the official logo. The Authorize.Net name and logo belong to their
owner and are used here only to identify the
service this plugin connects to; they are not licensed under this repository's license.

## Development

Rules for changing this repository are in [rules/](rules/README.md). Build and test in a container with the repository's
`.editorconfig`; warnings are errors:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

Releases are made only by a maintainer, as described in [rules/plugin.md](rules/plugin.md).
