# Next Session Roadmap

Updated: 13 December 2026

This is the resume point for continuing the security and product-completion work. Read this file together with `IMPLEMENTATION_ROADMAP.md`, `IMPLEMENTATION_PROGRESS.md`, and `AUTHORIZATION_MATRIX.md` before changing code. The user asked to continue the existing plan and explicitly asked to commit and push the current work. Do not restart the audit or repeat completed work.

## Current repository state

- Branch: `demo/local-demo-build`.
- Current local HEAD before final cleanup commit: merge `e0edd8b` (local rate-limit commit `76a4b99` plus remote `main` merge `15b8617`).
- Current uncommitted cleanup fixes stray branch-name text from the remote merge in the payment seeder, API test factory, and register template. It also repairs the merged frontend contract tests: use a real customer for Admin unlock, send the required shipment ID when creating an invoice, and supply the required invoice service argument.
- Email rate limits are implemented: public verification attempts per IP; authenticated email-change messages per IP + domain user ID. Tests show another account sharing the same IP retains its own quota.
- Latest complete verification on the merged and repaired tree: `dotnet test SLFM.sln --no-restore` — **800 passed, 0 failed, 0 skipped** (Domain 381, Application 270, API 137, Architecture 12); frontend `npm test -- --watch=false` — **94 passed, 0 failed** (21 files); `npm run build` succeeds without Angular warnings.
- `git diff --check` passed. CRLF normalization warnings may appear; they are not whitespace errors.
- Frontend was not changed in the current batch. Earlier verification documented 79 frontend tests and a production build passing.

## Next actions, in order

1. Finish committing and pushing the validated cleanup fixups to `origin/demo/local-demo-build` (the user explicitly asked for this); then ensure the working tree is clean.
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
