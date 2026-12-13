# Jelajah sandbox follow-up

- Verify email through the existing outbox. Tokens are hashed, scoped to a single purpose, and expire. Sign-in remains available; sandbox checkout remains usable without verification.
- Let sandbox rail customers select seats per service/date/class. Allocate under the same inventory lock, free them on expiry or refund, and preserve seat names on the ticket. Reschedule an issued ticket to another date on the same service/class, only before the existing cutoff and only if the fare does not change. Move inventory atomically and reject unavailability; no simulated extra charge.
- Allow one public hotel review per completed, eligible stay. Reviews omit account identifiers and use plain text. Add audited admin settings for support email/message, not infrastructure or secret settings.
- Build local deployment images and check that they serve the existing end-to-end flows. Document external-provider, policy, and hosting decisions as open. Do not activate a public deployment or live payments.
