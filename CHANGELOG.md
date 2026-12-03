# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.5.0]

### Added

- Saved cards through `IStoredCredentialPlugin` (capability `storedCredentials`), kept in a customer profile of the
  Customer Information Manager: `EnsureCustomerAsync`, `ListMethodsAsync`, `SetDefaultMethodAsync`,
  `RemoveMethodAsync`, `ChargeAsync` and `FindChargeAsync`. A stored charge is flagged `isSubsequentAuth` and is made
  safe to retry through its invoice number. A card cannot be added on its own yet (`BeginSaveMethodAsync` refuses),
  because the SDK cannot describe a form POST save session.
- Saving a card while paying: a payment with `SavePaymentMethod` and the customer profile id as customer reference
  offers the payer to save the card, and the paid status reports it as `SavedMethod`.
- A payment that was reported paid and is later voided, returned or fails to settle is answered `Reversed`. The host's
  own void of an unsettled payment as a refund is not a reversal.

### Changed

- Built on `Hostpanel.Sdk` 3.19.0; `minHostVersion` is 0.12.0 and the manifest names `sdkPackageVersion` 3.19.0.
- The ledger documentation says when an entry is used and why nothing invalidates it.

## [1.4.0]

### Added

- A webhook route, `POST /api/plugins/authorizenet/callback/webhook`. It verifies `X-ANET-Signature` (the HMAC SHA-512
  of the raw body made with the Signature Key) in constant time, refuses a missing, repeated or wrong signature with a
  plain `400`, and for a signed payment event reads the named transaction and only asks the host to read the order. It
  never settles a payment. A read that cannot be made is answered with `503` so Authorize.Net delivers the event again.
- The settings `sandbox_signature_key` and `production_signature_key`, the Signature Keys that verify the webhook of
  each mode.
- Tests for a retried payment creation and for an unreachable Authorize.Net on creation.

## [1.3.2]

### Fixed

- `minHostVersion` is now 0.10.0, the first host release that ships Hostpanel.Sdk 3.11.0. The marketplace refuses a
  package whose minimum host is older than that, so the earlier value of 0.8.0 could not be published.

## [1.3.1]

### Changed

- The listing icon is now the brand's official square app icon instead of a wide wordmark, so it stays readable at
  small sizes and on dark backgrounds.

## [1.3.0]

### Added

- The hosted payment page is prefilled with what the host knows about the payer: the name (split at its last word),
  the phone number and the billing country go to `billTo`, and the host's customer reference goes to `customer.id`.
  A value that Authorize.Net would refuse is left out and never fails the payment. A customer reference longer than
  twenty characters or with anything but letters and digits is left out, never cut.
- The invoice lines are sent as `lineItems` when there are at most thirty and they add up to the amount exactly.
  Otherwise they are left out whole, so the page never shows lines that do not match the amount charged.

### Changed

- A refund uses the transaction id the host holds (`RefundInstruction.TransactionId`) when it is a transaction id, so
  the payment lookup no longer depends on the plugin store or on how far back the transaction lists reach. The search
  for an earlier refund of the same reference still reads the lists. The transaction is still
  read and must belong to the payment, so a wrong id cannot refund another order. A refund without a usable id looks
  the transaction up as before.
- The client tax id and the due date are not sent: the hosted payment page request has no field documented for them.

## [1.2.0]

### Changed

- `minHostVersion` is now 0.8.0, the first host release that ships `Hostpanel.Sdk` 3.11.0. The plugin uses
  `PluginMoney` from the SDK, which a host with an older SDK does not have, so it would fail on such a host.
- The plugin is built on `Hostpanel.Sdk` 3.11.0.
- The decimal text of an amount is written and read by the SDK's `PluginMoney`, so the plugin no longer carries its
  own minor unit arithmetic or the number of decimals kept on each currency. The list of currencies and the rule that
  an amount must be above zero stay in the plugin. Amounts are written and read as before. A value with a leading or a
  trailing dot, such as `.50` or `50.`, is now read as unknown instead of being parsed.

