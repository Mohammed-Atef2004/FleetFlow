# Production readiness

The repository contains a functional development/demo application. It is not a production deployment. `docker compose` is intentionally a local demo: it seeds example accounts and logistics data, logs verification/reset links to the API console, uses HTTP on localhost, and runs EF migrations at startup. Do not expose this stack to the public internet or reuse its sample `.env` values.

## Application startup safeguards

When `ASPNETCORE_ENVIRONMENT=Production`, the API fails at startup unless all these conditions are met:

- JWT signing key, issuer, audience and token lifetimes are valid (key must be at least 32 characters).
- Email delivery is configured as SMTP with a real host, sender and secret. Console/Log delivery is rejected because it prints account links to logs and does not deliver verification or password-reset emails.
- Redis is configured for shared token revocation across restarts and API instances.
- `DataProtection:KeysPath` points at durable storage shared by all API instances. Protect this key ring with restricted access and an appropriate at-rest encryption mechanism.
- `Database:AutoMigrate` is false; apply reviewed EF migrations as a controlled release step.
- Client URL and every CORS origin use HTTPS and are the actual approved public origins.
- SQL Server uses `Encrypt=True` and `TrustServerCertificate=False` with a valid server certificate.

Provide secrets through the hosting platform's secret manager. Never commit credentials, connection strings with passwords, JWT keys, SMTP passwords or production data. Use separate least-privilege service identities where supported; do not run the API as SQL `sa`.

## Before opening production traffic

- Deploy behind a TLS terminating reverse proxy/load balancer, configure trusted forwarded headers, HTTPS redirection, security headers, request/body limits and DNS.
- Provision managed SQL Server and Redis with private networking, TLS, firewall rules, monitoring, encryption at rest and tested backup/restore procedures.
- Configure SMTP credentials and verify registration, confirmation, password reset and email change end to end. Consider a transactional mail provider and delivery/bounce monitoring.
- Replace the mock payment gateway with a selected provider; implement and verify signed, idempotent webhooks and reconciliation before accepting real payments.
- Review demo seeding: keep `Seed:Enabled` and `Seed:DemoData:Enabled` off in production. Provision the initial administrator through a controlled one-time process and rotate bootstrap credentials.
- Apply migrations from a single release job, inspect generated SQL, take a backup and define a rollback plan. Do not run migrations concurrently from API replicas.
- Configure OpenTelemetry export, centralized redacted logs, alerts, readiness/liveness probes and incident ownership. Ensure tokens, passwords, confirmation links and sensitive personal data are never logged.
- Run dependency/container scans, authorization and tenant/ownership review, load testing, restore drills and a production-like smoke test. Establish retention/privacy policies and operational support procedures.
- Set production CORS origins and `ApiSettings:ClientBaseUrl`; verify frontend/API routing and all account links from outside the deployment network.

## Demo startup

For local exploration, copy `.env.example` to `.env`, replace the sample passwords, then run `docker compose up --build`. The demo uses Console email delivery; verification and reset URLs appear in API logs. This is a convenience for testers only. Stop it with `docker compose down`; persistent SQL, Redis and data-protection volumes remain unless explicitly removed.

## Release status

No production host, SMTP account, managed database/cache, TLS certificate, payment provider or secret manager is configured in this repository. Those are environment-specific dependencies, so a production release cannot be completed or honestly validated from source changes alone. The startup checks prevent several unsafe configurations from silently starting as Production.
