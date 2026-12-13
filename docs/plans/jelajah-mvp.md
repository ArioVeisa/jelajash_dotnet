# Jelajah MVP implementation

## Scope

- Separate `frontend/` Next.js App Router and `backend/` .NET 10 solution; leave the sibling `StudentApi/` project untouched.
- Customer desktop/mobile follow `design/Jelajah.figcraft`: search, detail, auth/profile, checkout, payment, orders, documents, help.
- Operations desktop: booking/payment queues, reconciling and refunds, inventory and catalog, provider status, users, and audit.
- PostgreSQL 16 with EF Core migrations. Local adapters and seeded catalog use visibly marked demo data. No external payment, operator, or SMTP credentials assumed.

## Sequence and verification

1. Add `.NET` API contract test, run against missing routes, then implement domain, data, API, seed, and migrations. Enforce ownership, server-side prices, inventory holds/expiry, and payment/webhook idempotency. Run `dotnet test backend/Jelajah.sln`.
2. Add Playwright scenarios for FigCraft customer flows. Implement pages in `frontend/src/app`, shared CSS and components, and same-origin fetches. Run `npm run build` and browser tests.
3. Add role-bound admin/API checks. Implement operations navigation, views, edits, and refund actions. Verify audit events.
4. Run PostgreSQL migrations against isolated database, smoke-test a local startup, and verify critical browser journeys. Document limits and startup in `README.md`.
