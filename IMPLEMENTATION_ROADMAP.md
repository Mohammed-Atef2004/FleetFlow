# Implementation Roadmap

Updated: 13 December 2026. Status is based on code inspected in this repository.

## P0 — Customer access and test isolation (in progress)

- [x] Prevent Development/demo seed configuration from contaminating API integration tests.
- [x] Add integration coverage proving customers cannot read or act on other customers' shipments and claims.
- [x] Cover foreign-owner shipment address, package add/remove, and cancellation routes in integration tests.
- [x] Add integration coverage for issued invoice/payment ownership and forbidden customer financial writes.
- [x] Diagnose registration test-host 500: Data Protection attempted to write under a protected user profile; test host now uses ephemeral keys.
- [x] Exercise registration, Development-mode confirmation, login/JWT issuance, refresh rotation/replay rejection, and logout revocation through integration tests.
- [x] Verify five failed password attempts lock a customer account until an Admin unlocks it, then confirm login works again.
- [x] Verify confirmation links, unconfirmed-login blocking, password reset, refresh-token revocation, uniform forgot-password responses, token expiration/reuse, and simulated delivery failure through an isolated email test sink.
- [ ] Verify actual SMTP provider credentials, delivery, bounce/failure behavior, and production link host/HTTPS configuration.
- [x] Add negative authorization tests for customer access to staff routes and financial controls.
- [x] Verify the reserved SuperAdmin role cannot be assigned through the Admin API.
- [x] Prevent demotion of the seeded SuperAdmin and reserve Admin-account/role management for SuperAdmin.
- [x] Repair the customer shipment-detail AuthService test double and verify customer-only shipment actions render.
- [x] Test Dispatcher operational access and denial of user/financial decision routes.
- [x] Restrict role and account lifecycle management of Admin accounts to SuperAdmin.
- [x] Document the first role-to-route/use-case matrix in `AUTHORIZATION_MATRIX.md`.
- [x] Invalidate access tokens immediately when the account is disabled or its persisted role changes.
- [x] Invalidate access tokens issued before the last password change; keep refresh-token revocation on password reset.
- [x] Ensure concurrent refresh replay yields at most one token rotation and a normal unauthorized response for the loser.
- [x] Verify the domain failed-login lockout is enforced across the API login flow and can be cleared by the authorized Admin operation.
- [x] Audit successful claim, invoice, and payment lifecycle operations with actor/entity/IP context.

Acceptance: clean test database; no cross-tenant leakage; local registration/login and token lifecycle covered; full suite green.

## P1 — Authentication and authorization hardening

- [x] Verify refresh token digests, rotation/replay rejection, logout revocation, and password-reset revocation through code/tests.
- [x] Review refresh-token digest, rotation, replay, concurrency-stamp update, logout, and password-reset behavior in code/tests.
- [ ] Verify the concurrency guarantee against SQL Server and multi-instance deployment; in-memory HTTP race test is not a production database substitute.
- [ ] Review JWT configuration, key length/rotation, issuer/audience, HTTPS, CORS, and production secret sources.
- [x] Verify application email confirmation, password recovery, and unknown-account response through an isolated test sink.
- [x] Verify expired confirmation/reset links, safe repeated confirmation, and rejection of replayed password-reset tokens through an isolated test sink.
- [x] Verify simulated password-reset email delivery failure preserves the generic response and is recorded in the audit log.
- [x] Rate-limit public email confirmation token attempts per client IP and authenticated email-change requests per client IP + domain user ID.
- [ ] Verify actual provider configuration/delivery and review deployment-level resend limits across multiple API instances.
- [x] Draft role-to-route/use-case matrix and test representative Customer, Dispatcher, and Admin boundaries.
- [ ] Complete negative tests for every sensitive route and remaining command-level resource ownership rule.
- [x] Audit denied role/account management attempts and block Admin privilege escalation or Admin-account lifecycle changes.
- [x] Add audit records for successful claim, invoice, and payment lifecycle decisions.
- [ ] Review failed financial attempts, unsafe self/admin operations, and audit delivery/retry requirements for critical event history.

Acceptance: documented production security configuration, negative authorization tests, and reproducible account recovery.

## P2 — Financial integrity

- [ ] Keep mock payment gateway explicitly limited to local/demo use.
- [ ] Select provider and implement signed webhook verification, idempotency, duplicate/replay handling, reconciliation, and refunds.
- [ ] Define transaction boundary and consistency behavior for payment and invoice state; cover failures and retries.
- [ ] Audit invoice issue/cancel and claim approval/payout permissions and history.

Acceptance: no invoice shown as settled without provider-confirmed payment; auditable and idempotent financial operations.

## P3 — Core logistics product completeness

- [ ] Confirm desired pricing/quote and customer acceptance rules.
- [ ] Add pickup scheduling, delivery instructions, proof-of-delivery, exception/retry handling, and customer notifications.
- [ ] Add claims evidence, request-for-information, decision reasons, and history.
- [ ] Add operational status timelines and customer-friendly tracking details.

Acceptance: agreed customer and operations journeys have explicit state transitions and end-to-end coverage.

## P4 — Scale and operability

- [ ] Add/complete pagination, filtering, and maximum page size on all list endpoints.
- [ ] Add concurrency tokens where simultaneous edits can overwrite business state; test 409 handling.
- [ ] Measure account lookup overhead for per-request JWT role/status validation; consider distributed cached session versions with immediate invalidation semantics.
- [ ] Complete CI build/test/security checks and deployment smoke checks.
- [ ] Verify observability, alerting, backups, restore drills, migration/rollback procedures, and secret rotation.
- [x] Make the production frontend build independent of network access to Google Fonts; browser loads the already referenced stylesheet at runtime.

Acceptance: repeatable release process and measured recovery/operational readiness.

## Sequencing

Complete P0 authentication journey and authorization coverage before expanding UI workflows. Resolve P1 security behavior before exposing public accounts outside local/demo use. P2 is mandatory before real payments. P3 scope should be agreed with product stakeholders; P4 can proceed in parallel where it does not alter customer-visible behavior.
