# Option paper 04: Email provider and sender domain
Status: **Option paper, nothing decided.** Decider: Viktor. Date: 2026-12-15. Prices are rough planning ranges from general knowledge, not quotes: verify before deciding.

## Context
- `IEmailSender` interface exists; development uses `FileEmailSender` (writes files); in non-development the app **throws at startup** unless a sender is registered (`IdentityModule.cs`). So no production start is possible without a provider.
- Mails needed now: email confirmation (required to sign in) and password reset (F01-R1/R2); account-deletion notices may follow. Volume at launch: tens to low thousands a month.
- Mobile confirmation asks the parent to paste account ID and code; the brief says to replace it with a deep link or returned token before release. Deep links need a domain (paper 03).
- Privacy: the recipient is a parent's address; mail bodies must carry no child names; prefer EU processing and a processor agreement. Deliverability (SPF, DKIM, DMARC) requires control of a sender domain.
- Macedonian-language templates are needed (mk/en per F03); the label review sheet covers app labels, not mail text.

## Options
**A. Transactional email API (e.g. Postmark, Mailgun EU, Brevo, Amazon SES eu).** Pros: high deliverability, simple HTTP/SMTP integration, free or low tiers (about EUR 0-15/month at this volume, estimate), logs and bounce handling. Cons: external processor (list in privacy policy); some are US-based (choose EU region or EU company).

**B. SMTP relay from the hosting provider or a mailbox on the domain.** Pros: no new vendor, cheapest. Cons: poor deliverability and low rate limits, risk of landing in spam, which would break sign-up since confirmation is mandatory.

**C. Self-hosted mail server.** Pros: full control. Cons: not advisable for a solo founder: blocklists, maintenance, reputation.

## Recommendation
**A, with an EU-based or EU-region provider**, behind the existing `IEmailSender` (one small adapter class, no design change). Sender: `no-reply@<domain>` with SPF, DKIM and DMARC set up, plus a monitored reply-to address. Provider shortlist can be priced once the domain exists; the choice is cheap to change because of the interface.

## What it unblocks
Production start of the API (F01), confirmation deep link (needs domain and hosting), password-reset in real use, any beta.

## Needs from Viktor
Domain (shared with paper 03), provider preference or "pick the cheapest EU option", monitored reply-to address, and whether account-deletion confirmation mails are wanted.
