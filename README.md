# FleetFlow — Smart Logistics & Fleet Management

![.NET](https://img.shields.io/badge/.NET-10.0-purple)
![C#](https://img.shields.io/badge/C%23-14-blue)
![SQL Server](https://img.shields.io/badge/SQL%20Server-2022-red)
![Architecture](https://img.shields.io/badge/Architecture-DDD%20%7C%20CQRS%20%7C%20Vertical%20Slice-success)
![Tests](https://img.shields.io/badge/Tests-802%20passing-brightgreen)
![Observability](https://img.shields.io/badge/Observability-OpenTelemetry-blueviolet)

FleetFlow is a full-stack logistics and fleet management platform for customer shipment requests and day-to-day fleet operations. It combines a .NET 10 API and SQL Server backend with an Angular customer portal and staff control tower.

The system models real-world logistics operations: fleet management, driver lifecycle, shift scheduling, shipment tracking with full route history, warehouse and inventory management, billing, payment processing, insurance claims, and a complete identity layer.

## Live demo

**[Open the FleetFlow live demo](https://fleetflow.runasp.net)** · [API readiness](https://fleetflow.runasp.net/health/ready)

The live site serves the Angular frontend and .NET API from one HTTPS origin. From the login page, use one of the four **Explore the live demo** role buttons to prefill a shared demo account, or register a customer account and start a new shipment journey.

| Demo role | What to explore |
| --- | --- |
| Customer | Create shipments and packages, follow shipment status and route history, view invoices and payment history, and submit or review claims. |
| Dispatcher | Manage dispatch work, shipment progress, drivers, shifts, fleet availability, and operational exceptions. |
| Admin | Operate vehicles, drivers, shifts, warehouses, inventory, shipments, invoices, payments, claims, and user records. |
| Super Admin | Explore the full staff workspace and system administration capabilities. |

The seeded driver records are fleet resources managed by staff; drivers do not have a separate sign-in role. Registration creates a Customer account. The shared demo database is disposable and accounts share operational data, so do not enter real customer information, payment details, or confidential data.

The project demonstrates practical implementation of:

- Domain-Driven Design (DDD) with rich Aggregate Roots
- Vertical Slice Architecture (features own their full stack)
- CQRS with MediatR
- Rich Domain Models (behavior-first, not anemic)
- Domain Events written to a transactional **Outbox** and dispatched after commit with retry/back-off
- Business Rules as first-class objects
- Result Pattern for explicit failure modeling
- Soft Delete & Audit Logging as cross-cutting infrastructure concerns
- Optimistic concurrency with SQL Server `rowversion` tokens (`409 Conflict`)
- Cursor-friendly pagination on every list endpoint (`PagedResult<T>`)
- ASP.NET Core Identity with JWT, hashed Refresh Tokens, and TOTP 2FA
- Authenticated-by-default authorization (fallback policy) with per-IP rate limiting on auth endpoints
- Architecture Tests with NetArchTest (6 enforced rules)
- Interceptor regression tests against a real database (SQLite in-memory)
- OpenTelemetry traces/metrics + structured logging + health probes
- End-to-end integration tests over the real HTTP pipeline (`WebApplicationFactory`)

---

## Domain Model

The system is organized around 10 Aggregate Roots, each owning its own consistency boundary.

| Aggregate Root | Responsibility | Key Value Objects / Entities |
|----------------|---------------|------------------------------|
| `Vehicle` | Fleet lifecycle, maintenance, fuel tracking | `VehiclePlateNumber`, `VehicleSpecification`, `FuelConsumption` |
| `Driver` | Driver lifecycle, license, rating, shift assignment | `DriverLicense`, `DriverRating`, `PhoneNumber` |
| `Shift` | Shift creation, start/complete/cancel lifecycle | `ShiftId` |
| `Shipment` | Full shipment lifecycle, route history, packages | `TrackingInfo`, `DeliveryAddress`, `Weight`, `Dimensions`, `RoutePoint` |
| `Warehouse` | Storage locations, item assignment, capacity | `Address`, `Capacity`, `StorageLocationId` |
| `InventoryItem` | Stock tracking, reorder thresholds, product info | `StockLevel`, `ProductInfo`, `Weight` |
| `User` | Identity, login/logout, account management | *(via ASP.NET Core Identity + custom domain)* |
| `Invoice` | Draft → Issued → Paid / Cancelled lifecycle, line items, totals | `InvoiceItem` |
| `Payment` | Processing, refunds, gateway failure tracking | `TransactionInfo`, `PaymentMethod` |
| `InsuranceClaim` | Submission, review, approval/rejection, payment | `ClaimAmount`, `ClaimDocument`, `ClaimNumber`, `ClaimItem` |

---

## Architecture

The project combines Domain-Driven Design, Vertical Slice Architecture, and CQRS — all grounded in Clean Architecture layering.

```
┌─────────────────────────────────────┐
│               API Layer             │
│  Controllers · Middlewares · Auth    │
└──────────────────┬──────────────────┘
                   │
                   ▼
┌─────────────────────────────────────┐
│          Application Layer          │
│  Features (Vertical Slices)         │
│  Commands · Queries · Handlers      │
│  Validators · DTOs · Mappings       │
│  Pipeline Behaviors                 │
└──────────────────┬──────────────────┘
                   │
                   ▼
┌─────────────────────────────────────┐
│             Domain Layer            │
│  Aggregates · Entities              │
│  Value Objects · Domain Events      │
│  Business Rules · SharedKernel      │
└──────────────────┬──────────────────┘
                   │
                   ▼
┌─────────────────────────────────────┐
│         Infrastructure Layer        │
│  EF Core · SQL Server               │
│  SaveChanges Interceptors           │
│  Repositories · Identity            │
│  Email · Token Blacklist            │
└─────────────────────────────────────┘
```

---

## Key Architectural Decisions

### Vertical Slice Architecture

Each Aggregate Root owns its full Application layer slice:

```
Application/Features/
├── Vehicles/
│   ├── Commands/
│   ├── Queries/
│   ├── DTOs/
│   └── Mappings/
├── Drivers/
├── Shifts/
├── Shipments/
├── Warehouses/
├── Inventory/
├── Invoices/
├── Payments/
├── Claim/
└── Users/
```

This keeps business capabilities cohesive and avoids horizontal coupling between unrelated features.

---

### Rich Domain Model

Business behavior lives inside the Aggregate, not in service classes.

```csharp
// Driver
var result = Driver.Hire(name, license);
driver.Suspend(DriverSuspensionReason.Misconduct);
driver.Reactivate();
driver.AssignShift(shiftId);
driver.RecordTripRating(4.5);

// Shipment
var shipment = Shipment.Create(senderId, address, trackingNumber);
shipment.AddPackage(description, weight, dimensions);
shipment.AssignCarrier("FedEx");
shipment.Dispatch();
shipment.AddRoutePoint(location, description, arrivedAt, RoutePointType.OutForDelivery);
shipment.MarkDelivered(deliveredAt, receivedBy);

// Vehicle
vehicle.ScheduleMaintenance(date, description);
vehicle.RecordFuelConsumption(consumption);
vehicle.Retire();
```

State transitions are never done by directly assigning properties. Every state change goes through a domain method that enforces the relevant business rules.

---

### Business Rules as First-Class Objects

Business invariants are encapsulated in dedicated rule classes.

```csharp
public sealed class DriverMustNotBeSuspendedRule : IBusinessRule
{
    private readonly DriverStatus _status;

    public DriverMustNotBeSuspendedRule(DriverStatus status) => _status = status;

    public bool IsBroken() => _status == DriverStatus.Suspended;

    public Error Error => DriverErrors.AlreadySuspended;
}
```

Aggregates check rules before executing any operation:

```csharp
public Result Suspend(DriverSuspensionReason reason)
{
    CheckRule(new DriverMustNotBeSuspendedRule(Status));
    // ...
}
```

The system contains **29 business rules** across all aggregates. Aggregates propagate the rule result instead of discarding it, so a rejected transition never mutates state.

---

### Domain Events & the Outbox

Aggregates raise Domain Events on every meaningful state change. There are **77 Domain Events** across the system.

```csharp
// Examples
VehicleRegisteredEvent
VehicleRetiredEvent
MaintenanceScheduledEvent
FuelConsumptionRecordedEvent

DriverHiredEvent
DriverSuspendedEvent
DriverReactivatedEvent
DriverPerformanceDroppedEvent
DriverShiftAssignedEvent

ShipmentCreatedEvent
ShipmentDispatchedEvent
ShipmentDeliveredEvent
ShipmentDeliveryFailedEvent
ShipmentCancelledEvent
RoutePointAddedEvent
ShipmentOutForDeliveryEvent

InvoiceCreatedEvent
InvoicePaidEvent
PaymentProcessedEvent
PaymentRefundedEvent

ClaimSubmittedEvent
UserRegisteredDomainEvent
UserTwoFactorEnabledDomainEvent
// ... and more
```

Events are published through the **Outbox pattern**, so an event can never be
lost between the database commit and its handlers:

1. `DomainEventInterceptor` runs inside `SavingChanges`. It collects the pending
   events from the tracked aggregates, clears them, and inserts one
   `OutboxMessage` row per event **into the same `DbContext`**. The aggregate
   change and its events therefore commit or roll back atomically.
2. `OutboxProcessor` is a `BackgroundService` that polls `OutboxMessages`,
   deserializes each payload, and publishes it through MediatR. Delivery is
   **at-least-once**: a crash after commit leaves the row unprocessed and the
   worker retries it, so handlers are written to be idempotent.
3. Failures are retried with exponential back-off
   (`RetryBaseDelaySeconds` → `RetryMaxDelaySeconds`) until `MaxRetries`, and
   the last error is kept on the row for inspection. `ProcessedOnUtc` marks a
   delivered event.

```csharp
// SavingChanges — atomic enqueue, no in-process side effects
public sealed class DomainEventInterceptor : SaveChangesInterceptor
{
    // Collect events, ClearDomainEvents(), add OutboxMessage rows to the
    // same context, then let the normal save commit everything together.
    // SaveChangesFailed: nothing to undo, because nothing was dispatched.
}
```

This replaces the old "publish after commit" interceptor, whose documented
limitation was losing events if the process died between commit and dispatch.
The configuration lives under `Outbox` in `appsettings.json` (`Enabled`,
`BatchSize`, `PollingIntervalSeconds`, `MaxRetries`, retry delays); set
`Outbox:Enabled=false` in tools or tests that do not want the worker running.

---

### Result Pattern

Expected failures are modeled explicitly — no exceptions for business rule violations.

```csharp
// Result<T> for operations that return a value
Result<Driver> result = Driver.Hire(name, license);

if (result.IsFailure)
    return result.Error; // typed Error, not an exception

var driver = result.Value;

// Result for void operations
Result suspendResult = driver.Suspend(reason);
```

Handlers treat a `Result` as data, never as a suggestion:

- every domain check is propagated — `CheckRule(...)` results are returned instead of ignored
- writes return the aggregate result, so an invalid transition can never persist partial state
- external input (money, currency, documents, payment methods) goes through `TryCreate` / `Create` factories that return `Result`, turning bad requests into 400s rather than 500s
- the same `Error` codes drive the HTTP status through `ErrorStatusMapper` (404 not found, 409 state conflict, 502 upstream payment failure, …)

---

### Read/Write Separation

Repositories expose two explicit paths:

- `EntityQuery` / `Query` is `AsNoTracking()` and is used by read-side projections
- `GetByIdAsync` is a tracked lookup used by command handlers that mutate and save the aggregate

Handlers persist through `IUnitOfWork.CompleteAsync(cancellationToken)`; there are no blocking `.Result` calls. Reads therefore never attach entities, and writes can never be lost because they were loaded through a no-tracking query. Every repository documents which members are the no-tracking read root and why the tracked lookups exist.

---

### Pagination

Every list endpoint returns a `PagedResult<T>` instead of a bare array, so a
client always knows whether it received a truncated list:

```json
{
  "items": [ ... ],
  "pageNumber": 2,
  "pageSize": 20,
  "totalCount": 137,
  "totalPages": 7,
  "hasPreviousPage": true,
  "hasNextPage": true
}
```

- `PaginationRequest.Create` normalizes the input in one place: `pageNumber < 1`
  becomes `1`, a missing/invalid `pageSize` becomes the default **20**, and any
  value above the maximum is clamped to **100**. A client cannot ask for an
  unbounded page and exhaust the server.
- The query translates the page to SQL `Skip`/`Take` and runs a separate
  `CountAsync`, so the database only materializes the requested rows.
- Controllers expose `pageNumber` / `pageSize` as optional query parameters and
  the response type is documented in Swagger.

---

### Optimistic Concurrency

`Entity<TId>` carries a database-generated `byte[] RowVersion` (SQL Server
`rowversion`), configured globally as a concurrency token for every non-owned
entity. When two requests load and save the same aggregate, the second
`SaveChanges` throws `DbUpdateConcurrencyException`, which the exception mapper
turns into an RFC 9457 **`409 Conflict`** response. Clients can retry against a
fresh read instead of silently overwriting each other's changes.

`Shipment.Version` remains a separate business-level counter; the `RowVersion`
token is purely the persistence-level guard. Owned types (for example
`MaintenanceSchedule`) do not inherit the token, because EF maps them as part of
the owner row.

---

### AI Integration

Six analytics capabilities provide deterministic results: maintenance
forecasting, fuel anomaly detection, claim risk scoring, claim document
extraction, inventory demand forecasting, and shipment ETA prediction. An
optional AI provider enriches selected results with explanations, while a fleet
assistant answers natural-language questions over a read-only snapshot.

The deterministic result is always the source of truth:

- Each feature computes a deterministic baseline with a pure calculator
  (`MaintenanceRiskCalculator`, `FuelAnomalyDetector`, `ClaimRiskCalculator`,
  `DemandForecastCalculator`, `EtaEstimator`), so it is unit-testable and works
  without any provider.
- An optional model call enriches the baseline with a short narrative. Any
  provider, timeout or parsing failure degrades to the deterministic result
  (`aiUsed = false`) instead of failing the request.
- The model is reached through `IAiService`; the registered HTTP adapter uses
  an OpenAI-compatible chat-completions contract, which supports Gemini and
  other compatible providers through configuration.
- Model output is treated as untrusted: prompts fence the data, JSON is parsed
  strictly, scores and quantities are clamped, and invalid output falls back.
- AI is disabled by default (`Ai:Enabled = false`), so the suite and local runs
  never depend on a live provider.

Two append-only history tables support the analytical features, because the
aggregates only store current snapshots: `VehicleFuelReadings` (per-reading
consumption and odometer delta) and `InventoryMovements` (every stock change).

---

### Exception Handling

Unexpected and infrastructure exceptions never reach the client raw. A single
`IExceptionHandler` (`API/Exceptions/GlobalExceptionHandler.cs`) is registered as
the outermost middleware with `app.UseExceptionHandler()` and writes
[RFC 9457](https://www.rfc-editor.org/rfc/rfc9457) Problem Details with
`application/problem+json`:

```json
{
  "type": "https://slfms.example/errors/validation",
  "title": "Validation failed",
  "status": 400,
  "detail": "One or more validation errors occurred.",
  "instance": "/api/Authentication/register",
  "errors": {
    "Password": ["Password must contain at least one special character (!?*.)."],
    "Email": ["Invalid email format."]
  },
  "traceId": "00-...-..."
}
```

Exception-to-status mapping lives in small `IExceptionMapping` classes, so a new
exception type only needs a new mapping plus one registration line:

| Exception | Status |
|---|---|
| `FluentValidation.ValidationException` | 400 (grouped `errors`) |
| `ArgumentException`, `FormatException`, `JsonException`, `BadHttpRequestException` | 400 / status from the exception |
| `KeyNotFoundException` | 404 |
| `UnauthorizedAccessException` | 403 |
| `DbUpdateConcurrencyException` | 409 |
| `TimeoutException` | 504 |
| Anything else | 500 (generic detail, no stack trace) |

Expected client errors are logged at `Information`/`Warning` without a stack
trace; unexpected errors are logged at `Error` with the full exception and the
`traceId`, which is also returned to the client for correlation. The Developer
Exception Page is intentionally not used, so Development and Production share
the same safe contract.

---

### Observability & Health Checks

- **Tracing & metrics** — OpenTelemetry is wired for ASP.NET Core, `HttpClient`
  and the .NET runtime. Instrumentation is always on, so every request produces
  an activity and its ids are attached to the logs. Exporting is opt-in: set
  `Observability:OtlpEndpoint` to an OTLP collector (Jaeger, Tempo, the
  OpenTelemetry Collector, …) and traces/metrics ship there; with no endpoint
  nothing leaves the process, keeping local runs and CI dependency-free.
  Health probes are filtered out of the trace stream.
- **Structured logging** — `Logging:UseJsonConsole` switches between a compact
  human-readable console (local development) and one JSON object per line
  (containers). `ActivityTrackingOptions` adds `TraceId`, `SpanId` and
  `ParentId` to every entry, so a log line can be joined to its trace.
- **Health probes** — `/health/live` proves the process is up;
  `/health/ready` additionally runs `DatabaseHealthCheck` (SQL Server
  `CanConnectAsync`) and `DistributedCacheHealthCheck` (the Redis-backed
  blacklist cache). An orchestrator or load balancer can therefore stop routing
  traffic to an instance that cannot serve it. Both probes stay anonymous.

---

### Soft Delete & Audit Logging

Implemented as cross-cutting infrastructure concerns via EF Core interceptors. Aggregates implement the relevant interfaces:

```csharp
public class Vehicle : AggregateRoot<VehicleId>, IAudiatable, ISoftDeletable
{
    // Soft delete
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAtUtc { get; private set; }

    // Audit
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }
}
```

The `SoftDeleteInterceptor` handles deletion automatically — business logic never touches deletion flags directly.

Authentication and profile actions are recorded through `IAuditService` into the `AuditLogs` table. Audit writes are **best-effort**: the audited operation has already succeeded or failed by the time the row is written, so `AuditLog.Create` trims and caps every free-text field to the column limits, and a transient database error is logged as a warning instead of turning a successful login/registration into a 500.

---

### CQRS

Commands mutate state. Queries read state. Never mixed.

**Commands (examples)**

```
HireDriverCommand
SuspendDriverCommand
CreateShipmentCommand
DispatchShipmentCommand
AssignCarrierCommand
ScheduleMaintenanceCommand
SubmitClaimCommand
ProcessPaymentCommand
```

**Queries (examples)**

```
GetDriverByIdQuery
GetShipmentByIdQuery
GetVehicleByIdQuery
GetWarehouseByIdQuery
GetProfileQuery
GetClaimsByStatusQuery
```

---

### MediatR Pipeline Behaviors

Every request passes through a shared pipeline before reaching its handler.

```
Request
  ↓
LoggingBehavior      (structured request/response logging)
  ↓
ValidationBehavior   (FluentValidation — fails fast before handler)
  ↓
Handler
```

---

## Features

### Fleet Management
- Vehicle registration with uniqueness enforcement (plate number)
- Vehicle detail, lifecycle status and availability tracking
- Fuel consumption recording with odometer history
- Maintenance scheduling and maintenance history with validation
- Vehicle status tracking (Available → InMaintenance → Retired)
- Driver records, license status, suspension/reactivation and performance ratings
- Shift scheduling and lifecycle management, with overlap prevention
- Soft delete and audit trail for supported operations

### Driver Management
- Driver onboarding with license validation
- Suspension and reactivation with reason tracking
- Performance-based rating (triggers `DriverPerformanceDroppedEvent` below 3.5)
- Shift assignment with overlap prevention
- Name and license update

### Shift Management
- Shift creation with duration validation
- Lifecycle: Planned → Active → Completed / Cancelled

### Shipment Management
- Customer shipment requests with pickup/delivery details and priority (Economy, Standard, Express, Overnight)
- Package creation and editing (weight, dimensions, fragile/refrigeration flags, declared value)
- Dispatcher carrier assignment and dispatch with business preconditions
- Shipment status and route history (Transit, Customs Clearance, Sorting Facility, Out for Delivery)
- Status updates derived from route events, plus delivery confirmation/failure and cancellation reasons
- Customer shipment tracking and shipment detail view

### Warehouse Management
- Warehouse registration with address
- Storage location management with capacity
- Inventory item assignment and unassignment to storage locations

### Inventory Management
- Inventory item creation with product info and stock level
- Stock additions and removals
- Reorder threshold management
- Item deactivation
- Out-of-stock and reorder-needed events

### Insurance Claims
- Claim submission against a shipment with validated optional supporting document
- Claim item line management with currency matching and overflow guards
- Lifecycle: Submitted → UnderReview → Approved / Rejected → PaymentProcessed → Closed
- Approved amount cannot exceed the claimed amount or change currency
- Rejection reasons and descriptions are trimmed and length-bounded
- Claim approval/payment status is recorded in the workflow; actual claim payouts to a bank account are not integrated

Customers and authorized staff can follow claim review and its recorded payment status. A claim status of payment processed is a logistics workflow record; the demo does not send claim funds to a bank account.

### Fleet Insights (deterministic first)
- Predictive maintenance — per-vehicle risk from overdue schedules and odometer readings
- Fuel anomaly detection — consumption spikes measured against each vehicle's own baseline
- Claim risk/fraud scoring — explainable score from amount, customer history, documents and itemisation
- Claim document extraction — structured fields from text or image documents, with strict validation and warnings
- Inventory demand forecasting — average outflow, reorder point and suggested order quantity
- Shipment ETA prediction — predicted delivery date, confidence score and delay risk
- Fleet assistant — natural-language answers over a read-only fleet snapshot

The forecasts and risk scores use explainable rules and work without an AI provider. The optional LLM turns fleet snapshots into plain-language summaries and extracts fields from an uploaded claim document; it never authorizes or executes operations. The hosted FleetFlow demo is configured with Gemini through the OpenAI-compatible provider adapter. Provider quotas and availability apply. Document extraction sends the selected document to that provider, so use synthetic demo documents only and review provider privacy and data-retention terms. `aiUsed` reports whether optional model enrichment ran.

Configure another OpenAI-compatible provider with `Ai__Enabled=true`, `Ai__ApiKey` stored as a hosting secret, `Ai__BaseUrl`, and `Ai__Model`. Never put the key in Angular configuration or source control. AI routes are limited to 10 requests per authenticated account per minute; shared public demo personas share that limit.

### Financial Operations
- Invoice lifecycle: Draft → Issued → Paid / Cancelled, with Draft-only item edits
- Line totals (`price × quantity`) and an invoice total derived from them
- Customer-owned issued invoices can start a Stripe Checkout session; customers cannot choose or alter the amount
- Only a verified Stripe webhook can mark an online payment processed and move the invoice to Paid
- Webhook signatures have a five-minute tolerance; event IDs are persisted for idempotency, and amount/currency/session metadata are checked against the pending payment
- Expired and failed Checkout sessions are recorded as failed payment attempts; customers can retry from the invoice
- The manual mock gateway is restricted to Development and Demo and must never be used to accept real money
- The public demo uses the simulator; no real card charge is taken from a demo payment
- Payment history and simulated/manual refunds remain available for non-Stripe methods. Stripe refunds are blocked until a provider refund flow exists; local status is never changed to claim that Stripe returned money

Configure `Stripe:SecretKey`, `Stripe:WebhookSecret`, `Stripe:Currency=usd`, `Stripe:SuccessUrl`, and `Stripe:CancelUrl` as hosting secrets/settings. Point success/cancel URLs to the Angular `/payments` page with `checkout=success` and `checkout=cancelled`; the app appends the payment ID and verifies the result through the authenticated API. This first release intentionally supports USD only because invoice currency is not yet modeled. `GET /api/payments/capabilities` reports whether Stripe checkout or the demo simulator is enabled without exposing secrets. Register `POST /api/webhooks/stripe` in Stripe. Use Stripe test keys and test cards before enabling live mode. For real payments the merchant account must be eligible in a Stripe-supported country; a test-mode integration by itself does not enable live settlement. Stripe invoice checkout does not disburse claim payouts or driver payments.

### Audit Trail
- `AuditLogs` records authentication/profile events and selected business actions; Admins and SuperAdmins can search and page through the audit trail in the application
- Free-text fields are normalised and capped to the configured column sizes
- Audit persistence is best-effort and cannot break the audited auth operation

### Identity & Access Management
- User registration and login
- Email confirmation workflow
- Password reset workflow
- JWT access tokens + sliding Refresh Tokens
- Two-Factor Authentication (TOTP via Otp.NET)
- Token blacklisting for logout revocation
- Role-Based and Claims-Based Authorization
- Account lock/unlock, deactivation, reactivation

---

## AI Endpoints

All AI endpoints live under `api/ai` and share the deterministic-first contract.

| Method | Route | Purpose |
|--------|-------|---------|
| `GET` | `api/ai/maintenance-forecast?vehicleId=` | Maintenance risk forecast (all vehicles when omitted) |
| `GET` | `api/ai/fuel-anomalies?vehicleId=&lookbackDays=90` | Fuel consumption anomalies |
| `GET` | `api/ai/inventory/demand-forecast?inventoryItemId=&lookbackDays=90&horizonDays=30` | Demand forecast and reorder suggestion |
| `GET` | `api/ai/shipments/{id}/eta` | Delivery ETA, confidence and delay risk |
| `GET` | `api/ai/claims/{id}/risk` | Claim risk/fraud assessment |
| `POST` | `api/ai/claims/extract-document` | Extract claim fields from a text or image document |
| `POST` | `api/ai/assistant` | Ask a question about the current fleet snapshot |

The document-extraction endpoint accepts base64 content (`fileName`, `contentType`, `contentBase64`, optional `claimId`) and supports plain text, CSV, JSON, PNG, JPEG and WebP up to 5 MB.

All routes require Dispatcher, Admin or SuperAdmin authorization and share a 10 requests/minute per-account limit to bound usage of the paid provider. Uploaded documents are sent to the configured AI provider for extraction; use synthetic demo documents only.

---

## Security

### Authentication Stack
- ASP.NET Core Identity (persistence + password hashing)
- JWT access tokens
- Refresh tokens (sliding expiry) **stored only as SHA-256 digests** — the raw token never reaches the database
- Two-Factor Authentication — TOTP via `Otp.NET`, compatible with standard authenticator apps

### Token Revocation
Logged-out tokens are tracked in a distributed blacklist keyed by `jti`, with an
absolute expiry equal to the token's own lifetime. `ITokenBlacklistService` is
async and backed by `IDistributedCache`: **Redis** when
`Redis:ConnectionString` is set, and the in-process distributed memory cache
otherwise. The `BlacklistMiddleware` rejects revoked tokens on every request, so
revocation survives a restart and works across multiple API instances.

### Authorization
- **Authenticated by default** — a global `FallbackPolicy` requires an
  authenticated user, so a new controller is protected even if the author
  forgets `[Authorize]`. Only the auth endpoints (`register`, `login`,
  `confirm-email`, `forgot-password`, ...) and the health probes opt out with
  `[AllowAnonymous]`.
- Role-Based Authorization
- Claims-Based Authorization
- Admin management endpoints separated into a dedicated `AdminController`,
  including a paged/searchable `GET api/admin/users` directory
- Fleet listing via `GET api/vehicles` (paged, optional status filter)
- Fleet-wide counters for the control-tower dashboard via
  `GET api/dashboard/summary` (shipments, drivers, shifts, vehicles,
  warehouses, inventory, invoices, claims and processed payments)

### Abuse Protection
The anonymous authentication endpoints are throttled per client IP with the
built-in ASP.NET Core rate limiter (fixed window, default **10 requests per 60
seconds**). Rejections return RFC 9457 **429 Too Many Requests** through the
same Problem Details contract as every other error. The limits are tunable via
`RateLimiting:Auth:PermitLimit` and `RateLimiting:Auth:WindowSeconds`.

CORS origins are configuration-driven (`Cors:AllowedOrigins`), so a deployment
can allow its real frontend host without editing code; `localhost:4200` is the
default.

---

## Tech Stack

| Category | Technology |
|----------|------------|
| Runtime | .NET 10 |
| Language | C# 14 |
| API | ASP.NET Core |
| ORM | Entity Framework Core 10 |
| Database | SQL Server |
| Architecture | DDD + CQRS + Vertical Slice |
| Mediator | MediatR 14 |
| Validation | FluentValidation |
| Mapping | AutoMapper |
| Authentication | JWT + ASP.NET Core Identity |
| Two-Factor Auth | Otp.NET (TOTP) |
| Caching / Blacklist | Redis (`IDistributedCache`, in-memory fallback) |
| Background Processing | `BackgroundService` outbox dispatcher |
| Observability | OpenTelemetry + structured console logging |
| Email | MailKit |
| Testing | xUnit + FluentAssertions + `WebApplicationFactory` |
| Architecture Testing | NetArchTest |
| Containerization | Docker + Docker Compose |
| CI/CD | GitHub Actions (test/build + GHCR image publishing) |

---

## Project Structure

The tree below shows the logical layers; on disk they live under `Backend/src/`
and `Backend/tests/`, while the Angular app is in `Front-End/`.

```
SLFMS/
├── API/
│   ├── Controllers/          # AuthenticationController, ShipmentController,
│   │                         # VehicleController, ... (one namespace)
│   ├── Exceptions/           # GlobalExceptionHandler + IExceptionMapping
│   ├── Middlewares/          # BlacklistMiddleware
│   └── Observability/        # OpenTelemetry wiring + DatabaseHealthCheck
│
├── Application/
│   ├── Features/
│   │   ├── Vehicles/         # Commands, Queries, DTOs, Mappings
│   │   ├── Drivers/
│   │   ├── Shifts/
│   │   ├── Shipments/
│   │   ├── Warehouses/
│   │   ├── Inventory/
│   │   ├── Invoices/
│   │   ├── Payments/
│   │   ├── Claim/
│   │   ├── Ai/               # Fleet assistant
│   │   └── Users/
│   └── Common/
│       ├── Ai/               # IAiService, prompts, JSON/narrative helpers
│       ├── Behaviors/        # LoggingBehavior, ValidationBehavior
│       └── Interfaces/       # IEmailService, ITokenService, ICacheService, ...
│
├── Domain/
│   ├── SharedKernel/         # AggregateRoot<T>, Entity<T> (RowVersion),
│   │                         # ValueObject, IBusinessRule, Result<T>, Error,
│   │                         # DomainEvent, PagedResult<T>, PaginationRequest
│   ├── Vehicles/
│   ├── Drivers/
│   ├── Shifts/
│   ├── Shipments/
│   ├── Warehouse/
│   ├── Inventory/
│   ├── Invoices/
│   ├── Payments/
│   ├── Claims/
│   └── Users/
│
├── Infrastructure/
│   ├── Persistence/
│   │   ├── Configurations/   # EF Core fluent configs per aggregate
│   │   ├── Data/             # AppDbContext, concurrency-token conventions
│   │   ├── Interceptors/     # DomainEventInterceptor, SoftDeleteInterceptor
│   │   └── Outbox/           # OutboxMessage, serializer, OutboxProcessor
│   ├── Repositories/         # One repository per aggregate root
│   ├── Services/             # EmailService, TokenBlacklistService,
│   │                         # InMemoryCacheService, MockPaymentGateway,
│   │                         # OpenAiService
│   └── Identity/             # ApplicationUser, IdentityService, RefreshTokenHasher
│
├── Domain.Tests/
│   ├── DriverTests.cs
│   ├── ShipmentTests.cs
│   ├── VehicleTests.cs
│   ├── ShiftTests.cs
│   ├── WarehouseTests.cs
│   ├── InventoryItemTests.cs
│   ├── InvoiceTests.cs
│   ├── InsuranceClaimHardeningTests.cs
│   └── PaymentHardeningTests.cs
│
├── Application.Tests/
│   ├── Features/                      # handler tests with in-memory repositories
│   └── Fakes/                         # repositories, unit of work, gateway, audit
│
├── Architecture.Tests/
│   ├── LayerDependencyTests.cs        # 6 enforced rules (NetArchTest)
│   └── DomainEventInterceptorTests.cs # Outbox enqueue on commit (SQLite in-memory)
│
└── API.Tests/
    ├── Errors/                        # unified Problem Details contract
    ├── Exceptions/                    # GlobalExceptionHandler + TestServer pipeline
    ├── Infrastructure/                # audit normalisation + DI registration guards
    └── Integration/                   # ApiFactory + end-to-end HTTP tests
```

---

## Running the Project

### Public demo on MonsterASP.NET (IIS + SQL Server)

The public FleetFlow demo is hosted at [`https://fleetflow.runasp.net`](https://fleetflow.runasp.net). The Angular production build is bundled into the ASP.NET website, so UI and API share one HTTPS origin and use the relative `/api` base path. HTTPS and HTTP-to-HTTPS redirect are enabled. The `/health/ready` endpoint reports application and SQL readiness. This is a portfolio demo, not a customer production service. See MonsterASP.NET's [current .NET 10 hosting details](https://www.monsterasp.net/.NET10-Hosting/), [ASP.NET Core + MSSQL guide](https://help.monsterasp.net/websites/frameworks/aspnet-core-with-mssql), and [GitHub Actions Web Deploy guide](https://help.monsterasp.net/websites/git-deploy/github-actions).

#### 1. Create the website and SQL Server database

Create a MonsterASP.NET website configured for .NET 10 and an MSSQL database in the same plan/region. Use the **local** SQL connection string from the Control Panel for the hosted site; the remote connection string is for development machines and requires remote database access. Set it as a website environment variable, not in GitHub or `appsettings.json`:

```text
ConnectionStrings__DefaultConnection=<MonsterASP local SQL Server connection string>
```

#### 2. Configure the website environment

Set these values in MonsterASP.NET → Website → Scripting → Environment variables, then restart the application:

```text
ASPNETCORE_ENVIRONMENT=Demo
Database__AutoMigrate=true
Seed__Enabled=true
Seed__DemoData__Enabled=true
EmailSettings__DeliveryMode=Demo
DataProtection__KeysPath=../private/keys
Jwt__SecretKey=<unique random value of at least 32 characters>
Jwt__Issuer=SLFMS-API
Jwt__Audience=SLFMS-Client
ApiSettings__ClientBaseUrl=https://fleetflow.runasp.net
Cors__AllowedOrigins__0=https://fleetflow.runasp.net
AllowedHosts=fleetflow.runasp.net
```

Also set the bootstrap administrator values (`Seed__SuperAdmin__Email`, `Seed__SuperAdmin__Username`, `Seed__SuperAdmin__Password`) to strong private values. Do **not** share or publish this administrator account. Configure the public seeded customer account as follows; these credentials are intentionally public and only suitable for the disposable demo database:

```text
Seed__DemoCustomer__Email=demo.customer@slfms.local
Seed__DemoCustomer__Username=demo-customer
Seed__DemoCustomer__Password=DemoCustomer!ChangeMe2026
Seed__DemoCustomer__FirstName=Demo
Seed__DemoCustomer__LastName=Customer
Seed__DemoDispatcher__Email=demo.dispatcher@slfms.local
Seed__DemoDispatcher__Username=demo-dispatcher
Seed__DemoDispatcher__Password=DemoDispatcher!ChangeMe2026
Seed__DemoDispatcher__FirstName=Demo
Seed__DemoDispatcher__LastName=Dispatcher
Seed__DemoAdmin__Email=demo.admin@slfms.local
Seed__DemoAdmin__Username=demo-admin
Seed__DemoAdmin__Password=DemoAdmin!ChangeMe2026
Seed__DemoAdmin__FirstName=Demo
Seed__DemoAdmin__LastName=Admin
Seed__DemoSuperAdmin__Email=demo.superadmin@slfms.local
Seed__DemoSuperAdmin__Username=demo-superadmin
Seed__DemoSuperAdmin__Password=DemoSuperAdmin!ChangeMe2026
Seed__DemoSuperAdmin__FirstName=Demo
Seed__DemoSuperAdmin__LastName=SuperAdmin
```

All four demo identities (Customer, Dispatcher, Admin and SuperAdmin) are shared public accounts. Their demo passwords are intentionally published in the demo frontend and login page, so never reuse them elsewhere. Admin and SuperAdmin can inspect the staff user list but the API blocks all public demo identities from changing passwords, email, two-factor settings, or user access; admin demo identities cannot change roles, deactivate, reactivate, unlock, or delete accounts. They can still update operational demo records; the shared database is disposable. The separate `Seed__SuperAdmin__*` bootstrap identity remains private and must never be published. There is no Driver login role in this application: drivers are fleet records managed by staff accounts, not interactive users.

Use a random JWT key and keep it private even for the demo. The `Demo` environment is intentionally separate from ASP.NET `Development`: Swagger/developer error pages stay off. It requires the demo mail mode, SQL connection, HTTPS client URL, persistent Data Protection key path, and a demo customer seed before startup. The key path resolves outside the public `wwwroot` directory to MonsterASP.NET's persistent private folder; see its [Data Protection key guidance](https://help.monsterasp.net/websites/configuration/data-protection-keys).

The demo seeder creates 15 sample vehicles, 14 driver records, and sample operational, shipment, billing, and claims data on a fresh empty database. It intentionally does not overwrite a database that already contains business data. The demo mail mode confirms new registrations to keep visitor onboarding simple and suppresses outbound account emails without logging their links or tokens. Password reset and email-change confirmation cannot reach a real inbox in this mode. Visitors can create their own accounts; the shared seeded customer is for viewing the sample shipment history. Do not enter personal, payment-card, or other real customer data. Demo users share and can change the seeded customer's data, so treat this database as disposable. The app uses in-process token blacklist storage without Redis and is intended for a single demo instance only.

#### 3. Add Web Deploy credentials to GitHub

Enable WebDeploy for the website in the MonsterASP.NET Control Panel, then add these **repository Actions secrets** using the values from its Visual Studio/WebDeploy access card:

| GitHub secret | MonsterASP.NET value |
| --- | --- |
| `MONSTER_WEBSITE_NAME` | Website/site name |
| `MONSTER_SERVER_URL` | Web Deploy server URL |
| `MONSTER_SERVER_USERNAME` | Web Deploy username |
| `MONSTER_SERVER_PASSWORD` | Web Deploy password |

Add a repository **Actions variable** named `MONSTER_DEMO_BASE_URL` with the site's HTTPS URL. The SQL password and app secrets remain configured only in the MonsterASP.NET Control Panel.

For automated deployments to FleetFlow, make sure the Web Deploy secrets point to the `fleetflow.runasp.net` website and set `MONSTER_DEMO_BASE_URL=https://fleetflow.runasp.net`. After the website settings and SQL database are ready, setting `MONSTER_DEMO_DEPLOY_ENABLED` to `true` allows pushes to `demo/local-demo-build` to deploy after workflow checks pass. Keep the variable unset/false if those Web Deploy credentials still target another site. The workflow can also be started manually when GitHub exposes it for the selected branch.

#### 4. Deploy and smoke-check

After enabling deployment, push a change to `demo/local-demo-build` (or start the workflow manually when available). The workflow restores, builds and tests the backend and frontend, bundles Angular into the IIS publish output, deploys through Web Deploy, and polls `/health/ready` to verify the app can reach SQL Server. After a successful run, open the site, register a customer account or use the shared demo customer above, and exercise the customer shipment journey.

Hosting resource limits depend on the current plan and may trigger application-pool recycling under load; check the provider's [current plan limits](https://www.monsterasp.net/.NET10-Hosting/) and monitor usage. This hosting arrangement is not a production service: it has no real email delivery, no distributed Redis or multi-instance guarantees, and no configured live payment credentials. Stripe Checkout and signed webhook handling are implemented, but live collection is unavailable until an eligible merchant account and webhook are configured. The public demo uses simulated payments only.

### Clone

```bash
git clone https://github.com/Mohammed-Atef2004/Smart-Logistics-Fleet-Management-System.git
```

### Configure

Never commit secrets. The API reads configuration from `appsettings.json`,
environment variables, and — in development — .NET user secrets (the API
project already declares a `UserSecretsId`).

```bash
cd Backend/src/API

# Required: JWT signing key (HS256 requires at least 32 characters)
dotnet user-secrets set "Jwt:SecretKey" "<long-random-value>"

# Optional: SMTP credentials for confirmation / reset emails.
# In Development the API defaults to EmailSettings:DeliveryMode=Console,
# which logs the confirmation/reset link instead of sending mail.
dotnet user-secrets set "EmailSettings:Email" "you@gmail.com"
dotnet user-secrets set "EmailSettings:Password" "<app-password>"

# Optional: seed the first SuperAdmin (and all roles) on startup.
dotnet user-secrets set "Seed:Enabled" "true"
dotnet user-secrets set "Seed:SuperAdmin:Email" "admin@slfms.local"
dotnet user-secrets set "Seed:SuperAdmin:Username" "superadmin"
dotnet user-secrets set "Seed:SuperAdmin:Password" "<strong-password>"

# Optional: enable AI enrichment with an OpenAI-compatible provider. Disabled by default.
dotnet user-secrets set "Ai:Enabled" "true"
dotnet user-secrets set "Ai:ApiKey" "<provider-api-key>"

# Optional: share the token blacklist across instances / restarts.
dotnet user-secrets set "Redis:ConnectionString" "localhost:6379"

# Optional: export traces and metrics to an OTLP collector.
dotnet user-secrets set "Observability:OtlpEndpoint" "http://localhost:4317"
```

Production uses environment variables instead: `Jwt__SecretKey`,
`EmailSettings__Password`, `Ai__ApiKey`, `ConnectionStrings__DefaultConnection`, and so on.

> AI is disabled unless `Ai:Enabled` is `true` **and** an API key is present.
> When disabled, every AI endpoint still returns its deterministic result with
> `aiUsed: false`; only the narrative is missing.

The non-secret defaults live in `API/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=...;Database=SLFMS;..."
  },
  "Jwt": {
    "Issuer": "SLFMS-API",
    "Audience": "SLFMS-Client",
    "AccessTokenMinutes": 15,
    "RefreshTokenDays": 7
  },
  "Redis": {
    "ConnectionString": ""
  },
  "Outbox": {
    "Enabled": true,
    "BatchSize": 20,
    "PollingIntervalSeconds": 5,
    "MaxRetries": 10,
    "RetryBaseDelaySeconds": 10,
    "RetryMaxDelaySeconds": 3600
  },
  "Observability": {
    "ServiceName": "slfms-api",
    "OtlpEndpoint": ""
  },
  "Cors": {
    "AllowedOrigins": [
      "http://localhost:4200"
    ]
  },
  "RateLimiting": {
    "Auth": {
      "PermitLimit": 10,
      "WindowSeconds": 60
    }
  },
  "Logging": {
    "UseJsonConsole": false
  },
  "EmailSettings": {
    "DeliveryMode": "Smtp",
    "Host": "smtp.gmail.com",
    "Port": 587
  },
  "ApiSettings": {
    "BaseUrl": "https://localhost:7163",
    "ClientBaseUrl": "http://localhost:4200"
  },
  "Seed": {
    "Enabled": false,
    "SuperAdmin": {
      "Email": "",
      "Username": "",
      "Password": ""
    }
  },
  "Ai": {
    "Enabled": false,
    "BaseUrl": "https://api.openai.com/v1",
    "Model": "gpt-4o-mini"
  }
}
```

> The API fails fast at startup if `Jwt:SecretKey` is missing or shorter than
> 32 characters, instead of throwing an opaque `ArgumentNullException` on the
> first authenticated request.

### Apply Migrations

```bash
dotnet ef database update \
  --project Backend/src/Infrastructure \
  --startup-project Backend/src/API
```

### Run

```bash
dotnet run --project Backend/src/API
```

Swagger UI: `https://localhost:{port}/swagger`

### Docker

The repository ships production images for both services plus a Compose stack
that runs SQL Server, Redis, the API and the Angular frontend together.

```bash
cp .env.example .env          # then edit the secrets and SuperAdmin password
docker compose up --build
```

| Service | URL |
|---------|-----|
| Frontend | http://localhost:4200 |
| API | http://localhost:5022 |
| SQL Server | `localhost:1433` |
| Redis | `localhost:6379` |

The API image is multi-stage (`sdk` → `aspnet`) and runs as the non-root `app`
user. The frontend image builds the Angular bundle with Node 24 and serves it
through nginx, which also proxies `/api` to the API container so the browser
stays on one origin.

Redis backs the token blacklist, so logout revocation is shared across
instances and survives a restart. The API waits for both SQL Server and Redis
health checks before starting.

On startup the API applies EF Core migrations when `Database:AutoMigrate` is
`true`. Compose enables it so a fresh SQL Server volume is initialised
automatically; it stays `false` by default for normal `dotnet run` usage.

Compose also enables the demo seeder: it creates the application roles and the
first **SuperAdmin** from `SUPERADMIN_EMAIL`, `SUPERADMIN_USERNAME` and
`SUPERADMIN_PASSWORD` in `.env`. No default password is committed; change it
after the first sign-in. Account emails use `EmailSettings__DeliveryMode=Console`
in Compose, so confirmation and password-reset links are printed to the API log
instead of requiring SMTP credentials. Set `PUBLIC_CLIENT_URL` if the Angular
app is not served on `http://localhost:4200`, so those links open the right host.

For a demo that is not empty, Compose also seeds realistic business data
(warehouses, inventory with movement history, vehicles with fuel readings and
maintenance, drivers, shifts, shipments in every lifecycle state, invoices,
payments and insurance claims). It runs only when the business tables are empty,
so restarting the stack never duplicates it. Set `SEED_DEMO_DATA=false` in
`.env` for a clean stack. Locally, enable it with
`Seed__DemoData__Enabled=true` (it still requires `Seed__Enabled=true`).

Compose also turns on JSON console logging (`Logging__UseJsonConsole=true`).
Set `OTLP_ENDPOINT` in `.env` to point the API at an OTLP collector; leave it
empty to keep traces and metrics in-process.

> Set `MSSQL_SA_PASSWORD` to a strong password (no semicolons) and
> `JWT_SECRET_KEY` to at least 32 characters. Both are read from `.env`, which
> is git-ignored.

---

## Continuous Integration & Delivery

### CI — `.github/workflows/ci.yml`

Runs on every push and pull request:

- **Backend** — restore, Release build, the full xUnit suite, and
  `dotnet ef migrations has-pending-model-changes` (a model change without a
  migration fails the build).
- **Frontend** — `npm ci`, production build, and the Vitest suite.
- **Docker** — builds both images with Buildx and GitHub Actions layer caching
  after the tests pass.

### CD — `.github/workflows/cd.yml`

Publishing is gated on a green CI run:

- Every successful CI run on `main` builds and pushes the API and frontend
  images to **GHCR** (`ghcr.io/<owner>/<repo>/api` and `/frontend`) with
  `sha`, branch and `latest` tags.
- Tags matching `v*` (for example `v1.0.0`) additionally produce semver tags.
- The workflow checks out the exact commit CI validated, lowercases the image
  prefix, and reuses the layer cache from the CI builds.

---

## Testing

```bash
dotnet test
```

The suite currently contains **802 passing backend tests**:

- **Domain Unit Tests** (381) — aggregate behavior for all 10 aggregates (lifecycle transitions, invariants, value-object validation, money/currency rules, etc.)
- **Application Handler Tests** (271) — commands and queries exercised with in-memory repositories, a fake unit of work, a fake payment gateway, a fake audit service and a fake AI service; they assert tracked reads, NotFound, invalid input, pagination metadata, persistence, and that AI enrichment degrades cleanly when disabled
- **Architecture Tests** (12) — layer dependency and consistency rules enforced with NetArchTest (Domain has no Infrastructure references, handlers and aggregates are sealed, controllers share one namespace, etc.)
- **API Contract & Integration Tests** (138) — the unified Problem Details contract over a real TestServer, composition-root guards (for example, every notification handler is registered exactly once), and `WebApplicationFactory` boots the real pipeline against EF Core in-memory: health and readiness probes, `401` Problem Details, business endpoints protected by the fallback policy, login → authorized profile access, refresh tokens stored as digests, the dashboard summary counters, paginated list metadata, page-size clamping, outbox rows written on a real endpoint, and `429` rate limiting on login. One end-to-end test replays every request the Angular services send, so a route or payload change on either side breaks the build

The Angular app has its own **Vitest suite of 94 tests across 21 files** (`npm test` in `Front-End/`), covering the HTTP contract of every API service, the auth interceptor and guards, and the key component behaviors (pagination, detail pages, and the auth screens).

---

## Current Status

### Implemented

- All 10 domain aggregates with rich behavior
- 77 domain events written to a transactional outbox and dispatched after commit with retry/back-off
- 29 business rules
- 36 value objects
- CQRS with 10 vertical slices
- Six deterministic-first analytics features plus a read-only fleet assistant, with optional Gemini/OpenAI-compatible narrative enrichment
- Full authentication stack (JWT + Refresh Tokens + TOTP 2FA + token blacklisting)
- Opt-in startup seeder for identity roles and the first SuperAdmin (config-driven, no default password)
- Opt-in demo business-data seeder (warehouses, inventory history, vehicles, drivers, shifts, shipments, invoices, payments and claims) that only runs on an empty database
- Email confirmation/reset links target the Angular app, with a Console delivery mode for development and demos
- Refresh tokens hashed at rest (SHA-256) and a Redis-backed distributed token blacklist
- Authenticated-by-default API surface (global fallback policy) with explicit anonymous auth/health endpoints
- Per-IP rate limiting on login/register/password-reset/2FA endpoints (`429` Problem Details)
- Configuration-driven CORS origins
- Optimistic concurrency via SQL Server `rowversion`, mapped to `409 Conflict`
- Pagination on every list endpoint with normalized bounds (default 20, max 100)
- Soft delete and best-effort audit logging
- OpenTelemetry traces/metrics, structured logging and `/health/live` + `/health/ready` probes
- A hosted `BackgroundService` draining the outbox
- 802 passing backend tests (Domain, Application, Architecture, Outbox/interceptor, API contract and end-to-end integration) plus a 94-test Angular suite
- Clean Domain layer (EF Core / ASP.NET / AutoMapper removed from Domain; enforced by architecture tests)
- All projects unified on a single target framework (net10.0), packages upgraded to remove known vulnerabilities
- Collection of known real bugs fixed (unassigned controller fields, shadowed repository context, null-dereference guards)
- Docker images for both services and a full Docker Compose stack (SQL Server + Redis + API + frontend)
- GitHub Actions CI (build, tests, migration check, Docker builds) and CD (GHCR publishing after a green run)

### Backend Core Hardening

The core modules were hardened without changing the monolith / Clean Architecture / DDD-CQRS structure:

- **Inventory & Warehouse** — aggregate/value-object invariants, tracked writes, uniqueness checks, handler error propagation, validator alignment
- **Invoice** — explicit Draft → Issued → Paid / Cancelled lifecycle, `price × quantity` line totals, Draft-only edits, async `Result` handlers and a details projection
- **Claims** — every `CheckRule` result propagated, trimmed/bounded text, currency matching, overflow guards, validated amount/document factories
- **Payments** — invoice-state gating before charging, validated payment methods, gateway failures persisted and returned as 502, tracked refunds, status-filtered history
- **Audit** — DB-safe normalisation of audit rows, best-effort persistence, and a guard against duplicate notification-handler registration
- **Cross-cutting** — no blocking `.Result` calls, `CompleteAsync` always receives the request token, read queries are no-tracking, write queries are explicitly tracked
- **Persistence** — the read (`AsNoTracking`) vs. write (tracked `GetByIdAsync`) contract is documented per repository, and dead members that bypassed the paginated queries were removed

The project is a functional development/demo system. Production readiness depends on completing the deployment and operational controls in [the production readiness checklist](docs/PRODUCTION_READINESS.md); passing automated tests alone does not make a production deployment ready.

### Roadmap and remaining work

- **Done in this increment** — Stripe Checkout initiation, signature-verified and idempotent webhooks, payment ownership/amount checks, expiry/failure handling, audit log query UI, optional-AI product explanation, and documented single-origin Angular/API deployment packaging
- **Live FleetFlow demo** — [`https://fleetflow.runasp.net`](https://fleetflow.runasp.net). Angular and the .NET API share one MonsterASP site; HTTPS redirects are enabled, `/health/ready` reports `Healthy`, and the customer login/registration journey works. The login page offers Customer, Dispatcher, Admin and Super Admin demo-role buttons. The hosted AI narrative integration is configured through Gemini. This is a public, shared demo—not a service for real customer data or live payments.
- **Before accepting live payments** — configure eligible Stripe merchant credentials on the host, verify test and live webhooks, decide refund policy, add reconciliation/alerts, and complete provider-account review
- **Before a multi-instance production launch** — outbox leasing/locking and retention, refresh-token families/multi-device revocation, distributed rate limiting, production telemetry/alerts and recovery drills
- **Keep deferred until scale requires them** — broker-backed event consumers, SignalR, a separate denormalized read database, trip optimization solver, and scheduled reporting. Current transactional outbox and SQL projections fit a single-site demo without operating extra infrastructure
- **AI decision** — deterministic, explainable analytics stay available by default; the LLM remains an optional explanation layer and never authorizes or executes fleet, claims, inventory, or payment decisions. This is intentional scope control, not a dependency required for the product to run

---

## License

MIT License
