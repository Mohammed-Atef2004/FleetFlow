# Architectural Decisions and Constraints

Updated: 12 December 2026

## ADR-001 — Preserve current four-role model until requirements change

**Status:** Current code fact / recommendation.

The persisted `UserRole` enum is Customer, Dispatcher, Admin, and SuperAdmin. Do not introduce Buyer or a driver login role without a confirmed use case and migration/authorization plan. Drivers are currently operations-managed records.

## ADR-002 — Customer data access is owner scoped

**Status:** Implemented and integration tested for covered APIs.

Customer shipment, claim, invoice, and payment reads must derive ownership from the authenticated account and associated business records, never from a caller-supplied customer ID. Foreign resource paths should not disclose existence. Preserve this rule in new endpoints and tests.

## ADR-003 — Payment gateway is demo-only

**Status:** Current code fact / production constraint.

Infrastructure currently registers `MockPaymentGateway`. A mock result is not evidence of money movement. A real provider must be introduced behind the gateway abstraction, with signed callbacks, idempotency, reconciliation, and explicit state transitions before real financial use.

## ADR-004 — Test hosts must not run application demo seeders

**Status:** Implemented.

API integration tests explicitly disable application and demo seed configuration. Test fixtures should create only the records they need, preventing environment-specific seed data from changing assertions.

## ADR-005 — Keep email verification; make the journey observable

**Status:** Development and application flow verified; real delivery remains environment dependent.

Do not remove email verification as a workaround for delivery/configuration problems. API tests now verify both development auto-confirm mode and SMTP-mode confirmation/reset links through an isolated test sink. Still verify the actual sender configuration, resend behavior, token expiry, and user-facing guidance in the deployed environment. For local demos, use the Development-only auto-confirm path or documented seeded accounts; do not weaken production account verification implicitly.

## ADR-006 — In-process domain event publication is not an external delivery guarantee

**Status:** Current architecture includes outbox/background processing; exact delivery/retry guarantees need operational verification.

Keep business state transitions explicit and test failure/retry paths. For external provider events and notifications, use durable idempotent processing and observable poison-message handling.

## ADR-007 — Reserve privileged account administration for SuperAdmin

**Status:** Implemented.

The SuperAdmin role cannot be assigned or changed through normal role-management operations. Standard Admin actors may manage ordinary accounts but cannot grant Admin or change, deactivate, reactivate, delete, or unlock an Admin account. The use cases check persisted actor/target roles and record denied attempts, so authorization does not rely solely on a potentially stale role claim in an existing JWT. The current observed role mapping is documented in `AUTHORIZATION_MATRIX.md`.

## ADR-008 — Validate access-token account state on each authenticated request

**Status:** Implemented; performance tradeoff recorded.

After cryptographic JWT validation and blacklist check, middleware compares the token role to the persisted domain role, verifies the account remains active and undeleted, and rejects a token issued before the recorded password change. This makes role changes, deactivation, and password reset effective immediately for existing access tokens. It requires one account lookup per authenticated request; measure before replacing it with a distributed cache because cached state can delay revocation.

## ADR-009 — Financial and claim audit records are best-effort

**Status:** Implemented for successful lifecycle operations.

The API records actor, entity, action, IP, and success for claim decisions, invoice lifecycle changes, and payment process/refund actions. `AuditService` intentionally logs and swallows persistence failures so an audit-store outage cannot make an already committed financial/domain action appear unsuccessful. If compliance requires durable audit as a transaction invariant, move these writes into the same transaction/outbox and add retry/alerting.
