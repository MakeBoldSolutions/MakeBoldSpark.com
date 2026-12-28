# MakeBoldSpark

**One backend:** production administration and every LLM call now belong to this backend. [Ownership, configuration, data preparation and rollback](docs/WEBSPARK-CONSOLIDATION.md). Local changes await production acceptance.

**Live Site**: [makeboldspark.com](https://makeboldspark.com)

MakeBoldSpark is a modular ASP.NET Core backend API platform that consolidates personal and portfolio APIs into a single Azure-hosted backend. It is the API home for Make Bold Solutions and Mark Hazleton projects, keeping public websites static-first while centralizing all API services.

## About

MakeBoldSpark demonstrates how to host multiple low-volume APIs in a single, cost-effective ASP.NET Core application backed by EF Core and SQLite. The platform serves as the API layer for static sites and SPAs in the [MakeBoldSpark](https://makeboldspark.com) portfolio.

> Built by [Mark Hazleton](https://markhazleton.com) — Technical Solutions Architect
> Part of the [MakeBoldSpark](https://makeboldspark.com) portfolio of technical demonstrations.

## Goals

- Host multiple small APIs in one ASP.NET Core application
- Use EF Core + SQLite as the default low-cost relational backend
- Use Cosmos DB selectively for document-oriented examples
- Support Azure Static Web Apps clients
- Provide browser-based CMS/admin capabilities
- Generate static JSON for public content websites
- Keep hosting simple, portable, and inexpensive

## Target Runtime

- .NET 11
- IIS on a Windows Azure VM, published by hand ([publish checklist](docs/PUBLISH-CHECKLIST.md))
- SQLite in a permanent folder on the VM, outside the app folder
- Azure Static Web Apps and GitHub Pages for public clients

## Route Areas

- `/api/public/*` — anonymous read-only APIs
- `/api/admin/*` — authenticated CMS/admin APIs (requires Admin role)
- `/api/publish/*` — authenticated publishing/export APIs
- `/api/integrations/*` — authenticated integration APIs
- `/api/members/<app>/*` — signed-in members of one app, such as SupportSpark ([ADR 0020](.knowledge/system/decisions/0020-supportspark-member-accounts.md))
- `/api/health` — shallow health check (anonymous)
- `/api/admin/health/deep` — deep health check (Admin only)

## Quick Start

```bash
git clone https://github.com/MakeBoldSolutions/MakeBoldSpark.com.git
cd MakeBoldSpark.com
dotnet run --project src/MakeBoldSpark.Api
```

See [architecture.md](.knowledge/system/architecture.md) for hosting and configuration details.

## Architecture

See [.knowledge/system/decisions/](.knowledge/system/decisions/) for Architecture Decision Records.

## Constitution

See [the constitution](.knowledge/governance/constitution.md) for non-negotiable project principles.
