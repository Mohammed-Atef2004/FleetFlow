# Implementation Progress

Updated: 13 December 2026

## Completed in this work session

- API integration test host now disables application Development/demo seeding, removing test data contamination.
- Added customer ownership integration tests covering shipments, claims, issued/draft invoices, and related payments.
- Verified full backend solution test suite after the latest lockout coverage: **795 passed, 0 failed, 0 skipped** (Domain 381, Application 270, Architecture 12, API 132).
- Reverified the full backend suite after adding email-link lifecycle and delivery-failure coverage: **797 passed, 0 failed, 0 skipped** (Domain 381, Application 270, Architecture 12, API 134).
- Full backend suite after introducing the email-verification and email-change rate limits: **799 passed, 0 failed, 0 skipped** (Domain 381, Application 270, Architecture 12, API 136). The account-scoped email-change limit test also confirms another account sharing the same IP remains allowed.
- Added dedicated rate-limit policies for public email verification attempts and authenticated email-change messages. Email changes are partitioned by remote IP + validated domain-user ID, so one account cannot flood a mailbox while other accounts on the same IP retain separate buckets. Focused integration tests passed.
- Added an API integration test proving five bad passwords lock the customer account, correct credentials remain blocked while locked, Admin unlock restores access, and correct login succeeds afterward. The focused test passed.
- Audited role enum, staff/customer route boundaries, shipment/claims/invoice/payment flows, and payment gateway registration.
- Wrote `PRODUCT_AUDIT.md`, `IMPLEMENTATION_ROADMAP.md`, and `ARCHITECTURAL_DECISIONS.md`.
- Diagnosed the registration test-host 500: ASP.NET Data Protection could not write its key ring to the protected user profile. Configured an ephemeral key provider in API test hosts and added a passing registration-to-confirmation-to-login integration test.
- Added an integration test proving logout revokes both the current access token and its refresh token.
- Added negative role tests confirming customers cannot access admin, dashboard, fleet, dispatcher claims, invoice payment, or payment refund routes.
- Added API-level regression coverage that rejects assigning the reserved SuperAdmin role.
- Closed a role-management gap: `SuperAdmin` could not be assigned but could previously be demoted. The domain now blocks changing that account's role, and the application handler reserves Admin role assignment and Admin-account role changes for a persisted SuperAdmin actor. Denied attempts are audited.
- Added an isolated email sink to test the SMTP-mode account path: unconfirmed login is blocked, confirmation link activates the account, password-reset link changes the password, old refresh tokens are revoked, and known/unknown forgot-password responses are identical.
- Added email token lifecycle coverage: expired confirmation/reset links and replayed password-reset links are rejected; repeating a successful confirmation is safely idempotent. Simulated reset-email delivery failures still return the generic anti-enumeration response and are written to audit logs.
- Disabled build-time Google Fonts inlining so Angular production builds do not fail when the build environment cannot reach Google; `npm run build` now succeeds offline.
- Frontend unit tests: **79 passed, 0 failed** (17 files), after repairing a stale AuthService mock and adding a customer shipment-action visibility check.
- Started the broader role matrix: Dispatcher can use operations but cannot access user administration, payments, invoice payment, or claim approval; Customer denial tests now include inventory, warehouses, shifts, and AI routes.
- Centralized account-management policy and restricted Admins from changing roles or lifecycle state of Admin accounts. The persisted role is checked; denials are audited. API integration coverage exercises role changes, deactivation/reactivation, deletion, and unlock denial.
- Added [AUTHORIZATION_MATRIX.md](AUTHORIZATION_MATRIX.md) to record observed route/use-case access. Expanded Customer denial tests to inventory, warehouses, shifts, and AI; added Dispatcher positive operations and negative finance/admin route tests.
- Authenticated request middleware now rejects access tokens when the persisted account is inactive/deleted or its current role differs. Added tests for immediate old-token denial after role change, role-current refresh, and access/refresh revocation after deactivation.
- Access tokens now carry an issuance-ticks claim; middleware also rejects tokens issued before the user's recorded password change. Password reset test verifies the already logged-in access token is denied.
- Concurrent refresh replay is now treated as an invalid token on Identity concurrency failure; API test asserts one of two simultaneous rotations succeeds and the other receives 401.
- Added audit actions for claim, invoice, and payment lifecycle operations, with actor/entity/IP metadata. Integration tests verify the generated audit records.
- API startup now fails fast for missing JWT issuer/audience or non-positive access/refresh lifetimes.

## Current state

- P0 ownership, test-isolation, registration/login in development mode, confirmation and recovery link flows, refresh rotation/replay, logout revocation, and customer-to-staff route denial: covered by integration tests.
- Expanded shipment ownership regression coverage to reject foreign-owner address changes, package additions/removals, and cancellation; expanded customer authorization checks for claim review/approval/rejection actions.
- Admin role escalation/demotion restrictions: covered by API and domain tests.
- Admin account lifecycle restrictions and Dispatcher route boundaries: covered by API integration tests.
- Role/status changes invalidate old JWTs immediately; concurrent refresh and financial decision audit coverage are included in the full suite.
- Failed-login lockout and administrative recovery are now covered end-to-end; latest full suite passes **795/795**.
- Email token expiry/reuse and password-reset delivery-failure handling are covered end-to-end; latest full suite passes **797/797**.
- Authorization matrix: first pass documented and representative Customer/Dispatcher/Admin boundaries tested; remaining actions and object ownership are still in the roadmap.
- Application-level email verification and password recovery: covered via the test sink, including expiration, reset-token replay rejection, and simulated delivery failure audit. Actual SMTP provider delivery, resend throttling policy, and production URL/key configuration still need review or environment-level verification.
- Email verification token guessing and authenticated email-change mail floods are rate limited and covered by API tests. A second account sharing the IP is independently allowed. Per-process limiter state still needs distributed enforcement/config review for multi-instance production deployments.
- Payment provider: mock implementation; demo only.
- Deployment runtime/operations: not revalidated in this work session.
- Frontend production build: passed with the offline-safe fonts setting; actual runtime Google Fonts availability remains browser/network dependent, with system font fallbacks configured.

## Next action

Continue the remaining sensitive route/object-ownership tests. Verify real SMTP delivery, strong JWT secrets, and persistent Data Protection keys in deployment. Measure the per-request account lookup added for immediate token role/status revocation and consider a distributed invalidation cache if traffic warrants it.
