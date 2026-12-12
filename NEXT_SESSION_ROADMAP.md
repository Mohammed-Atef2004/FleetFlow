# Next Session Roadmap

Updated: 12 December 2026

This is the resume point for continuing the security and product-completion work. Read this file together with `IMPLEMENTATION_ROADMAP.md`, `IMPLEMENTATION_PROGRESS.md`, and `AUTHORIZATION_MATRIX.md` before changing code. The user asked to continue the existing plan and explicitly asked to commit and push the current work. Do not restart the audit or repeat completed work.

## Current repository state

- Branch: `demo/local-demo-build`.
- Latest previously committed work: `6e2dcd3 Harden customer and admin security workflows`.
- The current uncommitted batch adds persisted-role/account-state JWT revocation, password-change session invalidation, admin account-management policy, financial lifecycle audit events, JWT startup validation, ownership/authorization integration tests, account lockout integration coverage, and the docs listed below.
- Latest complete backend verification: `dotnet test SLFM.sln --no-restore` — **795 passed, 0 failed, 0 skipped** (Domain 381, Application 270, API 132, Architecture 12).
- `git diff --check` passed. CRLF normalization warnings may appear; they are not whitespace errors.
- Frontend was not changed in the current batch. Earlier verification documented 79 frontend tests and a production build passing.

## Next actions, in order

1. Check `git status`, `git diff --check`, and the latest commit. If the current batch has not yet been committed/pushed, commit it with a concise security-focused message and push `demo/local-demo-build` to `origin`. The user authorized this in chat. If an automatic approval/review system blocks the action, report the exact block; do not attempt to bypass it.
2. Re-read `IMPLEMENTATION_ROADMAP.md` and `AUTHORIZATION_MATRIX.md`. Continue P1 by comparing all sensitive controller routes with the role matrix and adding targeted negative authorization and object-ownership tests where a gap is evidenced. Keep changes focused and run the affected tests, followed by the full backend suite.
3. Complete auth lifecycle tests for expired/reused confirmation and reset links, resend behavior, and delivery failure handling. Keep the current email-verification requirement. Provider delivery itself still requires real SMTP configuration and cannot be certified with the test email sink.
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
