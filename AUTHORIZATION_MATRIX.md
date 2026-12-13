# Authorization Matrix

Current API controller policies inspected on 12 December 2026. Route-level gates do not replace ownership checks or command/domain rules.

| Capability | Customer | Dispatcher | Admin | SuperAdmin |
|---|---|---|---|---|
| Register, login, email confirmation, password recovery | Public endpoints | Public endpoints | Public endpoints | Public endpoints |
| Own profile, password, email, 2FA | Yes | Yes | Yes | Yes |
| Shipments | Create and manage own customer actions; read only owned shipments | Operational read/create/dispatch/update | Operational read/create/dispatch/update | Operational read/create/dispatch/update |
| Claims | Submit/read own claims | Read and start review | Read, review, decide, process claim payment | Read, review, decide, process claim payment |
| Invoices | Read own issued invoices | Read/create/edit/issue/cancel | Read/create/edit/issue/cancel/pay | Read/create/edit/issue/cancel/pay |
| Payment records | Read only those tied to own invoices | No payment-controller access | Read/process/refund | Read/process/refund |
| Vehicles, drivers, shifts, inventory, warehouses | No | Operational access | Operational access | Operational access |
| Dashboard and AI operations | No | Yes | Yes | Yes |
| User directory and account administration | No | No | Manage ordinary accounts; cannot assign/change Admin roles or alter Admin accounts | Manage accounts and Admin roles; cannot assign or change the protected SuperAdmin role |

## Enforcement and test coverage

- Customer cross-account shipment, claim, invoice, and payment isolation has API integration tests.
- Cross-customer shipment address edits, package additions/removals, and cancellation are explicitly tested to return not-found.
- Customer denial of staff, dispatcher, administrative, and financial-control routes has API integration tests.
- Dispatcher operational access and denial of user administration, payment processing, invoice payment, and claim approval have API integration tests.
- Admin denial when attempting to assign Admin or change an Admin account's role is integration tested. The domain prevents changing the seeded SuperAdmin role, with a domain test.
- Authenticated requests reject stale role claims and inactive/deleted accounts; integration tests cover role-change and deactivation invalidation.
- Successful claim/invoice/payment lifecycle changes are audit logged with actor and entity context.
- Anonymous email confirmation/change-confirmation token attempts are rate limited per client IP; authenticated email-change mail sends are rate limited per IP + domain account. API integration tests cover both limits.
- Backend role gates remain the security boundary; frontend visibility is only presentation. Customer shipment-detail action visibility has a frontend test.

## Items still requiring focused review

- Shipment mutation ownership (address, package add/remove, cancel) is now exercised for foreign owners. Continue reviewing other entity mutations for object-level ownership and hidden existence leaks.
- Admin cannot role-change, deactivate, reactivate, delete, or unlock another Admin account; SuperAdmin-only management is enforced using persisted actor and target roles and denied attempts are audited.
- Decide whether Dispatcher should have read-only payment visibility; current PaymentsController allows Customer/Admin/SuperAdmin only.
- Role change, deactivation, and password reset invalidate access tokens; password reset also revokes refresh. The email recovery integration test covers the old session rejection.
- Authenticated request validation performs a database user lookup; benchmark and consider a distributed cache if measured traffic makes this material.
