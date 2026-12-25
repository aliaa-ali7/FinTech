# FinTech Platform

A microservices-based digital banking platform built with **.NET 10 (LTS)**, **Clean Architecture**, and **Docker**.
It is a portfolio project that shows how to design and run a distributed financial system in production style:
identity, accounts, money movement and notifications as separate services that talk over asynchronous messaging.

> **Status:** Phases 0 to 5 are done: the solution skeleton, the containers, the shared cross-cutting code
> (CQRS, validation, error handling, logging), the Identity service (registration, login, JWT), the Accounts
> service (open, view, close and freeze accounts), the Transactions service (deposit, withdraw, transfer), the API
> gateway and the Angular web app are in place. See the [Roadmap](#roadmap).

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
| API Gateway        | ASP.NET Core + YARP                                 |
| Frontend           | Angular 22 (standalone components, signals), Angular Material, nginx |
| Containers         | Docker, Docker Compose                              |
| Testing            | xUnit v3 (backend), Vitest (frontend)               |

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

The access token is in the response body. The refresh token is **only** in a cookie, never in the body:

| Cookie `fintech_refresh` | Why |
| ------------------------ | --- |
| `HttpOnly` | page scripts cannot read it, so an XSS bug cannot steal it |
| `Secure` | only sent over HTTPS (browsers treat `http://localhost` as secure) |
| `SameSite=Strict` | other sites cannot make the browser send it (CSRF) |
| `Path=/api/auth` | not sent with any other API call |
| `Expires` | the refresh token's expiry, so it survives a browser restart |

Login and refresh set it, refresh reads it (a token in the body is ignored), and logout and every failed refresh
delete it.

```mermaid
sequenceDiagram
    actor C as Browser
    participant I as Identity API
    participant DB as Identity DB

    C->>I: POST /api/auth/login (email, password)
    I->>DB: check password hash, count failures
    I->>DB: store SHA-256 of refresh token R1 (new family)
    I-->>C: access token in the body, Set-Cookie R1

    C->>I: GET /api/auth/me (Bearer access token)
    Note over I: signature, issuer, audience and expiry<br/>are checked without a session lookup
    I-->>C: 200 profile

    C->>I: POST /api/auth/refresh (cookie R1, sent by the browser)
    I->>DB: revoke R1, store hash of R2 (same family)
    I-->>C: new access token, Set-Cookie R2

    rect rgba(255, 0, 0, 0.1)
    Note over C,DB: R1 is used a second time: it was probably stolen
    C->>I: POST /api/auth/refresh (cookie R1)
    I->>DB: revoke the whole family (R2 too)
    I-->>C: 401, cookie deleted, log in again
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
| `GET /api/transactions?accountId=&type=&status=&from=&to=&search=&page=1&pageSize=20` | | my transactions, newest first; every filter is optional |
| `GET /api/transactions/summary?from=&to=` | | completed money in and out per day and currency (default: the last 30 days, at most 366) |
| `GET /api/transactions/{id}` | | 200, or 404 |

History filters: `type` (Deposit, Withdrawal, Transfer), `status` (Pending, Completed, Failed), `from`/`to` as
`YYYY-MM-DD` (UTC days, both included), and `search`: a reference (at least 6 characters of the ID, with or without
`#`) or an exact amount (`30.00`). The summary is two grouped SQL queries (my own transactions, and transfers
received from others), so the database does the adding; the response also has the totals per currency.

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
is not routed by the gateway.

**Row locks.** An internal money operation locks its account rows (`UPDLOCK`, in a fixed id order, so two opposite
transfers cannot deadlock) for the whole database transaction. Under load this makes requests on a busy account wait
in line instead of failing optimistic-concurrency retries. If the daily-limit lock cannot be taken within 5 seconds,
the API answers 503 `Transaction.AccountBusy` ("try again").

**Known limit.** Nothing resolves Pending transactions yet. That comes with the saga in Phase 7; until then the
`OperationId` makes it safe to send the operation again.

```bash
curl -X POST http://localhost:5003/api/transactions/deposit -H "Authorization: Bearer $TOKEN" \
     -H "Idempotency-Key: $(uuidgen)" -H "Content-Type: application/json" \
     -d '{"accountId":"<ACCOUNT_ID>","amount":1000}'
```

### API Gateway

The gateway (`src/Gateway`, YARP) is the single public entry point for the web app. Routes live in the
`ReverseProxy` section of `appsettings.json`; Docker Compose points the clusters at the containers.

