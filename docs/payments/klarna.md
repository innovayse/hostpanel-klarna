# Klarna

Accept Klarna pay now, pay later and instalment payments through the Klarna Hosted Payment Page.

> **Test status:** this plugin has **not** been tested against the Klarna playground (test) environment yet. Its unit
> tests run against a local stub server with answer bodies shaped after the Klarna API references. Run a playground
> payment, refund and cancel before enabling production.

## What you need

- A Klarna merchant account in one region: Europe, North America or Oceania.
- The **API username (UID)** and **API password** of that region, created in the Klarna Merchant Portal. Playground and
  production have separate credentials and separate addresses.
- The **purchase country** of the account. It fixes the currency the plugin charges in: one plugin instance charges
  exactly one currency (for example `SE` charges `SEK`).

## Settings

| Setting | What to enter |
|---|---|
| API username | The UID of the region's API credentials. |
| API password | The password of that UID. It is a `secret` setting: the host stores it encrypted and never shows it again. |
| Klarna region | Europe, North America or Oceania: where the account is. |
| Environment | Playground (test) or Production. |
| Purchase country | ISO country code of the account, for example `SE`, `DE`, `US`, `AU`. Must belong to the chosen region. |

A missing or inconsistent setting stops the plugin from starting, with a message that names the setting.

## How a payment works

1. The client pays an invoice. The plugin creates a Klarna Payments session for the invoice amount and a Hosted Payment
   Page session for it in `CAPTURE_ORDER` mode, and the client is redirected to Klarna.
2. On the Klarna page the client picks pay now, pay later or instalments. Klarna places and captures the order.
3. Klarna sends the client back to the panel, and (when the panel has a public https address) notifies the plugin's
   status callback. Neither is trusted: the panel then reads the session and the order from the Klarna API, and marks the
   invoice paid only when the order's reference, amount and currency match the invoice and Klarna's fraud check accepted
   it.

Only the currency of the configured purchase country is offered at checkout.

## Refunds and cancelling

- Full and partial refunds are sent through the Klarna Order Management API with the panel's refund id as idempotency
  key, so a retried refund never refunds twice.
- Cancelling an unpaid payment disables its Klarna page. A payment already completed cannot be cancelled; refund it
  instead.

## When Klarna cannot be reached

The payment stays unpaid (pending) and the panel asks again later. A payment is never marked paid without a confirmed
answer from the Klarna API.

## Limits

- The plugin keeps a small record per payment for 30 days in the panel's plugin store (it holds no card or payer data).
  A payment not completed within that time can no longer be verified and stays unpaid.
- Klarna accepts at most 1 000 000.00 per order line, which is the most one invoice payment can be.
