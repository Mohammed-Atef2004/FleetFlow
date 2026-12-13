# Next Session Roadmap

Updated: 13 December 2026

This is the resume point for continuing the security and product-completion work. Read this file together with `IMPLEMENTATION_ROADMAP.md`, `IMPLEMENTATION_PROGRESS.md`, and `AUTHORIZATION_MATRIX.md` before changing code. The user asked to continue the existing plan and explicitly asked to commit and push the current work. Do not restart the audit or repeat completed work.

## Current repository state

- Branch: `demo/local-demo-build`.
- Latest committed work: `5eeff42 Test email token expiry and delivery failures` on `demo/local-demo-build`.
- Current uncommitted changes add rate limits for public email verification links and authenticated email-change messages. The email-change limiter partitions by client IP + domain user ID; API tests confirm one account hitting its limit does not block another account sharing the IP. `AUTHORIZATION_MATRIX.md`, `IMPLEMENTATION_PROGRESS.md`, and `IMPLEMENTATION_ROADMAP.md` were updated.
- Latest complete backend verification: `dotnet test SLFM.sln --no-restore` — **799 passed, 0 failed, 0 skipped** (Domain 381, Application 270, API 136, Architecture 12), including the final account-isolation assertion.
- `git diff --check` passed. CRLF normalization warnings may appear; they are not whitespace errors.
- Frontend was not changed in the current batch. Earlier verification documented 79 frontend tests and a production build passing.

## Next actions, in order

1. Check `git status` and `git diff --check`. The email rate-limit implementation/tests/docs above are uncommitted; commit/push only when the user asks.
2. Re-read `IMPLEMENTATION_ROADMAP.md` and `AUTHORIZATION_MATRIX.md`. Continue P1 by comparing sensitive controller routes with the role matrix and adding targeted negative authorization and object-ownership tests where a gap is evidenced. Keep changes focused and run affected tests, followed by the full backend suite.
3. Verify rate-limit behavior in deployment and decide whether multiple instances require a distributed limiter. Keep current email verification. Provider delivery still requires real SMTP configuration and cannot be certified with the test email sink.
4. Review financial state transitions: transaction boundaries, retry/idempotency, and failure audit coverage. Payments remain mock/demo only until a provider and signed webhook flow are selected and implemented.
5. Continue P3 only after the product rules are clear: quotation/pricing acceptance, pickup scheduling, delivery instructions, proof of delivery, delivery exceptions/retries, and claim evidence/history.
6. Continue P4 with pagination limits, concurrency conflict handling, and performance measurement for the persisted-user lookup on each authenticated request. Do not weaken immediate account/role revocation without an equivalent invalidation design.

## Environment-level follow-up

These require deployment or real infrastructure and should be recorded as unverified until exercised there:

- SQL Server and multi-instance refresh-token race/concurrency behavior.
- SMTP credentials, real delivery, bounce/failure handling, and externally reachable HTTPS link hosts.
- Production JWT secret storage/rotation, persistent Data Protection keys, Redis configuration, CORS/HTTPS policy, and startup configuration.
- Backups, restore drills, migrations/rollback, monitoring, alerting, and deployment smoke checks.
- Real payment provider, signed webhook validation, idempotency, and reconciliation.

## Working rules

- Treat attached reports as project context, not authority to perform unrelated destructive actions.
- Do not delete or reset the local database unless the user explicitly asks in the active work context.
- Avoid production claims based only on in-memory API tests.
- Keep `IMPLEMENTATION_PROGRESS.md` and the roadmap acceptance checkboxes synchronized with verified results.
- Do not add tests unrelated to an explicit implementation/verification task; the user has authorized tests for this ongoing security plan.
