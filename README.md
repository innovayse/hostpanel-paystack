# Hostpanel Paystack plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Discord](https://discord.gg/NfqTkyTgD)

A payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse. Clients pay an
invoice on Paystack's hosted checkout; the plugin reports the payment to the host and refunds it on request. It is an external
plugin: a separate .NET class library that references only the published `Hostpanel.Sdk` package and `Microsoft.Extensions.Http`
(the HTTP client factory). Both are excluded from the package output, because the host already loads them.

- Plugin id: `paystack`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

| Host operation | Paystack API | Notes |
|---|---|---|
| Start a payment | `POST /transaction/initialize` | The amount is the invoice amount in minor units, sent as a JSON number unchanged, with the configured currency, the payer's email from the host (a payment whose payer has no address on file is refused before any call), the host return address as `callback_url` the host order number as the `reference`, and the order number and the description (cut to 255 characters) as `metadata.custom_fields`, so the payment can be matched with its invoice in the Paystack dashboard. The payment language and the customer reference of the instruction are not used: the checkout takes no language parameter, and Paystack links a payment to its customer by the payer email. The host makes the order number unique per attempt, so the reference is the gateway order id and a duplicate reference can only appear for a repeat within the same second, which meets Paystack's refusal of a reference it already holds instead of opening a second transaction. An order number with a character other than letters, digits, `-`, `.` and `=`, or longer than 64 characters, is refused before any call. The payer is sent to `authorization_url`, which must be `https`, on the default port, carry no credentials and name `paystack.com` or a subdomain of it, or the payment is refused with an error. |
| Read the status | `GET /transaction/verify/{reference}` | A `success` transaction that passes the checks in "Settlement" is `Paid`, with the reference, the amount and the currency for the host to compare with the invoice. Every other status, known or not, is pending. A reference Paystack does not know (HTTP 404) is declined; any other refusal and every outage is raised, so the host asks again. |
| Refund | `GET /refund`, `GET /transaction/verify/{reference}`, then `POST /refund` | A refund of the exact amount, with the host refund id written into the merchant note. `processed` is completed; `pending` and `processing` are reported as pending and the host asks again; `failed`, `reversed` and `needs-attention` are never reported as done. |
| Refund state | `GET /refund/{id}` | The state of a started refund by its Paystack refund id: `processed` is completed, `failed` and `reversed` are failed, every other word is pending. The answer must be for that refund and, when it names one, for that transaction. |
| Customer | `GET /customer/{email}`, `POST /customer` | The Paystack customer of a client: found by email, created when unknown. The customer code is the host's customer reference. |
| Saved cards | `GET /customer/{code}`, `POST /customer/authorization/deactivate` | The saved cards of a customer are its reusable, unexpired card authorizations, read live. Removing one deactivates it, and only when it is the customer's own. Paystack has no default card, so the choice is kept in the plugin store. |
| Charge a saved card | `GET /transaction/verify/{reference}`, `POST /transaction/charge_authorization` | A charge without the payer. The reference is made from the host idempotency key and is read first, so a retry of the same attempt never charges twice. `success` is succeeded, `failed` and `reversed` are declined, anything else is pending, and a request Paystack refuses with HTTP 400 is declined. |
| Return of the payer | `GET /transaction/verify/{reference}` | The `reference` and `trxref` of the return address are checked against the payment; a return that names another transaction is not read. The status is always Paystack's own answer. |

Amounts: Paystack counts an amount in the lowest unit of the currency (kobo, pesewas, cents), the same unit as the host's minor
units, so an amount is passed through with no scaling and no rounding. An amount read back from Paystack is used only when it is a
whole positive number that fits the host's unit.

## Decisions the issue left open

