# ADR-0008: Payment route for F06 (web checkout provider and mobile store billing)
Status: Proposed · Date: 2026-12-11 · Deciders: Founder (Viktor). Not decided: this note recommends, Viktor decides.

Facts below were checked on 2026-12-11 from public pages and some are secondary sources. Items marked **verify** must be confirmed with the provider before any commitment.

## Context
- F06 open question: a provider that supports a North Macedonian entity, recurring billing and international cards; web checkout vs in-app purchase ([F06 brief](../../02_FUNCTIONALITY/F06_SUBSCRIPTIONS_ENTITLEMENTS/FEATURE_MASTER_BRIEF.md), PMB open assumptions).
- Already fixed by the brief: one entitlement service, sources web/Apple/Google (R1, R2), server-side verification and idempotent webhooks (R3, R4), parent gate on every commercial action (R7), hosted/tokenised card collection only. The provider is therefore a swappable **source adapter**, not a design driver.
- Prices are hypotheses: Premium 199 MKD or €3.99 per month, Family 299 MKD or €5.99. Budget about €300/month, solo founder. Paying plans are blocked until company, payments, terms and cancel/refund flows exist (concept plan §9). The plan itself warns that the 10% fee assumption is light for in-app purchase.
- The app targets children 5-12, so Apple Kids Category and Google Families rules apply.

## Facts that constrain the choice
1. **Stripe direct:** North Macedonia is not a Stripe seller country (secondary sources disagree on wording; **verify**). Only workable with a foreign entity (e.g. US via Atlas, or an EU company), which is a company-structure decision, not a payments one.
2. **Stripe Managed Payments** (the successor to Lemon Squeezy): seller list has 37 countries and does not include North Macedonia. **Lemon Squeezy stops processing on 2027-03-31**, so it is not a choice for new work.
3. **Paddle** (merchant of record): North Macedonia is not on its unsupported-seller list (so likely eligible, **verify** with Paddle sales). Pay-as-you-go 5% + $0.50 per checkout, includes tax collection and remittance; payouts monthly, $100 minimum, wire or Payoneer, likely a SWIFT fee. Fit for software/subscriptions. Child-directed products: no rule found, **verify** their acceptable-use terms.
4. **Local gateways** (cPay/CaSys via banks, Monri): need a registered local business and a bank e-commerce contract; fees are in the bank contract. Recurring billing and international card support are unconfirmed; you also own VAT and invoices. Reasonable for MKD card payments only, **verify** with the banks.
5. **Apple:** unlocking premium content in the app requires in-app purchase (guideline 3.1.1). Outside the US storefront, external purchase links need an entitlement and are region-limited (3.1.1(a)). Kids Category: no purchase opportunities or outbound links except behind a parental gate; no third-party analytics (1.3). Commission 30%, 15% in the Small Business Program (under $1M/year, enrolment required) and for subscriptions after year one.
6. **Google Play:** North Macedonia supports developer and merchant registration. Subscription fee 15% on Play Billing; Families policy applies to child-directed apps. Alternative billing and web links have restricted programmes (details not final).
7. **Tax:** a store acts as merchant of record and handles consumer VAT; a MoR (Paddle) does the same for web sales; with Stripe or a local gateway the founder's company registers and accounts for VAT itself. North Macedonia VAT rules for digital services to foreign consumers and the company's VAT status are for the accountant (open question).

## Options considered
| | A. Store billing only | B. Web via Paddle (MoR) only | C. A + B (store in app, Paddle on web) | D. Stripe via foreign entity | E. Local gateway (cPay/Monri) |
|---|---|---|---|---|---|
| Fees (rough) | 15% typical (30% if Apple SBP not joined) | 5% + $0.50 (about 17% on a €3.99 sale, about 8% on €39.99) | mix of both | ~1.5-3% + own VAT/accounting | bank contract, unknown |
| VAT / invoices | stores handle | Paddle handles | both handle | founder handles | founder handles |
| Works with Kids rules | yes, native parental flow | web purchase must not be reachable from child mode; no link-out in iOS app (non-US) | yes, if app only uses IAP | same as B | same as B |
| N. Macedonia entity | yes (Play confirmed; Apple verify) | likely (verify) | likely | no, needs another entity | yes, local business |
| Parent without a store account (web, Android w/o Play) | cannot buy | can buy | can buy | can buy | can buy, MKD only |
| Build effort (solo) | medium: two receipt verifiers | low-medium: one hosted checkout + webhooks | medium-high: three sources into entitlement | medium + company set-up | medium-high |
| Main risk | high fees, no web route | no in-app purchase on mobile, less discoverable | most work | legal/entity cost | recurring/intl cards unproven |