| Path | Service |
| ---- | ------- |
| `/api/auth/**` | Identity |
| `/api/accounts/**` | Accounts |
| `/api/transactions/**` | Transactions |
| anything else, including `/internal/**` and the services' Swagger | 404 (no route) |

It keeps the service defaults: it reuses or creates the `X-Correlation-ID`, forwards it to the service, and logs the
request to Seq. The path is passed on unchanged, so the refresh cookie's `Path=/api/auth` matches at every hop.

### Frontend

`frontend/fintech-web` is an Angular 22 app: standalone components, signals, the `@if`/`@for` control flow, every
page lazy-loaded, strict TypeScript and strict templates, Angular Material with a custom theme and no external
fonts or CDNs. Pages: login and register, a dashboard (total balance hero, bank cards, quick actions, money in vs
out chart, accounts by currency, recent activity), accounts, account details, open account, deposit / withdraw, a
four-step transfer (account → details → review → receipt), history with search and filters grouped by day, and
settings.

| UI concern | How it works |
| ---------- | ------------ |
| **Design tokens** | `src/styles/_tokens.scss`: CSS variables for colours, gradients, spacing, radius, shadows, type and motion. Components use only tokens; Material's `--mat-sys-*` tokens are mapped onto them, so Material and custom parts look like one system. |
| **Dark mode** | Every colour is `light-dark(light, dark)`. By default `color-scheme: light dark` follows the device; choosing Light or Dark adds a class on `<html>` that fixes `color-scheme`. Saved per user. |
| **Arabic and RTL** | A small runtime `I18n` service (signals) with typed keys: a missing Arabic text is a compile error. `<html dir>` switches, CSS uses logical properties (`margin-inline-start`, `inset-inline`), and money, numbers and dates go through `Intl` with `en-US` or `ar-EG`. IBANs and references stay left to right. |
| **Loading and empty states** | Skeletons with the same shape as the content, and empty states with an illustration and the next action. |
| **Charts** | Hand-written SVG (no chart library): mirrored bars for money in/out with a keyboard tooltip and a screen-reader table, and a donut. |
| **Preferences** | Theme, language, hidden balances and the collapsed menu are kept in `localStorage` per user. Tokens are never stored there. |

```mermaid
sequenceDiagram
    actor U as User
    participant W as Angular app
    participant G as nginx / dev proxy → Gateway
    participant I as Identity API

    U->>W: opens or reloads the app
    W->>G: POST /api/auth/refresh (cookie, if any)
    alt valid cookie
        G-->>W: access token (kept in a signal, memory only)
    else no cookie or expired
        G-->>W: 401, show the login page
    end

    U->>W: three pages call the API at once, token expired
    W->>G: 3 requests with Bearer token
    G-->>W: 401, 401, 401
    W->>G: ONE POST /api/auth/refresh (the others wait for it)
    G->>I: rotate the refresh token
    I-->>W: new access token, Set-Cookie
    W->>G: the 3 requests again, new token
    Note over W: if the refresh fails: forget the token, go to login
```