- The `mode` setting stays beside the key: the key alone picks the environment at Paystack, so the mode is the operator's stated intent and a live key pasted into an install meant for testing is refused. Removing it would leave one source of truth that cannot tell a typo in the key from a deliberate live install.
- A payment reversed by a charge-back is not reported as `Reversed`. Paystack also writes `reversed` for a transaction the host itself refunded, and the host must not reverse a payment it refunded, so the plugin cannot tell the two apart from the status word and keeps such a transaction pending.
- The payment language is not sent: the checkout takes no language parameter.
- The status words, references, key checks and the refund ledger are still this plugin's own: `Hostpanel.Sdk` 3.19.0 shares only the money arithmetic (`PluginMoney`), which this plugin does not need because Paystack counts in the host's minor unit and nothing is converted.

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `api_key` | secret | yes | The Paystack secret key. Stored encrypted by the host and never logged. A test key starts with `sk_test_` and is the only key accepted while the mode is `test`; a live key starts with `sk_live_` and is the only key accepted with `live`. Any other key, a public key included, is refused before any call, so a live key is never used in test mode, a test key never in live mode and a key of unknown kind never anywhere. |
| `mode` | select: `test`, `live` | yes | Environment. An empty value means test; any value other than exactly `test` or `live` is refused (`TEST`, ` live` and the like included), so a typo cannot reach live money. The plugin calls one host in both modes and lets the key choose the environment, so the mode only decides which key prefix is accepted. The setting stays beside the key on purpose: it is the operator's stated intent, and the key is checked against it, so a live key pasted into an install meant for testing is refused instead of moving real money, which a mode taken from the key could not tell. |
| `currency` | select: `GHS`, `KES`, `NGN`, `USD`, `ZAR` | yes | The one currency the plugin charges in, which must be enabled on your Paystack account. The host offers Paystack only for invoices in this currency. An empty value means `NGN`. |
| `all_currencies` | boolean | no | Off by default. Off: only invoices in the `currency` above are offered Paystack. On: invoices in GHS, KES, NGN, USD and ZAR are all offered Paystack, charged in the currency of the invoice, so each must be enabled on your Paystack account. |
| `channels` | text | no | The channels the checkout offers, as words separated by commas: `card`, `bank`, `apple_pay`, `ussd`, `qr`, `mobile_money`, `bank_transfer`, `eft`, `capitec_pay`, `payattitude`. For each payment only the channels that work in its currency are sent: `mobile_money` in GHS and KES; `bank`, `ussd`, `qr` and `bank_transfer` in NGN; `eft`, `capitec_pay` and `payattitude` in ZAR; `card` and `apple_pay` in all. When none is left, or the setting is empty, no list is sent and Paystack offers every channel enabled on the account. A word that is not a channel refuses the payment before any call. |
| `split_code` | text | no | A Paystack transaction split code (`SPL_...`) that shares every payment, for resellers who pay out part of it. Sent with payments and with charges of a saved card. |
| `subaccount` | text | no | A Paystack subaccount code (`ACCT_...`) that every payment is shared with. Use it or `split_code`, never both: both set, or a code that is not of its kind, refuses the payment before any call. |

The `payer_email` setting of earlier versions is gone: Paystack requires an email for every payment, and recording every payer without an address under one shared customer mixes their payments and, with saved cards, their cards. The host passes the payer's own address, and a payment whose payer has none is refused before any call.

Other currencies Paystack may offer are not in the list because the plugin has not confirmed their lowest unit.

## Settlement

Payments settle only through the host's status call: the host calls `GetStatusAsync`, which reads Paystack's own state of the
transaction every time. The webhook never settles anything. It is a hint that a payment probably changed, and the plugin answers
it by asking the host to read that one order now.

To use it, open the Paystack dashboard under Settings, API Keys and Webhooks and paste the address of the plugin callback,
`https://<your panel>/api/plugins/paystack/callback/webhook`, as the webhook URL (Paystack takes it from the dashboard only, not per
payment). Paystack signs every delivery with the HMAC SHA-512 of the raw body, made with the same secret key as the API calls, in
the `x-paystack-signature` header, so there is no second secret to save. The plugin checks the signature before it reads the body
and refuses a delivery whose signature is missing or wrong with a plain answer that says nothing about why. A signed `charge.success`, or a signed `refund.*` event naming the `transaction_reference` of a transaction this plugin could have made, asks the host to read the order; every other signed event is acknowledged and ignored,
so Paystack does not deliver it again. The plugin works the same without the webhook: the host also reads pending orders on its own
schedule, and a host that does not offer the read request still gets an acknowledgement. The plugin declares the `endpoints`
capability and one callback route, and no external origin.

