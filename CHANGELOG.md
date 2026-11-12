# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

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
