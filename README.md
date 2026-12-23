# FinTech Platform

A microservices-based digital banking platform built with **.NET 10 (LTS)**, **Clean Architecture**, and **Docker**.
It is a portfolio project that shows how to design and run a distributed financial system in production style:
identity, accounts, money movement and notifications as separate services that talk over asynchronous messaging.

> **Status:** Phases 0 to 4 are done: the solution skeleton, the containers, the shared cross-cutting code
> (CQRS, validation, error handling, logging), the Identity service (registration, login, JWT), the Accounts
> service (open, view, close and freeze accounts) and the Transactions service (deposit, withdraw, transfer) are in
> place. See the [Roadmap](#roadmap).

## Tech stack

| Concern            | Technology                                          |
| ------------------ | --------------------------------------------------- |
| Runtime            | .NET 10 (LTS), C#, ASP.NET Core Minimal APIs        |
| API docs           | OpenAPI (`Microsoft.AspNetCore.OpenApi`) + Swagger UI |
| Database           | SQL Server 2022 (one database per service)          |
| Messaging          | RabbitMQ                                            |
| Caching            | Redis                                               |
| Authentication     | ASP.NET Core Identity, JWT access tokens, rotating refresh tokens |
| CQRS               | In-house dispatcher (no MediatR)                    |
| Validation         | FluentValidation                                    |
| Logging            | Serilog + Seq (structured logs)                     |
| API Gateway        | ASP.NET Core + YARP (added in a later phase)        |
| Containers         | Docker, Docker Compose                              |
| Testing            | xUnit v3                                            |

## Architecture

```mermaid
flowchart LR
    client([Client / SPA / Mobile])

    subgraph edge[Edge]
        gw[API Gateway<br/>YARP]
    end

    subgraph services[Microservices]
        id[Identity API]
        acc[Accounts API]
        trx[Transactions API]
        notif[Notifications API]
    end

    subgraph data[Data stores]
        idDb[(Identity DB)]
        accDb[(Accounts DB)]
        trxDb[(Transactions DB)]
        notifDb[(Notifications DB)]
        redis[(Redis cache)]
    end

    mq{{RabbitMQ<br/>event bus}}
    seq[[Seq<br/>centralized logs]]

    client --> gw
    gw --> id & acc & trx & notif

    id --> idDb
    acc --> accDb
    trx --> trxDb
    notif --> notifDb
    acc & trx --> redis

    acc -- integration events --> mq
    trx -- integration events --> mq
    mq -- consumes --> notif
    mq -- consumes --> acc

    services -. logs .-> seq
```

### Inside each service (Clean Architecture)

```mermaid
flowchart TB
    api[API<br/>endpoints, DI composition root] --> app[Application<br/>use cases, ports]
    api --> infra[Infrastructure<br/>EF Core, messaging, external services]
    infra --> app
    app --> domain[Domain<br/>entities, aggregates, value objects, domain events]
    domain --> bb[FinTech.BuildingBlocks<br/>shared abstractions, Result type]
    app --> bbApp[FinTech.BuildingBlocks.Application<br/>CQRS dispatcher, behaviors]
    api --> bbWeb[FinTech.BuildingBlocks.Web<br/>errors, correlation id, logging]
    bbApp --> bb
    bbWeb --> bb
```

Dependencies point **inward only**. The Domain knows nothing about databases, HTTP or messaging.

### Cross-cutting concerns

Every command or query takes the same path, so handlers contain only the use case:

```mermaid
flowchart LR
    ep[Endpoint] --> d[Dispatcher] --> l[LoggingBehavior] --> v[ValidationBehavior] --> h[Handler]
    h -- Result --> ep
    ep -- ToHttpResult --> r([200 / ProblemDetails])
```

| Concern | How it works |
| ------- | ------------ |
| **CQRS** | `ICommand`, `ICommand<T>` and `IQuery<T>` each have one handler, found by assembly scanning (`AddCqrs`). Handlers return `Result` / `Result<T>`. |
| **Validation** | FluentValidation validators run before the handler. A failure returns a `Validation` error; nothing is thrown. |
| **Expected errors** | `result.ToHttpResult()` maps `ErrorType` to 400, 401, 403, 404, 409, 500 or 503 as [ProblemDetails](https://www.rfc-editor.org/rfc/rfc9457) with an `errorCode`. |
| **Unexpected errors** | A global `IExceptionHandler` logs the exception and returns a ProblemDetails 500. Exception details are included in Development only. |
| **Correlation ID** | `X-Correlation-ID` is reused or created per request, added to every log entry and ProblemDetails, forwarded on calls to other services, and returned in the response. |
| **Logging** | Serilog writes to the console and Seq (`Seq:ServerUrl`), enriched with `ServiceName`, `Environment` and `CorrelationId`. |

All hosts get the web concerns through two calls: `builder.AddServiceDefaults()` and `app.UseServiceDefaults()`.
To follow one request in Seq, filter by `CorrelationId = '<value of the X-Correlation-ID response header>'`.

### Authentication

Login returns two tokens: a short-lived **access token** (JWT, 15 minutes) that is sent with every request, and a
**refresh token** (random string, 7 days) that is only used to get new tokens. A refresh token works **once**.

```mermaid
sequenceDiagram
    actor C as Client
    participant I as Identity API
    participant DB as Identity DB

    C->>I: POST /api/auth/login (email, password)
    I->>DB: check password hash, count failures
    I->>DB: store SHA-256 of refresh token R1 (new family)
    I-->>C: access token + R1

    C->>I: GET /api/auth/me (Bearer access token)
    Note over I: signature, issuer, audience and expiry<br/>are checked without a session lookup
    I-->>C: 200 profile

    C->>I: POST /api/auth/refresh (R1)
    I->>DB: revoke R1, store hash of R2 (same family)
    I-->>C: new access token + R2

    rect rgba(255, 0, 0, 0.1)
    Note over C,DB: R1 is used a second time: it was probably stolen
    C->>I: POST /api/auth/refresh (R1)
    I->>DB: revoke the whole family (R2 too)
    I-->>C: 401, log in again
    end
```

- **Passwords**: at least 8 characters with upper case, lower case, digit and symbol. Five failures lock the
  account for 15 minutes.
- **Login errors** are identical for unknown email, wrong password and locked account.
- **Roles** are `Customer` (every new user) and `Admin`. Policies live in `AuthorizationPolicies`
  (`FinTech.BuildingBlocks.Web`).
- **Other services** validate the same tokens by calling `builder.AddJwtAuthentication()` and
  `app.UseJwtAuthentication()`.
- **Migrations** run on startup in Development only. To add one:
  `dotnet tool restore`, then
  `dotnet ef migrations add <Name> --project src/Services/Identity/FinTech.Identity.Infrastructure --startup-project src/Services/Identity/FinTech.Identity.Infrastructure -o Persistence/Migrations`

### Accounts

The `Account` aggregate holds all rules of an account. Nothing outside can change its state directly.

```mermaid
classDiagram
    class Account {
        <<aggregate root>>
        +Guid Id
        +Guid OwnerId
        +Iban Iban
        +Money Balance
        +AccountStatus Status
        +DateTime CreatedAtUtc
        +Open(ownerId, currency, ownersAccounts, nowUtc)$ Result~Account~
        +Credit(Money) Result
        +Debit(Money) Result
        +Freeze() Result
        +Unfreeze() Result
        +Close() Result
    }
    class Money {
        <<value object>>
        +decimal Amount
        +Currency Currency
        +Add(Money) Result~Money~
        +Subtract(Money) Result~Money~
    }
    class Currency {
        <<value object>>
        +string Code
        EGP, USD, EUR
    }
    class Iban {
        <<value object>>
        +string Value
        +Generate()$ Iban
        +Create(string)$ Result~Iban~
    }
    class AccountStatus {
        <<enumeration>>
        Active
        Frozen
        Closed
    }
    class DomainEvent {
        <<event>>
        AccountOpened
        AccountCredited
        AccountDebited
        AccountFrozen
        AccountClosed
    }
    Account *-- Money
    Account *-- Iban
    Account --> AccountStatus
    Account ..> DomainEvent : raises
    Money *-- Currency
```

Rules of the aggregate:

- A debit cannot exceed the balance, and the currency must match.
- A frozen or closed account cannot be credited, debited or closed.
- Only an account with a zero balance can be closed, and closing is final.
- A user has at most one open account per currency. A frozen account counts as open.

| Endpoint | Who | Result |
| -------- | --- | ------ |
| `POST /api/accounts` | signed-in user | 201, or 409 if there is already an open account in this currency |
| `GET /api/accounts` | signed-in user | own accounts |
| `GET /api/accounts/{id}` | owner | 200, or 404 (also for someone else's account) |
| `POST /api/accounts/{id}/close` | owner | 204, 404 or 409 |
| `POST /api/accounts/{id}/freeze`, `/unfreeze` | admin | 204, 403, 404 or 409 |

Customers have no endpoint to change a balance here: that only happens through the [Transactions](#transactions) service.

Example: opening an account.

```mermaid
sequenceDiagram
    actor C as Client
    participant API as Accounts API
    participant H as OpenAccountHandler
    participant A as Account (Domain)
    participant DB as Accounts DB

    C->>API: POST /api/accounts {"currency":"EGP"} + Bearer token
    Note over API: validate token, user id = "sub" claim
    API->>H: OpenAccountCommand(ownerId, "EGP")
    H->>DB: load the owner's accounts
    H->>A: Account.Open(...)
    alt already has an open EGP account
        A-->>H: Conflict error
        H-->>API: failed Result
        API-->>C: 409 ProblemDetails
    else
        A-->>H: new account + AccountOpened event
        H->>DB: save (unique index stops simultaneous duplicates)
        API-->>C: 201 Created
    end
```

With curl (`TOKEN` is the `accessToken` from login, see [below](#try-the-login-flow-in-swagger)):

```bash
curl -X POST http://localhost:5002/api/accounts -H "Authorization: Bearer $TOKEN" \
     -H "Content-Type: application/json" -d '{"currency":"EGP"}'
curl http://localhost:5002/api/accounts -H "Authorization: Bearer $TOKEN"
```

There is no endpoint that creates admins. In development, add the role in the database and log in again:

```sql
USE FinTech_Identity;
INSERT INTO AspNetUserRoles (UserId, RoleId)
SELECT u.Id, r.Id FROM AspNetUsers u CROSS JOIN AspNetRoles r
WHERE u.Email = 'you@example.com' AND r.Name = 'Admin';
```

### Transactions

Deposits, withdrawals and transfers. This service records **what happened and why**; the Accounts service stays the
only owner of balances.

| Endpoint | Body | Result |
| -------- | ---- | ------ |
| `POST /api/transactions/deposit` | `accountId`, `amount` | 201 completed, 202 pending, 409 failed |
| `POST /api/transactions/withdraw` | `accountId`, `amount` | same |
| `POST /api/transactions/transfer` | `sourceAccountId`, `destinationIban`, `amount` | same |
| `GET /api/transactions?accountId=&page=1&pageSize=20` | | my transactions, newest first |
| `GET /api/transactions/{id}` | | 200, or 404 |

All endpoints need a token, and all POST endpoints need an `Idempotency-Key` header. An account that belongs to
someone else returns 404, like one that does not exist. The recipient of a transfer sees it once it is completed.

A transfer:

```mermaid
sequenceDiagram
    actor C as Client
    participant T as Transactions API
    participant TDB as Transactions DB
    participant A as Accounts API
    participant ADB as Accounts DB

    C->>T: POST /transfer + Bearer token + Idempotency-Key
    T->>TDB: key already used?
    alt same key, same body
        T-->>C: the original response, nothing runs again
    else same key, different body
        T-->>C: 409
    else new key
        T->>A: look up both accounts (internal API key)
        A-->>T: owner and currency
        Note over T: source is mine? same currency?<br/>different accounts? within the daily limit?
        T->>TDB: save as Pending
        T->>A: POST /internal/accounts/transfer (OperationId = transaction id)
        rect rgba(0, 128, 255, 0.1)
        Note over A,ADB: one database transaction
        A->>ADB: debit source, credit destination, store OperationId
        end
        alt done
            A-->>T: 204
            T->>TDB: Completed + two ledger entries
            T-->>C: 201
        else refused (e.g. balance too low)
            A-->>T: 409
            T->>TDB: Failed + reason
            T-->>C: 409
        else timeout or server error
            Note over T: outcome unknown: stays Pending, warning in the log
            T-->>C: 202
        end
    end
```

**Idempotency.** A client that gets no answer cannot know whether its request worked, so it must be able to send it
again without moving money twice. Two layers make that safe:

| Between | Key | Stored in | Repeated request |
| ------- | --- | --------- | ---------------- |
| Client → Transactions | `Idempotency-Key` header, unique per user | `Transactions` (unique index), with a SHA-256 hash of the request | same body: original outcome; different body: 409 |
| Transactions → Accounts | `OperationId` (the transaction id) | `ProcessedOperations`, saved together with the new balance | original result, balance unchanged |

A request that is refused before a transaction exists (validation, unknown account, daily limit) is not stored, so
the same key can be used again after correcting it.

**Double-entry ledger.** Every completed transaction writes two `LedgerEntries` that sum to zero. Deposits come from,
and withdrawals go to, a fixed "external cash" account. Pending and failed transactions have no entries.

**Daily limit.** Withdrawals and transfers out of one account are limited per UTC day: 50,000 EGP, 1,000 USD or
900 EUR (`DailyLimits:OutgoingPerAccount`). Pending transactions count, failed ones do not. A lock per account in SQL
Server stops simultaneous requests from passing the check together.

**Internal endpoints.** `/internal/accounts/*` in the Accounts API is only for other services: it needs the
`X-Internal-Api-Key` header (`INTERNAL_API_KEY` in `.env`), does not accept user tokens, is hidden from Swagger and
must never be routed by the gateway.

**Known limit.** Nothing resolves Pending transactions yet. That comes with the saga in Phase 7; until then the
`OperationId` makes it safe to send the operation again.

```bash
curl -X POST http://localhost:5003/api/transactions/deposit -H "Authorization: Bearer $TOKEN" \
     -H "Idempotency-Key: $(uuidgen)" -H "Content-Type: application/json" \
     -d '{"accountId":"<ACCOUNT_ID>","amount":1000}'
```

## Solution structure

```
FinTech.sln
├── src/
│   ├── BuildingBlocks/
│   │   ├── FinTech.BuildingBlocks/             # Entity, AggregateRoot, ValueObject, Money, Result/Error
│   │   ├── FinTech.BuildingBlocks.Application/ # CQRS abstractions, dispatcher, pipeline behaviors
│   │   └── FinTech.BuildingBlocks.Web/         # ProblemDetails, exception handler, correlation id, Serilog
│   ├── Services/
│   │   ├── Identity/                        # FinTech.Identity.{Domain,Application,Infrastructure,API}
│   │   ├── Accounts/                        # FinTech.Accounts.{...}
│   │   ├── Transactions/                    # FinTech.Transactions.{...}
│   │   └── Notifications/                   # FinTech.Notifications.{...}
│   └── Gateway/
│       └── FinTech.Gateway/                 # API gateway (YARP later)
├── tests/
│   ├── FinTech.BuildingBlocks.Tests/        # dispatcher, validation, error mapping, middleware
│   └── FinTech.{Service}.Tests/             # one xUnit project per service
├── Directory.Build.props                    # shared compiler settings
├── Directory.Packages.props                 # central NuGet package versions
├── docker-compose.yml
└── .env.example
```

## Getting started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (or Docker Engine with the Compose plugin)

### Run everything with Docker

```bash
cp .env.example .env        # then change the passwords in .env and set the two keys below
openssl rand -base64 48     # prints a random value; run it once for JWT_SIGNING_KEY
openssl rand -base64 48     # and once more for INTERNAL_API_KEY
docker compose up -d --build
docker compose ps           # wait until every container shows "healthy"
```

| Service             | URL                                   |
| ------------------- | ------------------------------------- |
| Gateway             | http://localhost:5000/health          |
| Identity API        | http://localhost:5001/swagger         |
| Accounts API        | http://localhost:5002/swagger         |
| Transactions API    | http://localhost:5003/swagger         |
| Notifications API   | http://localhost:5004/swagger         |
| RabbitMQ UI         | http://localhost:15672 (user/password from `.env`) |
| Seq UI              | http://localhost:8081 (`admin` / `SEQ_ADMIN_PASSWORD`) |
| SQL Server          | `localhost,1434` (`sa` / `MSSQL_SA_PASSWORD`) |
| Redis               | `localhost:6379` (password `REDIS_PASSWORD`) |

Every API exposes `GET /health`. Docker Compose uses it for container health checks.

Stop the stack with `docker compose down` (add `-v` to also delete the data volumes).

### Try the login flow in Swagger

1. Open http://localhost:5001/swagger.
2. `POST /api/auth/register` with an email, a password such as `Passw0rd!`, a first name and a last name.
3. `POST /api/auth/login` with the same email and password. Copy the `accessToken` from the response.
4. Click **Authorize**, paste the token (without the word `Bearer`) and confirm.
5. `GET /api/auth/me` now returns your profile. Without the token it returns 401.
6. `POST /api/auth/refresh` with the `refreshToken`. Send the same one again: it returns 401, and the session is over.

### Run locally without Docker

```bash
dotnet build
dotnet test
```

The Identity API needs a database and a signing key. Start SQL Server with `docker compose up -d sqlserver`, stop the
`identity-api` container if it is running (same port), and keep the secrets outside the repository:

```bash
cd src/Services/Identity/FinTech.Identity.API
dotnet user-secrets set "ConnectionStrings:Database" "Server=localhost,1434;Database=FinTech_Identity;User Id=sa;Password=<MSSQL_SA_PASSWORD>;TrustServerCertificate=True"
dotnet user-secrets set "Jwt:SigningKey" "<JWT_SIGNING_KEY>"
dotnet run   # http://localhost:5001/swagger
```

The Accounts and Transactions APIs work the same way with their own database name (`FinTech_Accounts`,
`FinTech_Transactions`). Both also need `InternalApi:ApiKey` with the same value.

## Engineering conventions

- **Nullable reference types**, **implicit usings** and **warnings as errors** apply to every project
  (set in `Directory.Build.props`).
- **Central Package Management**: every NuGet version lives in `Directory.Packages.props`.
- **Code style** is set in `.editorconfig` and enforced at build time.
- **Secrets** come from `.env`, which is git-ignored. Never hard-code them.

## Roadmap

| Phase | Focus | Highlights |
| ----- | ----- | ---------- |
| **0** | Project setup ✅ | Solution layout, Clean Architecture skeleton, Docker Compose infrastructure, health checks |
| **1** | Shared kernel & cross-cutting concerns ✅ | CQRS with an in-house dispatcher, validation pipeline, Result-to-ProblemDetails mapping, Serilog → Seq, global exception handling |
| **2** | Identity service ✅ | Registration/login, JWT access + refresh tokens, ASP.NET Core Identity, roles & policies |
| **3** | Accounts service ✅ | Account aggregate, `Money`/`Iban` value objects, EF Core + SQL Server, migrations, optimistic concurrency |
| **4** | Transactions service ✅ | Deposits, withdrawals, transfers, idempotency keys, double-entry ledger |
| **5** | Angular frontend (v1) | Angular (latest), login/register with JWT + refresh token handling (HTTP interceptor), dashboard with accounts and balances, deposit/withdraw/transfer screens, transaction history. Calls the backend through the API Gateway (basic YARP routing and CORS added here). The frontend grows with each later phase |
| **6** | Asynchronous messaging | RabbitMQ via MassTransit, integration events, transactional **Outbox/Inbox** pattern |
| **7** | Distributed workflows | Saga for cross-account transfers, compensation, retries & dead-letter queues |
| **8** | Notifications service | Event-driven email/SMS (pluggable providers), templating, delivery tracking |
| **9** | API Gateway & resilience | Auth at the edge, rate limiting, Redis caching, Polly resilience |
| **10** | Observability & testing | OpenTelemetry tracing/metrics, unit + integration tests with Testcontainers, architecture tests |
| **11** | CI/CD & deployment | GitHub Actions (build, test, scan, push images), Kubernetes/Helm manifests, production hardening |