A paid status is trusted only when the answer names the requested reference, the configured currency and a positive whole amount in
minor units. A `success` answer that fails any of these stays pending and a warning is logged, so a payment is never credited
without a known amount. A `failed` or `abandoned` attempt is also pending, never declined, so a payment that still follows is not lost. Only a
reference Paystack answers with HTTP 404 is declined.

## Saved cards and renewals

Paystack keeps a reusable authorization on the customer after a card payment, and a later charge of it needs no payer, which is how
the host renews a hosting invoice. Paystack cannot store a card without a payment, so a card is saved by paying: the host asks for it
with `PaymentInstruction.SavePaymentMethod` and its customer reference (the Paystack customer code from `EnsureCustomerAsync`). The
plugin writes that customer code into the transaction metadata (`hostpanel_save_for`) and, once the payment is paid, reports the
card as the saved method only when Paystack recorded the payment for that same customer and the authorization is reusable and has
not expired. `BeginSaveMethodAsync` is not supported, and `CompleteSaveMethodAsync` answers nothing saved. Only cards are stored; an
authorization of any other channel is neither listed nor charged. A method reference is always read through the customer it belongs
to, so one client can never charge, list, default or remove another's card.

## Refunds

The host calls `RefundAsync(RefundInstruction)`. Paystack has no idempotency key for a refund, so the host's `RefundId` is written
into the merchant note of the refund (`Hostpanel refund, reference <RefundId>`). Before anything is sent, the plugin lists the refunds of the transaction and looks for one whose note is exactly that:

- one that is `pending`, `processing` or `processed` is answered, with its refund id, and nothing is sent;
- one that `failed` moved no money and is skipped, so the retry creates a new refund;
- one in any other state (`needs-attention` or a status the plugin does not know) stops the call with an error and sends nothing,
  so a refund of uncertain outcome is never repeated;
- a refund whose note is not exactly the host's, such as one made by hand in the dashboard, is never taken for it.

Only when none is found does the plugin read the transaction, require the answer to name the requested reference and the status to be `success`, and create the refund. The list is read
before the transaction on purpose: a fully refunded transaction no longer reads as an ordinary success, and a retry of a refund that
happened must still be answered.

The plugin fails closed and sends nothing when the refund list cannot be read (a refusal, an outage, an unreadable answer) or may be
incomplete (Paystack reports more than one page, or the page of 100 is full). An instruction with an empty refund id and an amount
that is not above zero are refused before any call. The overload without a refund id cannot tell a retry from a new refund and always
creates one.

A refund can finish after the call that starts it, so the plugin implements `IPaymentRefundStatePlugin`: `StartRefundAsync` follows the rules above and reports `processed` as completed and `pending` or `processing` as pending, and `GetRefundStateAsync` reads `GET /refund/{id}`. A refund Paystack reversed moved no money, like a failed one, so a retry makes a new one. The webhook also announces `refund.*` events, which ask the host to read the order sooner.

The plugin does not implement `IPaymentCancelPlugin`: an unpaid transaction needs no call and is simply never paid.

## Install

1. Download the signed ZIP from the plugin page on the plugin marketplace and check it against the `.sha256` file.
2. Add the public key of the release to the host: `PluginSigning__OperatorKeys__0__KeyId` and
   `PluginSigning__OperatorKeys__0__PublicKey` (the key id and public key are published with the download). A package
   signed with an unknown key is refused with `PLUGIN_SIGNATURE_KEY_UNKNOWN`.
3. In Hostpanel open Settings, Plugin Manager, Install Plugin and upload the ZIP. Restart from the banner.
4. Open Integrations, the Paystack card, enter the secret key and the currency, choose test mode first, save
   and enable.

## Testing against the test mode

Needs a Paystack account with a test secret key and the currency enabled. Set `mode` to `test`, create an invoice in the configured
currency, pay it with a Paystack test card, return to the panel, and check that the invoice is paid and the Gateway Transaction Log
shows the reference. Then refund from the admin invoice, check the refund in the Paystack test dashboard, and retry the same refund
to see that no second one appears.

## Development

```bash
dotnet restore Innovayse.Hostpanel.Plugins.Paystack.sln
dotnet build Innovayse.Hostpanel.Plugins.Paystack.sln -c Release
dotnet test Innovayse.Hostpanel.Plugins.Paystack.sln -c Release
```

