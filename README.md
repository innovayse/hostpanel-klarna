# Klarna payment plugin for hostpanel

A `Payment` plugin (`IPaymentPlugin`, `IPaymentCancelPlugin`, plus `IPluginEndpoints` for the status callback) built on
the public `Hostpanel.Sdk` 3.19.0. It ships as its own signed plugin package and is not part of the host
(innovayse/hostpanel#1094). Operator documentation: [`docs/payments/klarna.md`](docs/payments/klarna.md).

## Layout

| Path | What it is |
|---|---|
| `src/Hostpanel.Plugins.Klarna/plugin.json` | Manifest v2: settings, locales, the `endpoints` capability and the `POST /status` callback route. |
| `src/Hostpanel.Plugins.Klarna/KlarnaPaymentPlugin.cs` | Entry point: create, status, refund, cancel, callback dispatch. |
| `Configuration/` | Settings reading and checks, regions, environments, the market (country, currency, region) table, API base addresses. |
| `Api/` | The Klarna HTTP client (`PluginHttp`: deadlines, bounded bodies, final host check, no redirects) and the wire types. |
| `Payments/` | Session building, status mapping, the per-payment record kept in the plugin store, hashing and the callback token. |
| `Callbacks/` | The status callback handler. |
| `tests/` | xUnit tests against a local Kestrel `StubHttpServer`. |

## Flow

1. `CreatePaymentAsync`: `POST /payments/v1/sessions` (one `digital` line equal to the amount, `merchant_reference1` =
   order number, `intent: buy`), then `POST /hpp/v1/sessions` with `payment_session_url` pointing at it,
   `options.place_order_mode: CAPTURE_ORDER`, every `merchant_urls` payer address = the host's return URL, and
   `status_update` = `{CallbackBaseUrl}/status?order={sha256(orderNumber)}&token={random}` when the host gives an https
   callback base. The HPP session id is the gateway order id. A record (order number, amount, currency, session id,
   redirect, SHA-256 of the token) is stored for 30 days. A retry with the same order number returns the open or
   completed session instead of creating a second one.
2. `GetStatusAsync`: `GET /hpp/v1/sessions/{id}`; `COMPLETED` leads to `GET /ordermanagement/v1/orders/{order_id}`.
   `Paid` only when `merchant_reference1`, `purchase_currency` and `order_amount` equal the record, `fraud_status` is
   `ACCEPTED` and `captured_amount` equals the amount. A mismatch is `Declined` (`MISMATCH`). Unreachable Klarna,
   unreadable answers, a 404 and a missing record are `Pending`, never `Paid`.
3. `RefundAsync(RefundInstruction)`: reads the order; a refund whose `reference` equals the `RefundId` already exists, so
   its id is returned; otherwise `POST .../refunds` with `Klarna-Idempotency-Key: {RefundId}` and `reference: {RefundId}`,
   answering the `Refund-Id` header (or the refund found by reference).
4. `CancelPaymentAsync`: `COMPLETED` is `NotCancellable`; ended sessions are `AlreadyCancelled`; otherwise
   `DELETE /hpp/v1/sessions/{id}`.
5. Callback `POST /status`: the token is compared in constant time with the stored hash, the body's `session.session_id`
   must equal the record's session, `event_id` is de-duplicated (`IPluginStoreAdvanced.SetIfAbsentAsync`, 1 day), then
   `IPluginHostPaymentApi.RequestOrderReadAsync`. The callback never marks anything paid.

## Security notes

- Credentials are `secret`/`text` settings read through `PaymentGatewayBase.GetConfig`; `KlarnaSettings` prints them as
  `***` (`[SecretMember]`). They go only into the `Authorization` header to the one Klarna origin chosen from the
  settings. Exceptions carry the operation, status, Klarna error code and correlation id, never Klarna's messages or
  request data. No payer data (e-mail, name, phone, tax id) is sent to Klarna or logged.
- Redirects are not followed; `PluginHttp.EnsureFinalHost` checks the answering host; bodies are capped at 256 KiB and
  calls at 20 s.

## Verification status of the Klarna API shape

Verified against Klarna's published material (December 2026):

- Base URLs per region and environment: https://docs.klarna.com/api/api-urls/
- HPP endpoints, `SessionCreationRequestV1` (`payment_session_url`, `merchant_urls.{success,cancel,back,failure,error,status_update}`,
  `options.place_order_mode` = `PLACE_ORDER | CAPTURE_ORDER | NONE`), `SessionCreationResponseV1` (`session_id`,
  `redirect_url`), `SessionResponseV1` (`status` = `WAITING, BACK, IN_PROGRESS, MANUAL_ID_CHECK, COMPLETED, CANCELLED,
  FAILED, DISABLED, ERROR`, `order_id`): the HPP OpenAPI document.
- Status callback: `POST`, body `{ event_id, session }`, no signature, one-time token in the URL recommended, up to 4
  attempts: https://docs.klarna.com/hosted-payment-page/api-documentation/status-callbacks
- KP `session_create` (required `order_amount`, `order_lines`, `purchase_country`, `purchase_currency`; line required
  `name`, `quantity`, `unit_price`, `total_amount`; `intent` enum) and `merchant_session` (`session_id`): the KP OpenAPI
  document.
- Order Management: `Order` (`status` enum, `fraud_status`, `order_amount`, `captured_amount`, `refunded_amount`,
  `purchase_currency`, `merchant_reference1`, `refunds[]`), refunds `POST` with optional `Klarna-Idempotency-Key`,
  `201` with `Location` and `Refund-Id` headers, `RefundObject.reference`, `ErrorMessageDto`: the Order Management
  OpenAPI document.

**Not verified, check in the playground before production:**

- The market table in `KlarnaMarkets` (which countries and currencies each region serves) is from Klarna's market list
  as known to the author, not from an API answer. A wrong entry is refused at Klarna, never charged wrongly.
- That HPP `merchant_urls` must be https (the plugin requires it) and that the return URL without placeholders is
  accepted.
- The exact answer status of `DELETE /hpp/v1/sessions/{id}` (the plugin accepts any 2xx and treats 404 as already gone).
- Whether a completed HPP session can later answer 404 (the plugin then reports `Pending`, not `Declined`).
- The locale `{language}-{country}` (for example `sv-SE`) for every market; Klarna may refuse a language it does not
  offer in a country.
- Whether HUF is charged in two minor-unit digits by Klarna (ISO 4217 says two).
- The test answer bodies follow the documented schemas and enum values; they are not captured playground traffic.
- Nothing has been run against the Klarna playground yet.

## Host requirement

The plugin needs Hostpanel **0.12.0** or later (`minHostVersion`), the first host release that ships
`Hostpanel.Sdk` 3.19.0 according to the SDK's `PluginSdkHostReleases` table. The SDK is pinned to exactly 3.19.0 in
`Directory.Packages.props`; moving the pin means moving `minHostVersion` with it.

## Settings

Configured on the Integrations page after installing the plugin. The full operator guide is
[docs/payments/klarna.md](docs/payments/klarna.md).

| Key | Type | Required | Meaning |
|---|---|---|---|
| `apiUsername` | text | yes | The Klarna API username (UID) of the selected region. |
| `apiPassword` | secret | yes | The API password of that username. Stored encrypted by the host and never logged. |
| `region` | select: `eu`, `na`, `oc` | yes | The Klarna region of the account; default `eu`. |
| `environment` | select: `playground`, `production` | yes | Playground (test) or production; default `playground`. |
| `purchaseCountry` | text | yes | ISO 3166-1 alpha-2 country of the Klarna account; it fixes the currency charged. |

## Testing status

Tested against vendor test environment: not yet.

The unit tests run the plugin against a local stub of the Klarna API. Before the first live use, run through the
assumptions listed above and in the operator guide on a Klarna test account.

## Brand assets

The Klarna name and logo belong to Klarna Bank AB and are used here only to identify the service this plugin connects to;
they are not licensed under this repository's license. The icon, the cover and the screenshots show the official Klarna
payment badge, unaltered: the file Klarna publishes on its own asset host for checkout pages
(`https://x.klarnacdn.net/payment-method/assets/badges/generic/klarna.svg`), which Klarna's partner documentation offers as
"the collection of Klarna logos provided here for building the checkout page"
(`https://docs.klarna.com/resources/marketing-tools/global-marketing-assets/brand-guidelines/`, brand portal
`https://brand.klarna.com/`). The icon is that file with only `role="img"` added to the root. The design sources in
`design/` use its path data character for character inside a group whose `transform` only sets position and size, and the
cover and the screenshots in `screenshots/` are rendered from them at 1600 by 1000. `BrandAssetsTests` pins the path data.
The Klarna brand portal itself is a script-driven page that cannot be downloaded from automatically, so the badge was
taken from the asset host above.

## Development

Rules for changing this repository are in [rules/](rules/README.md). Build and test in a container with the
repository's `.editorconfig`; warnings are errors:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

CI (`.github/workflows/ci.yml`) builds, tests and stages the unsigned package on every pull request. Releases are made
only by a maintainer by pushing a `vX.Y.Z` tag: `.github/workflows/release.yml` builds, tests, packs, signs the package
with the `PLUGIN_SIGNING_KEY` secret of the protected `release` environment, attaches the zip to the GitHub release
and uploads it to the marketplace, as described in [rules/plugin.md](rules/plugin.md).

License: proprietary, all rights reserved by Innovayse (see `LICENSE`).