## [1.1.0]

### Added

- Test Connection through `IPluginStatus`: the plugin reads `getMerchantDetailsRequest` with the saved credentials and
  reports healthy, degraded (the account does not list the configured currency, or it is in test mode while the plugin
  is in production mode) or unavailable (credentials refused, a setting missing, Authorize.Net not reachable).
- A full refund of a payment that is captured but not settled yet is sent as `voidTransaction`, so a refund asked for
  within a day is no longer stuck. A retry that finds the payment voided answers the same reference and sends nothing.
  A partial refund of an unsettled payment is still refused until it settles.
- The hosted payment page now asks for the card code, shows cards only and sends the payer's e-mail address as the
  customer e-mail when the host knows a plain one.
- The receipt and cancel button labels follow the host's language (English, Russian, Armenian, German, French,
  Spanish, Italian, Portuguese, Dutch and Polish; other languages get English).
- Unit tests for the request bodies, the scalar text converter and the API exception, which were only covered
  indirectly.

### Changed

- An empty `currency` setting is refused like a wrong one. The silent fallback to US dollars is removed.
- `rules/plugin.md` now says that `sdkVersion` is the plugin contract level (`1.0`), not the version of the SDK package.
- The README records what happens to the kept transaction when a payment is voided or reversed later (nothing is
  kept but the id, the details decide), and which items are not built and why: webhooks, saved cards, recurring billing
  through Authorize.Net, held transactions, CAPTCHA, Accept.js and eCheck.

## [1.0.0]

The first release; the version in `plugin.json` and the project is 1.0.0, and the release tag is `v1.0.0`.

### Added

- Refusals are classified only from an explicit table of the response and error codes documented at
  https://developer.authorize.net/api/reference/responseCodes.html; a code that is not in the table is raised as an
  unusable answer. Status words are read through an explicit table too.
- Authorize.Net payment gateway plugin published by Innovayse, built against `Hostpanel.Sdk` 3.7.0, manifest version 2.
- Payments through the Accept Hosted payment form: `getHostedPaymentPageRequest` over the JSON API with the order number
  as invoice number, the payer
  returned to the host's address, and the payer sent to the payment page of the mode by a form post
  (`PaymentSessionKind.FormPost`) that carries the form token
  as the `token` field, as Authorize.Net documents.
- A status read that finds the payment's transactions by invoice number among the unsettled transactions and the batches
  settled in the last thirty days,
  then reads the captured one with `getTransactionDetailsRequest`. A payment nobody has paid has no transaction and is
  `Pending`, never `Declined`.
- `Paid` only for a captured transaction whose id and invoice number are the ones asked for, with an amount that reads
  exactly and is above zero, in the
  configured currency; otherwise `Pending` with a warning. Amounts are never rounded.
- The captured transaction of a paid payment is kept in the plugin store, so a later refund does not depend on how far
  back the transaction lists reach.
- Full and partial refunds of a settled card payment with `refundTransaction`, safe to retry: the host's refund id is
  digested into the refund's invoice
  number, and every call looks that number up before it sends. A lookup that fails sends nothing.
- Typed settings: mode, a login id and a transaction key for each of the sandbox and production environments, and
  currency, with English, Russian and
  Armenian texts. Sandbox and production use their own hosts and their own credentials, and an empty or unknown mode is
  refused.
- No webhook and no external origins: settlement is the host's polling of the status.
- The plugin icon, the cover and the screenshots show the official Authorize.Net logo from the Authorize.Net website,
  unaltered.
- Marketplace listing: a cover and three screenshots of 1600 by 1000 pixels in `screenshots/`, with their SVG sources in
  `design/`, shipped in the package.
  `PluginListingTests` pins the tags, the sizes and the images.
- Unit tests over a fake HTTP handler, a layer architecture test, the house rules in `rules/`, `ci.yml` and a signed
  `release.yml`.
