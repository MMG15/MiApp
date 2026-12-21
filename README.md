# MiApp — E-commerce + PaymentService (.NET 8 microservices)

[![CI](https://github.com/MMG15/MiApp/actions/workflows/ci.yml/badge.svg)](https://github.com/MMG15/MiApp/actions/workflows/ci.yml)

Two independent ASP.NET Core services, each with its own database, talking **only over HTTP**.
An order is created in the e-commerce API; confirming it calls PaymentService, and the order's state
follows the payment result — including what happens when PaymentService is down.

```
Client ──JWT──▶ E-commerce API :7100 ──HTTP + forwarded JWT──▶ PaymentService :7200
                Products · Orders · Users                       Approve / reject payments
                miapp.db (SQLite)                               payments.db (SQLite)
```

> Documentación completa en castellano: [README.es.md](README.es.md)

## Highlights

- **Clean Architecture** in both services (Domain → Application → Infrastructure → API), with business rules in
  rich domain entities and value objects (`Order`, `Payment`, `Money`, `Email`).
- **CQRS with MediatR** and pipeline behaviors for **FluentValidation** and logging.
- **JWT auth with roles** (Admin / Customer); the token is forwarded service-to-service by a `DelegatingHandler`,
  so PaymentService is never open.
- **Resilience:** typed `HttpClient` with **Polly** retries (2× with backoff) and per-attempt + total timeouts.
  If PaymentService is unreachable the order stays `Pending` and the API answers `503` — nothing is half-saved.
- **Idempotent payments:** unique index on `OrderId`, so a retried confirmation never charges twice.
- **Stock consistency:** stock is reserved when the order is created and returned if the payment is rejected.
- **EF Core** migrations applied on startup; global exception middleware maps domain errors to HTTP codes.

## Tests — 40, run on every push

| Project | What it covers |
|---|---|
| `tests/MiApp.UnitTests` (26) | Domain rules (orders, stock, money, email) and the order-confirmation use case with hand-written fakes: approved, rejected (stock returned), payment service down (nothing saved), another user's order (never charged), double payment |
| `tests/MiApp.IntegrationTests` (6) | The real API via `WebApplicationFactory`: JWT auth, roles (401/403), EF Core + SQLite migrations, full buy-and-pay flow, rejected payment, 503 when PaymentService is down |
| `PaymentService/tests/PaymentService.UnitTests` (8) | Approval rule (currency, limit), transaction IDs, invalid input |

```bash
dotnet test MiApp.sln
dotnet test PaymentService/PaymentService.sln
```

## Run it

**Docker (both services):**
```bash
docker compose up --build
```
Swagger: http://localhost:7100/swagger (e-commerce) · http://localhost:7200/swagger (payments).
Demo admin: `admin@sistema.com` / `Admin123!` (local only).

**Without Docker:** `dotnet run --project PaymentService/src/PaymentService.Api` and, in another terminal,
`dotnet run --project src/MiApp.WebApi`.

## Payment rule

| Condition | Result |
|---|---|
| Currency other than ARS | Rejected |
| Amount ≥ 100,000 ARS | Rejected |
| 0 < amount < 100,000 ARS | Approved |
| Amount ≤ 0 or missing order | 400 (not stored) |

## API

| Method | Route | Access |
|---|---|---|
| POST | `/api/auth/register` · `/api/auth/login` | Public |
| GET | `/api/products` · `/api/products/{id}` | Signed in |
| POST | `/api/products` | Admin |
| POST | `/api/orders` | Signed in |
| POST | `/api/orders/{id}/confirm` | Order owner — calls PaymentService |
| GET | `/api/orders/{id}` · `/api/orders/my` | Owner or Admin |
| GET | `/api/orders` | Admin |
| PUT | `/api/users/{id}/role` | Admin |
| POST/GET | `/api/payments/...` (PaymentService) | JWT required |

## Stack

.NET 8 · ASP.NET Core · EF Core 8 · SQLite · MediatR · FluentValidation · Polly · JWT · BCrypt · Swagger ·
xUnit · WebApplicationFactory · Docker Compose · GitHub Actions

Built as the final project of the Backend course (Software Development Technician, Universidad Católica de Cuyo, 2026),
then extended with automated tests, containers and CI.