| Concern | How it works |
| ------- | ------------ |
| **Tokens** | The access token is only in memory (`AuthService`, a signal). Nothing goes to `localStorage` or `sessionStorage`. The refresh token is the HttpOnly cookie, which scripts cannot read. |
| **Silent refresh** | An app initializer calls refresh before the first navigation, so a reload keeps the user logged in. |
| **Interceptor** | Adds the Bearer token to `/api/*`. On 401 it runs one shared refresh, then repeats the request once. A request that was sent with an older token just uses the newer one. Auth endpoints are never retried. |
| **Several tabs** | Tabs share the cookie. The [Web Locks API](https://developer.mozilla.org/docs/Web/API/Web_Locks_API) makes them refresh one after the other, so no tab sends an already used refresh token (which would end the session as token reuse). |
| **Idempotency** | A money form creates an `Idempotency-Key` (`crypto.randomUUID()`) per submit. If the outcome is unknown (no connection, timeout, 5xx) and the user sends the same details again, the same key is reused, so the money moves at most once. After a final answer (2xx or 4xx) the next submit gets a new key. The button is disabled while a request runs. |
| **Errors** | `toFriendlyError` turns ProblemDetails into a message by `errorCode` (falling back to the status) and shows the `correlationId`, which the user can copy for support. |
| **Money** | Amounts are formatted with `Intl.NumberFormat` and the currency. The browser never calculates balances. |
| **Same origin** | The browser only talks to its own origin: `ng serve` proxies `/api` to the gateway (`proxy.conf.json`), and in Docker nginx does. So no CORS is needed and the `SameSite=Strict` cookie is sent. |
| **nginx** | Serves the built app (SPA fallback to `index.html`, hashed files cached for a year), proxies `/api/` to the gateway, and sets a strict Content-Security-Policy and other security headers. It runs as a non-root user. |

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
│       └── FinTech.Gateway/                 # API gateway (YARP routes in appsettings.json)
├── frontend/
│   └── fintech-web/                         # Angular app, Dockerfile (node → nginx), nginx.conf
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
- [Node.js](https://nodejs.org) 22.22+, 24.15+ or 26+ (only to run the frontend outside Docker)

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
| **Web app**         | **http://localhost:4200**             |
| Gateway             | http://localhost:5000 (`/api/...`, `/health`) |
| Identity API        | http://localhost:5001/swagger         |
| Accounts API        | http://localhost:5002/swagger         |
| Transactions API    | http://localhost:5003/swagger         |
| Notifications API   | http://localhost:5004/swagger         |
| RabbitMQ UI         | http://localhost:15672 (user/password from `.env`) |
| Seq UI              | http://localhost:8081 (`admin` / `SEQ_ADMIN_PASSWORD`) |
| SQL Server          | `localhost,1434` (`sa` / `MSSQL_SA_PASSWORD`) |
| Redis               | `localhost:6379` (password `REDIS_PASSWORD`) |

Every API exposes `GET /health` (the web container `/healthz`). Docker Compose uses it for container health checks.

The Dockerfiles use BuildKit cache mounts for NuGet and npm packages, so packages are downloaded once and reused by
later builds. The mounts use `sharing=locked`: images that build in parallel take turns, because two restores writing
the same package into one cache at the same time can break each other. If a build ever fails with missing packages after `docker builder prune`, run
`docker compose build --no-cache` once.

Stop the stack with `docker compose down` (add `-v` to also delete the data volumes).

### Try the login flow in Swagger

1. Open http://localhost:5001/swagger.
2. `POST /api/auth/register` with an email, a password such as `Passw0rd!`, a first name and a last name.
3. `POST /api/auth/login` with the same email and password. Copy the `accessToken` from the response. The browser
   stores the refresh token cookie.
4. Click **Authorize**, paste the token (without the word `Bearer`) and confirm.
5. `GET /api/auth/me` now returns your profile. Without the token it returns 401.
6. `POST /api/auth/refresh` (no body: the browser sends the cookie) returns a new access token and a new cookie.
7. `POST /api/auth/logout` ends the session and deletes the cookie; refresh then returns 401.

### Run the frontend

With Docker the app is the `web` container: http://localhost:4200 (nginx serves the app and proxies `/api` to the
gateway).

For development with live reload, run the backend in Docker without the `web` container (it uses the same port), then
start the Angular dev server. It proxies `/api` to the gateway at http://localhost:5000 (`proxy.conf.json`):

```bash
docker compose up -d --build          # then: docker compose stop web
cd frontend/fintech-web
npm ci
npm start                             # http://localhost:4200
npm test -- --watch=false             # unit tests (Vitest)
npm run build                         # production build in dist/
```

Open the app as `http://localhost:4200`. The refresh cookie is `Secure`, and browsers only accept that over plain
HTTP for `localhost`, so from another address (a LAN IP) the session would not survive a reload unless HTTPS is used.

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
| **5** | Angular frontend (v1) ✅ | Angular 22 + Material, login/register, access token in memory + HttpOnly refresh cookie, single-refresh HTTP interceptor, silent refresh on reload, dashboard, account history, deposit/withdraw/transfer with Idempotency-Key and confirmation. YARP gateway routing; nginx and the dev proxy keep one origin (no CORS). The frontend grows with each later phase |
| **5.1** | Frontend UI v2 ✅ | Design tokens, collapsible sidebar and mobile bottom nav, dark mode (system default), Arabic with full RTL, dashboard charts, step-based transfer with receipt, history filters and search, skeletons and toasts. `GET /api/transactions/summary` and server-side history filters |
| **6** | Asynchronous messaging | RabbitMQ via MassTransit, integration events, transactional **Outbox/Inbox** pattern |
| **7** | Distributed workflows | Saga for cross-account transfers, compensation, retries & dead-letter queues |
| **8** | Notifications service | Event-driven email/SMS (pluggable providers), templating, delivery tracking |
| **9** | API Gateway & resilience | Auth at the edge, rate limiting, Redis caching, Polly resilience |
| **10** | Observability & testing | OpenTelemetry tracing/metrics, unit + integration tests with Testcontainers, architecture tests |
| **11** | CI/CD & deployment | GitHub Actions (build, test, scan, push images), Kubernetes/Helm manifests, production hardening |
