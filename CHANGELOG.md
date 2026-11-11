# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2026-11-12

### Added

- First release: a Paystack payment gateway built on `Hostpanel.Sdk` 3.5.0.
- Start a payment: a transaction for one invoice amount in minor units, sent unchanged, with the checkout address Paystack returns. The address must be `https`, carry no credentials and be on a Paystack host.
- Read the status: `success` is paid only when the answer names the requested reference, the configured currency and a positive whole amount; otherwise the status stays pending and a warning is logged. Every other status is pending. Only a reference Paystack does not know is declined.
- Refunds with the host refund id written into the merchant note. A retry finds its own refund by that note before anything is sent and answers it, makes a new one when the earlier one failed, and stops without sending when the earlier one is of uncertain outcome or the refund list cannot be read or may be incomplete.
- No webhook: payments settle through the host's status polling, which reads Paystack's own state each time.
- A secret key is accepted only when its prefix matches the mode, `sk_test_` in test mode and `sk_live_` in live mode, before any call.
- Settings: secret key, mode (test or live), currency and customer email, with English, Russian and Armenian labels.
- Marketplace listing: a cover and three screenshots in `screenshots/`, with their editable sources in `design/`.
- The plugin icon, the cover and the screenshots use the official Paystack logomark, unaltered.
