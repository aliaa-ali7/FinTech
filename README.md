# FinTech Platform

A microservices-based digital banking platform built with **.NET 10 (LTS)**, **Clean Architecture**, and **Docker**.
It is a portfolio project that shows how to design and run a distributed financial system in production style:
identity, accounts, money movement and notifications as separate services that talk over asynchronous messaging.

> **Status:** Phase 0 is done: the solution skeleton, the infrastructure and the containers are in place.
> No business logic has been written yet. See the [Roadmap](#roadmap).

## Tech stack

| Concern            | Technology                                          |
| ------------------ | --------------------------------------------------- |
| Runtime            | .NET 10 (LTS), C#, ASP.NET Core Minimal APIs        |
| API docs           | OpenAPI (`Microsoft.AspNetCore.OpenApi`) + Swagger UI |
| Database           | SQL Server 2022 (one database per service)          |
| Messaging          | RabbitMQ                                            |
| Caching            | Redis                                               |
| Logging            | Seq (structured logs)                               |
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
```

Dependencies point **inward only**. The Domain knows nothing about databases, HTTP or messaging.

## Solution structure

```
FinTech.sln
├── src/
│   ├── BuildingBlocks/
│   │   └── FinTech.BuildingBlocks/          # Entity, AggregateRoot, ValueObject, DomainEvent, Result/Error
│   ├── Services/
│   │   ├── Identity/                        # FinTech.Identity.{Domain,Application,Infrastructure,API}
│   │   ├── Accounts/                        # FinTech.Accounts.{...}
│   │   ├── Transactions/                    # FinTech.Transactions.{...}
│   │   └── Notifications/                   # FinTech.Notifications.{...}
│   └── Gateway/
│       └── FinTech.Gateway/                 # API gateway (YARP later)
├── tests/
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
cp .env.example .env        # then change the passwords in .env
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

### Run locally without Docker

```bash
dotnet build
dotnet run --project src/Services/Identity/FinTech.Identity.API   # http://localhost:5001/swagger
```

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
| **1** | Shared kernel & cross-cutting concerns | CQRS with a mediator, validation pipeline, Result-to-ProblemDetails mapping, Serilog → Seq, global exception handling |
| **2** | Identity service | Registration/login, JWT access + refresh tokens, ASP.NET Core Identity, roles & policies |
| **3** | Accounts service | Account aggregate, `Money`/`Iban` value objects, EF Core + SQL Server, migrations, optimistic concurrency |
| **4** | Transactions service | Deposits, withdrawals, transfers, idempotency keys, double-entry ledger |
| **5** | Asynchronous messaging | RabbitMQ via MassTransit, integration events, transactional **Outbox/Inbox** pattern |
| **6** | Distributed workflows | Saga for cross-account transfers, compensation, retries & dead-letter queues |
| **7** | Notifications service | Event-driven email/SMS (pluggable providers), templating, delivery tracking |
| **8** | API Gateway & resilience | YARP routing, auth at the edge, rate limiting, Redis caching, Polly resilience |
| **9** | Observability & testing | OpenTelemetry tracing/metrics, unit + integration tests with Testcontainers, architecture tests |
| **10** | CI/CD & deployment | GitHub Actions (build, test, scan, push images), Kubernetes/Helm manifests, production hardening |