Note on the percent-of-sale figure for Paddle: the $0.50 fixed part weighs heavily on monthly €3.99 plans; annual plans are far better. Recommend steering web buyers to annual.

## Recommendation (Proposed)
**Option C, delivered in two stages**, with the entitlement service as the only thing features see:
1. **MVP/beta web-first: Paddle** as the web checkout and tax provider (lowest effort, no VAT burden, works for a North Macedonian company if confirmed). No in-app purchase at launch; the app sends parents to the website only where the stores allow, otherwise tells them to sign in after subscribing on the web. This avoids Kids Category link-out issues only if the app shows **no purchase UI or link** and treats web-bought access as "log in to unlock" (**verify with Apple: reader-style wording and region rules; this is the main store-review risk**).
2. **Store billing (Apple/Google subscriptions) before or at paid launch on mobile**, enrolled in Apple Small Business Program and Play at 15%, mapped to the same entitlement.
Rejected: Stripe direct (not available to the entity), Lemon Squeezy (shutting down), Stripe Managed Payments (country not eligible). Local gateways stay an optional later MKD add-on once banks confirm recurring support.
Why not store-only (A): no web route and the highest fees; why not Paddle-only (B): iOS non-US apps cannot rely on it for unlocking premium inside the app.

## Questions Viktor must answer
1. **Legal entity:** will the company be registered in North Macedonia, or elsewhere (EU/US)? This decides whether Stripe becomes possible.
2. **Launch channel order:** web first, store first, or both at once? (Drives build effort and fees.)
3. **Accept Paddle's cost** (5% + $0.50) and its terms for a children's app, subject to written confirmation from Paddle that a N. Macedonian seller and a child-directed product are acceptable?
4. **Mobile purchase model:** in-app purchase in the apps, or "subscribe on the web, log in on the app"? (App Review risk vs fees.)
5. **MKD pricing:** keep MKD prices (199/299) via local gateway later, or EUR-only to start?
6. **VAT:** has the accountant confirmed VAT registration and the digital-services treatment? Not needed for Paddle sales, needed for any other route.
7. **Trial:** offered or not (affects both stores and the provider setup).

## Consequences
+ No code decision is forced now: the F06 entitlement service, `IEntitlementReader` (ADR-0007) and the provider adapters stay independent. + Lowest-effort start for a solo founder. − Two or three billing sources to reconcile later (F06-R10). − Fee level is higher than the plan's 10% assumption; revisit the break-even model with real channel mix. − Several **verify** items depend on third-party answers.
What would change this: Paddle refusing the seller or the product; Viktor choosing a foreign entity (opens Stripe); Apple/Google policy changes (external links, split fees; Google's new fee split rolls out to the rest of the world on 2027-09-30).

## Sources
Apple App Review Guidelines (1.3, 3.1.1, 3.1.1(a), 3.1.3(a)) developer.apple.com/app-store/review/guidelines · Google Play supported locations support.google.com/googleplay/android-developer/answer/9306917 · Paddle supported countries paddle.com/help/start/intro-to-paddle/which-countries-are-supported-by-paddle · Paddle pricing, Lemon Squeezy shutdown, Managed Payments countries and local gateway notes from third-party summaries (getpaidatlas.com, migratefromlemonsqueezy.com, pricepush.app, agentaos.ai): secondary, confirm before relying.

## Related
F06 brief · F05-R4 (plan/billing row, blocked on this) · F07-R5 · ADR-0007 · concept plan §8, §9, §14.
