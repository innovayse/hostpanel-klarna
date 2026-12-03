# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0]

The first release; the version in `plugin.json` and the project is 1.0.0, and the release tag is `v1.0.0`.

### Added

- Klarna payment plugin published by Innovayse: pay now, pay later and instalment payments through the Klarna Hosted
  Payment Page, with status reads, refunds, cancellation of an open session and the `POST /status` callback.
- Built on `Hostpanel.Sdk` 3.19.0, manifest version 2, for host 0.12.0 or later. Not yet tested against the vendor's test environment.
- A payment or refund whose instruction names a currency other than the account's market currency is refused before Klarna
  is called, and a refund is refused for an order in another currency (`PaymentInstruction.Currency` and
  `RefundInstruction.Currency`, SDK 3.19.0).
- A status callback whose read request to the host fails releases its event mark, so Klarna's retry is handled again.