The tests run against a fake HTTP handler that answers canned Paystack JSON, so they need no network and no credentials. They cover
the request bodies and headers, the checkout address check, the status mapping, refunds and their retry, configuration, the key and
mode check, the layer rules, the listing images, and that `plugin.json` reads as the SDK manifest, names the entry point and declares
exactly the settings the code reads.

Layout:

```
src/Innovayse.Hostpanel.Plugins.Paystack/
  Domain/            currencies, amounts, status words, key and address checks, webhook signature and event, refund ledger, value types, enums
  Application/       PaystackPaymentGateway (the entry point), status mapping, PaystackWebhookEndpoint, Exceptions/ (the refund that is not confirmed), Interfaces/IPaystackApi (the port)
  Infrastructure/    PaystackApiClient, request bodies, endpoints, Dtos/ (Paystack JSON), Configuration/, Exceptions/
  plugin.json        the manifest shipped in the package
  assets/icon.png    the plugin icon named by "icon" in plugin.json
screenshots/   the cover and three screenshots the marketplace shows (WebP, 1600 by 1000, at most 2 MiB each), shipped in the package
design/        the editable SVG source of each image (not packaged)
tests/Innovayse.Hostpanel.Plugins.Paystack.Tests/   mirrors src/, plus Architecture/ and Support/
rules/                                              the house rules for this repository (start with rules/README.md)
.github/workflows/                                  ci.yml, release.yml
```

See `CONTRIBUTING.md` and `rules/`. In short: XML documentation on every type and member including private ones and tests, braces on
every block, one type per file, closed value sets are enums, and a secret is never logged or put in an exception message.

## Signing and release

The package is signed with an Ed25519 key that belongs to Innovayse. The private key exists only as a secret of the protected
`release` environment of this repository; it is never in the repository, in a log or on a branch workflow. The steps, the one-time
setup and the marketplace upload are the same as for the other Innovayse payment plugins and are described in `rules/plugin.md` and in
the header of `.github/workflows/release.yml`.

1. Raise `<Version>` in the project file and `version` in `plugin.json` to the same number, and add a `CHANGELOG.md` section
   headed `## [X.Y.Z]` with at least 10 characters of notes.
2. Merge to `main` once `ci.yml` is green.
3. Push the tag `vX.Y.Z` on the merged commit. `release.yml` checks the versions, builds and tests, waits for a reviewer to
   approve the `release` environment, signs `Innovayse.Hostpanel.Plugins.Paystack.dll`, `plugin.json`, `CHANGELOG.md`,
   `assets/icon.png` and the `screenshots/` images, publishes `hostpanel-paystack-X.Y.Z.zip` with its SHA-256 as a GitHub release and
   uploads the same zip to the plugin marketplace. The plugin id `paystack` must already exist under the official publisher.

## Assumptions to verify in the sandbox

Checked against the Paystack OpenAPI description (`PaystackOSS/openapi`): the `channels`, `split_code`, `subaccount`, `metadata` and `callback_url` members of initialize, `authorization_code`, `email`, `amount`, `reference` and `currency` of charge authorization, `POST /customer/authorization/deactivate`, `GET /customer/{code}` with its `authorizations`, `GET /refund/{id}`, `merchant_note` on create refund, the `authorization` and `customer.customer_code` members of verify, and the currencies GHS, KES, NGN, USD and ZAR. Still to confirm with a test account:

- The list of refunds accepts `reference` as a query key. The OpenAPI description lists only `perPage`, `page`, `from` and `to` for it, so the plugin also relies on the refund list being narrow enough to read in one page, and refuses a retry when it may be incomplete.
- Which channels work in which currency, as in the `channels` setting above; a channel sent for a currency it does not work in may be refused.
- A webhook `refund.*` event names the transaction as `data.transaction_reference`, and the refund statuses `reversed` and `needs-attention` are written exactly so.
- `GET /customer/{email}` answers HTTP 404 for an unknown email and lists the `authorizations` of the customer; `charge_authorization` answers HTTP 400 for an authorization it will not charge, and a repeated reference is found by verify before it is sent again.
- A card payment made with the email of a customer is recorded under that customer's code, which is what the saved method check relies on.


The behaviour below follows Paystack's published documentation as the author knew it and has been tested only against canned
answers. Confirm it with a test account before going live:

