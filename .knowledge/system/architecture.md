# MakeBoldSpark Architecture

**Source**: migrated(`.documentation/memory/constitution.md` v1.2.0) — supporting detail for [`constitution.md`](../governance/constitution.md)

## Platform Architecture

MakeBoldSpark is a consolidated backend API platform for small, low-volume personal and portfolio APIs, hosted on Azure App Service Linux B1 and consumed by Azure Static Web Apps clients.

### Hosting Model

| Component | Role |
|---|---|
| Azure App Service Linux B1 | Single backend API host (`api.markhazleton.com`) |
| Azure Static Web Apps | Public websites and static clients |
| SQLite `/home/data/makeboldspark.db` | Default persistent relational data store |
| Cosmos DB | Selective document-oriented features only |
| Blob Storage | Backups and exported artifacts |
| GitHub | Source control, deployment automation, and optional publishing target |

### Static-First Client Model

Public-facing sites default to static content and versioned generated JSON consumed by Azure Static Web Apps. Live API calls are reserved for dynamic features only. Generated static artifacts follow a versioned manifest pattern:

- `/data/manifest.json` — version pointer, short cache TTL
- `/data/{collection}.v{version}.json` — immutable, long cache TTL

### Feature Structure

New features follow the feature folder pattern:

```text
Features/{FeatureName}/
  {FeatureName}Endpoints.cs
  {FeatureName}Service.cs
  {FeatureName}Models.cs
```

Data access follows the layered pattern:

```text
Endpoint → Service → Repository → DbContext
```

`DbContext` is not injected directly into endpoint methods except for intentionally trivial read-only demos.

### Database Deployment Model

```text
/home/site/wwwroot/   — deployed app code (updated by GitHub Actions)
/home/data/           — persistent SQLite database files (never overwritten by deployment)
/home/backups/        — local backup staging area
```

First-start behavior: check for database existence, apply migrations if configured, seed only when the target table is empty.

## Technology Stack

- **Runtime**: .NET 11 ([ADR 0016](decisions/0016-dotnet-11.md))
- **Framework**: ASP.NET Core (Minimal APIs with route groups)
- **API Documentation**: OpenAPI / Swagger (development environment only)
- **Data (default)**: EF Core + SQLite
- **Data (selective)**: Azure Cosmos DB
- **Hosting**: Azure App Service Linux B1
- **Static Clients**: Azure Static Web Apps
- **CI/CD**: GitHub Actions (build/test on PR; deploy on merge to `main`)
- **Testing**: xUnit / NUnit / MSTest with test-first discipline
- **Scripts**: PowerShell (primary), Bash (cross-platform fallback)
- **Source Control**: Git / GitHub

## Development Workflow

- Features follow the DevSpark workflow: `/devspark-specify` → `/devspark-implement` → `/devspark-create-pr`
- All PRs and reviews verify compliance with `.knowledge/governance/constitution.md` before merge
- API contracts are defined and reviewed before implementation begins
- Security review is required for any changes to authentication, authorization, input handling, or data access
- Deployment artifacts must not include production `.db` files
- No unnecessary packages or dependencies are added without justification
- Documentation and ADRs are updated when architecture decisions change

## Application modules and model execution

The existing backend also hosts the WebSpark management Razor class library, Identity/PromptSpark/Trivia/JShow domains and recipe cookbook tooling. Identity uses explicitly named cookies; the API default stays JWT Bearer. Imported management requires Admin, except the legacy GET APIs and demo-site chat ([ADR 0017](decisions/0017-legacy-public-reads-and-demo-chat.md)); browser API mutations validate antiforgery. Production state and every LLM provider call belong to ApiSpark. A prompt's workload selects its model profile ([ADR 0018](decisions/0018-prompt-workloads-select-models.md)). DemoSite consumes the narrow `/api/integrations/llm/v1/chat` HTTP contract using a service key limited to the LLM integration endpoints ([ADR 0019](decisions/0019-llm-service-keys.md)); it has no provider credential or production application store. Application libraries remain non-packable; the existing NuGet suite supplies reusable functionality.

Imported SQLite stores and mutable workflows/exports live under configured persistent directories, outside deployments. Startup migration/seeding defaults are disabled. Explicit preparation validates empty stores or reviewed copies, migration history and relationships. Identity users and CMS Authors remain separate account stores. See [application module operations](../../docs/WEBSPARK-CONSOLIDATION.md) for current routes, configuration, preparation and rollback.
