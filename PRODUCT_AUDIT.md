# SLFMS Product and Readiness Audit

Audit date: 12 December 2026

## Scope and evidence

This audit is based on repository code, configuration, API controllers and handlers, domain models, frontend feature structure, and the backend test suite. It distinguishes implemented behavior from recommendations. It does not certify deployment security, infrastructure, or external payment/email provider configuration.

## Product summary

SLFMS is a logistics/fleet operations application with an Angular frontend and .NET 10 API. The backend uses a layered Domain/Application/Infrastructure/API structure, MediatR vertical slices, EF Core with SQL Server, ASP.NET Identity/JWT, domain events, and a transactional outbox/background processing path. The repository has separate domain, application, architecture, and API test projects.

Business areas present in code include customer accounts, shipments/packages, vehicles, drivers and shifts, warehouses/inventory, invoices, payments, claims, dashboard, and dispatcher-facing AI functionality.

## Verified roles and customer journey

The persisted role enum contains `Customer`, `Dispatcher`, `Admin`, and `SuperAdmin`. There is no `Buyer` role or independent driver login role in the enum. Drivers are operational records. Self-registration defaults to Customer; the seeded SuperAdmin is not assignable through the public role-management route.

Customers can register/login, create shipments, read their owned shipments, submit/read their claims, and read issued invoices and payment records associated with their own shipments. Ownership filtering returns not-found for foreign shipment paths. Integration tests now cover cross-customer shipment/claim/invoice/payment isolation and prohibit customer invoice/payment creation. Customers cannot perform staff dispatch, fleet, inventory, or administrative operations.

A role-management review found that `SuperAdmin` could not be assigned but could previously be demoted by a normal role change. That path is now blocked in the domain model. Standard Admin actors are blocked from granting the Admin role or changing, deactivating, reactivating, deleting, or unlocking Admin accounts; the use cases check persisted actor/target roles rather than relying only on a potentially stale JWT role claim. Denied attempts are audited.

Authenticated requests now compare the token's role and account status with the persisted domain user after JWT validation. A role change or deactivation invalidates the old access token immediately; a still-valid refresh token can mint a new token using the current role, while deactivation also revokes refresh. This adds a user lookup to authenticated requests; a distributed cache with short invalidation semantics is a scale optimization to measure later, not currently enabled.
Tokens also include an issuance timestamp checked against the user's last password-change time, so password reset invalidates existing access tokens as well as refresh tokens.

Successful claim lifecycle decisions, invoice creation/line changes/issue/pay/cancel, and payment process/refund now write actor, entity, action, and request IP to the audit log. The audit service is best-effort by design: audit-store failure is logged and does not reverse an already committed business action.

The registration journey is now covered end to end in development email mode: a new account is created, confirmed, and can log in and receive a JWT. The initial 500 came from the test host trying to persist ASP.NET Data Protection keys in a developer profile directory that was not writable. API test hosts now use an isolated ephemeral key provider. This resolves the test-host defect; it does not validate live SMTP delivery or production key persistence/configuration.

Staff routes use role authorization. Dispatcher handles operational workflows; Admin/SuperAdmin have user-management capabilities; AdminController is restricted to Admin/SuperAdmin. Exact command-level rules still need their own authorization matrix and negative tests, particularly around role changes and protected system accounts.

## Strengths

- Strong domain modeling with explicit aggregates, value objects, rules, and domain events.
- Clear vertical feature organization and common result/problem-details handling.
- Layer boundary tests and broad automated backend coverage.
- Customer ownership is represented and enforced across relevant customer-facing reads and writes.
- Security foundations include Identity/JWT, refresh-token support, account lockout, rate limiting, and role-protected staff endpoints.
- Development demo data exists to make local product exploration possible.

## Gaps and risks

### High priority before any real deployment

1. **Payment is simulated.** Infrastructure registers `MockPaymentGateway`. Do not collect real customer money or present a mock transaction as settled funds. Add a real provider behind the existing abstraction, verified webhooks, signature validation, idempotency, reconciliation, and refund controls before production payments.
2. **Security lifecycle needs a deployment-specific review.** Verify refresh-token storage/rotation/revocation, JWT signing-secret provisioning and rotation, blacklist behavior across restarts/instances, account recovery, and production HTTPS/cookie/CORS settings against the actual deployment configuration. Repository behavior alone does not prove deployed settings.
3. **Email verification and recovery readiness.** The experience should tell a customer what to do if registration/login requires email verification. Confirm the configured email sender, template/link expiry, resend throttling, and password-reset flow end to end. Do not silently weaken identity checks as a substitute for fixing delivery.
4. **Audit sensitive admin operations.** Role changes, deactivation/deletion, unlock, invoice issue/cancel, claim decisions, and payment/refund actions should have attributable audit records and appropriate approval constraints.
5. **Operational readiness evidence.** A deployable production pipeline, secret management, backups/restore drills, alerting, migration strategy, and environment-specific smoke checks must be verified separately. Local health checks and telemetry code are not evidence those operational controls are live.

### Product and scale improvements

- Complete pagination/filter coverage for all list endpoints and add API-level upper bounds.
- Review optimistic concurrency on mutable aggregates and idempotency on every retriable command.
- Improve shipment experience with quotes/pricing, pickup scheduling, delivery instructions, delivery proof, exception resolution/retry, and customer notifications as product requirements are confirmed.
- Expand claims with evidence upload, status history, request-for-information, decision reason, and SLA tracking.
- Add invoice/payment reconciliation and clearer customer-visible payment states.
- Provide role/use-case documentation and a reliable demo-account/login guide.

### Workflow completeness note

The system currently supports core shipment operations, but the code does not establish a complete enterprise carrier workflow with pricing/quotation, customer acceptance, scheduled pickup, proof-of-delivery media, or real carrier/payment integrations. Treat those as product decisions and roadmap items, not existing behavior.

## Current validation

The latest full backend suite passed on 12 December 2026: 794 passed, 0 failed, 0 skipped across Domain (381), Application (270), Architecture (12), and API (131). Frontend tests passed: 79 passed, 0 failed across 17 files. Coverage includes customer registration/login in development mode, email confirmation and password reset through an isolated email sink, refresh rotation/concurrent replay rejection, logout and role/status revocation, cross-customer data isolation, Customer/Dispatcher route boundaries, protected Admin account management, and financial/claim audit records. The API test factory disables development/demo seeders so application data cannot leak into test expectations.

`npm run build` also passed after disabling production build-time inlining of the Google Fonts stylesheet. The stylesheet remains linked at runtime and system font fallbacks are present. These results are code/build validation, not a production certification; deployment configuration, database backup recovery, and real provider integrations still need environment-level verification.