- The initialize call accepts the body as sent (`email`, `amount` as a number, `currency`, `reference`, `callback_url`, `metadata.custom_fields` with `display_name`, `variable_name` and `value`) and answers
  `data.authorization_url` and `data.reference`, the reference being the one sent.
- A second initialize with a reference Paystack already holds is refused (HTTP 400, `duplicate_reference`) and opens no second
  transaction. The host makes the order number unique per attempt, so a duplicate reference can only appear for a repeat
  within the same second, and that repeat raises instead of creating another payment.
- Paystack signs a webhook with the HMAC SHA-512 (lower case hexadecimal) of the raw body made with the secret key, in the
  `x-paystack-signature` header, and a `charge.success` event carries `data.reference`, the reference sent on initialize.
- A payer who pays with the email the plugin records is not asked for another one, and Paystack accepts the payer's address from the host.
- The verify call answers `data.status`, `data.reference`, `data.amount` (a number in the lowest unit) and `data.currency`, and
  answers HTTP 404 for a reference it does not know and for nothing else.
- The status words are the ones the plugin relies on, written exactly in lower case: `success` for a payment that was taken, and
  no other status is a payment. A transaction can also read `failed`, `abandoned`, `ongoing`, `pending`, `processing`, `queued`
  or `reversed`; the plugin reads each as pending, never as paid or declined. A word written any other way is read as unknown.
- A payer whose attempt `failed` or was `abandoned` can still pay on the same checkout, under the same reference, which is why
  those statuses are not read as a decline.
- Test and live share one host, `api.paystack.co`, and the key alone decides which environment answers.
- The list of refunds accepts the `reference` of the transaction and `perPage` as query keys, narrows the list to that transaction,
  and answers each refund with `id`, `status` and `merchant_note`, with `meta.pageCount` for the number of pages. The plugin does
  not rely on the order of the list.
- The create refund call accepts `transaction`, `amount` and `merchant_note`, answers the new refund with `data.id` and
  `data.status`, keeps the merchant note on the merchant side (it is not shown to the payer), and accepts a note of the length
  the host refund id gives.
- A refund created a moment ago is already in the refund list, so a retry right after a timeout finds it.
- The refund status words are `pending`, `processing`, `processed`, `failed` and `needs-attention`, written exactly so.
- A refund of a transaction that is not yet settled may be refused by Paystack; the plugin raises the refusal and the host retries.
- Each currency in the `currency` setting is enabled for checkout on your account and counts its amounts in a lowest unit that is
  one hundredth of the currency.

## Brand assets

The Paystack name and logo belong to Paystack. The logomark in `src/Innovayse.Hostpanel.Plugins.Paystack/assets/icon.png` and in the
images under `design/` and `screenshots/` is Paystack's own logomark, the file `Paystack-CeruleanBlue-LM.png` from the Paystack media
kit, unaltered, used only to identify the integration. Source: `https://paystack.com/brand`, which opens the media kit at
`https://paystack.frontify.com/d/5HvMw0IF9blo/paystack-media-kit#/brand/logo`. The plugin test checks the icon against the SHA-256 of
that download. This plugin is made and published by Innovayse.

## Security

- The secret key is a `Secret` setting, kept out of logs, exception messages and `ToString`.
- Responses from Paystack are never copied into errors: a failure carries the operation, the HTTP status and Paystack's short error
  code only.
- Paystack references are escaped before they are put in a path or a query.
- An answer is read up to 1 MiB: a larger declared length is refused before reading, and an answer without a declared length is
  cut off at the limit and raised as unreadable.
- A redirect, or an answer that came from another address than the one called, is refused and raised.
- Every call has a 30 second limit on an injected clock, the body read included.
- Nothing Paystack writes reaches a log, an exception or the host unchecked: a status word is read once, exactly, into one of the
  plugin's own statuses and only that status's name is shown, and an error code is reported only when it is a short word of
  ASCII letters, digits, `_`, `-` and `.`.
- A failure exception carries no inner exception, so a transport or parser message cannot leak through `ToString`.
- The secret key must positively match the mode before any call is made.
- The address the payer is sent to is checked against Paystack's own domain.
- Report vulnerabilities privately to Innovayse; do not open a public issue with credentials in it.
