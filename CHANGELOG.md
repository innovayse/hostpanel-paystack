# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0]

### Added

- Saved cards for renewals (`IStoredCredentialPlugin`, capability `storedCredentials`). The customer of a client is found or created by email; a payment the host asks to keep the card of is marked in the transaction metadata and, once paid, reports the card as the saved method when Paystack recorded the payment for the same customer and the authorization is reusable and unexpired; saved cards are listed live from the customer, one is made the default (kept in the plugin store), removed (deactivated, only when it is the customer's own) and charged without the payer with `POST /transaction/charge_authorization`. A charge uses a reference made from the host idempotency key and reads it first, so a retry never charges twice; `FindChargeAsync` answers by the same reference. A standalone save is not possible at Paystack and is not supported.
- `channels` setting: the checkout channels to offer, sent for each payment only when they work in the currency of the payment.
- `split_code` and `subaccount` settings: share every payment, and every charge of a saved card, with a split or a subaccount. Both set, or a malformed code, refuses the payment.
- `all_currencies` setting and multi-currency support from `Hostpanel.Sdk` 3.19.0: with it on, `AcceptsCurrency` accepts GHS, KES, NGN, USD and ZAR and the payment and the charge use the currency of the invoice; a paid status is trusted in any accepted currency.
- `IPaymentReturnPlugin` (capability `paymentReturn`): the `reference` and `trxref` of the return address are checked against the payment, and a return that names another transaction is not read.
- `IPaymentRefundStatePlugin`: a refund Paystack has queued is reported as pending and read again with `GET /refund/{id}` until it is processed, failed or reversed. A reversed refund moved no money, so a retry makes a new one.
- The webhook also acts on signed `refund.*` events, which ask the host to read the order named by `data.transaction_reference`.

### Changed

- Built on `Hostpanel.Sdk` 3.19.0 and `minHostVersion` is 0.12.0.
- The README says which Paystack behaviours were checked against the Paystack OpenAPI description and which are still to confirm, and why the `mode` setting stays.

### Removed

- The `payer_email` setting. A payment whose payer has no address on file is now refused before any call instead of being recorded under one shared customer, which would have mixed payments and, with saved cards, cards. The host passes the payer's own address.

## [1.3.0]

### Added

- A webhook for `charge.success`. The plugin declares the `endpoints` capability and one callback route, `/webhook`. A delivery is checked against the `x-paystack-signature` header, the HMAC SHA-512 of the raw body made with the secret key, so there is no new setting. A signed `charge.success` for a reference this plugin could have made asks the host to read that order now. The webhook never marks a payment paid: the host reads the status itself, and the plugin works the same without the webhook. A missing or wrong signature is refused with a plain answer, and every other signed event is acknowledged and ignored. The webhook address is pasted in the Paystack dashboard under Settings, API Keys and Webhooks.

### Changed

- `minHostVersion` is 0.8.0, because the webhook asks the host to read an order through the payment host API that comes with that version. A host that ignores the request is still covered by the status call.

## [1.2.0]

### Changed

- Built on `Hostpanel.Sdk` 3.11.0. `minHostVersion` is unchanged. Nothing else in the plugin changes: Paystack counts amounts in the host's own minor unit and the plugin only checks that a reported amount is a whole number, so it has no conversion of its own to replace, and it really implements the refund overload without a refund id, so that stays.

## [1.1.0] - 2026-11-20

### Added

- The transaction metadata carries the order number and the description (cut to 255 characters) as custom fields, so a payment can be matched with its invoice in the Paystack dashboard.
- A description longer than 255 characters is cut on a character boundary, so an emoji or a letter with its accent is never split in half.

### Changed

- The API client is built once per secret key and reused, and a new one is built when the key changes, instead of a new client on every call.
- The documentation says why the `mode` setting stays beside the key: it is the operator's stated intent and the key is checked against it, so a live key in an install meant for testing is refused. It also says that the payment language and the customer reference of the instruction are not used, because the checkout has no language parameter and the plugin saves no payment method.

## [1.0.1] - 2026-11-12

### Changed

- Built on `Hostpanel.Sdk` 3.7.0. `minHostVersion` is unchanged, and a host that does not fill `PaymentInstruction.PayerEmail` still gets the setting as the fallback.
- The payer's own email address from the host is recorded as the customer of a payment. The `payer_email` setting is no longer required and is used only as the fallback for a payment whose payer has no address on file; a payment with neither is refused before any call. The key is not renamed or removed, and an address is never logged.
- The HTTP steps go through the SDK `PluginHttp`: the bounded read of an answer, the check of where it came from, the 30 second deadline on the injected clock and the wrapping of a refused or dropped connection. The plugin's own copies of these steps are removed. A redirect answer is still refused as before, and the plugin keeps its own error type, to which every fault is mapped in one place.
- The tests use the SDK `PluginHttpContract` to check that the client does not follow a redirect.
- The wording about a repeated payment call now says that the host makes the order number unique per attempt, so a duplicate reference can only appear for a repeat within the same second. This is in the README, in the assumptions to verify and in the documentation of the reference builder; behaviour is unchanged.
- A few documentation comments in the sources and the tests are wrapped to the full 120 characters.

## [1.0.0] - 2026-11-12

### Added

- First release: a Paystack payment gateway built on `Hostpanel.Sdk` 3.5.0.
- Start a payment: a transaction for one invoice amount in minor units, sent unchanged, with the host order number as the Paystack reference, so a repeated call for the same order meets Paystack's refusal of a reference it already holds instead of opening a second transaction. The checkout address Paystack returns must be `https`, carry no credentials and be on a Paystack host.
- Read the status: `success` is paid only when the answer names the requested reference, the configured currency and a positive whole amount; otherwise the status stays pending and a warning is logged. Every other status is pending. Only a reference Paystack does not know is declined.
- Refunds with the host refund id written into the merchant note. A retry finds its own refund by that note before anything is sent and answers it, makes a new one when the earlier one failed, and stops without sending when the earlier one is of uncertain outcome or the refund list cannot be read or may be incomplete.
- No webhook: payments settle through the host's status polling, which reads Paystack's own state each time.
- A secret key is accepted only when its prefix matches the mode, `sk_test_` in test mode and `sk_live_` in live mode, before any call.
- Settings: secret key, mode (test or live), currency and customer email, with English, Russian and Armenian labels.
- Safe handling of every answer: a read limit of 1 MiB, a redirect or an answer from another address refused, a 30 second limit on an injected clock, no inner exception on a failure, status words read exactly in lower case, and an error code shown only when it is a short word of safe characters. Rate limits and server failures are told apart from other refusals.
- Marketplace listing: a cover and three screenshots in `screenshots/`, with their editable sources in `design/`.
- The plugin icon, the cover and the screenshots use the official Paystack logomark, unaltered.

### Notes

- The `payer_email` setting holds one address that Paystack records as the customer of every payment. Release 1.0.1 uses the payer's own address from the host instead and keeps the setting only as the fallback.
