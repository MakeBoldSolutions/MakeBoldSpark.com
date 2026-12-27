# MakeBoldSpark Constitution

Migrated from the Bold backbone (originally `.documentation/memory/constitution.md` v1.2.0, ratified 2026-05-06). Supporting architecture, tech stack and decisions live in [`.knowledge/system/architecture.md`](../system/architecture.md).

## Technology

C# / .NET 11 (ASP.NET Core minimal APIs), EF Core + SQLite (Cosmos DB selectively), Eleventy static content build (Node.js LTS, build-time only), PowerShell/Bash scripting, GitHub Actions, Azure App Service + Static Web Apps.

## Core Principles

### I. API-First
Design and document APIs before implementation. All endpoints must have OpenAPI/Swagger contracts before implementation starts. API design decisions must be explicit, versioned, and backward-compatible.

### II. Test-First
Tests are written before or alongside implementation, never after. No feature is complete without passing tests. All PRs include tests; untested changes are rejected in review.

### III. Simplicity
Prefer simple, readable solutions. Complexity must be justified; reject abstractions serving only one use case. If a solution needs a long explanation, reconsider it.

### IV. Security by Default
Security is a first-class concern in every change. Input validation, authentication, authorization, and secrets management are considered at design time. Security issues are showstopper severity in review.

### V. Spec-Driven Development
All features are specified before they are planned or implemented. Workflow: `/devspark-specify` → `/devspark-plan` → `/devspark-tasks` → `/devspark-implement` → `/devspark-create-pr`. Skipping specification requires explicit documented justification.

### VI. Ownership Boundary
`.devspark/` is the installed framework payload — the only directory DevSpark installs, upgrades, or removes. `.devspark.work/`, `.knowledge/`, `.archive/` and repo content are project-owned work product, never modified by install or upgrade.

### VII. Single Backend Platform
MakeBoldSpark remains one modular ASP.NET Core application, not a collection of microservices or per-API repositories. Multiple small APIs are hosted under one backend via clearly separated route groups and feature folders. Splitting into separate services/repos requires documented justification (scale, security, release cadence, or reliability).

### VIII. Clear Authorization Boundaries
All routes fall under a defined authorization category (`/api/public/*` anonymous read-only, `/api/public/auth/*` anonymous credential verification and token issuance only, `/api/admin/*` authenticated admin only, `/api/publish/*` publisher or admin, `/api/members/<app>/*` signed-in members of that app only, `/api/members/<app>/auth/*` anonymous account requests and credential verification for that app only, `/api/integrations/*` admin or service token, `/api/health` anonymous shallow health, `/api/admin/health/deep` admin only). Public routes never expose write operations, sensitive data, or CMS-data access. Admin/publishing/backup/integration/member routes require explicit ASP.NET Core policy-based authorization. Each member app has its own policy, sessions and store; a member credential is never accepted outside its app.

### IX. Relational-First Data Strategy
EF Core + SQLite is the default persistence model for all content, CMS, and API data. Cosmos DB is used only selectively for document-oriented features or portfolio demonstrations, never as the default store. Production SQLite files reside under `/home/data/` (Azure App Service persistent storage) and are never committed to source control. Deployments update `/home/site/wwwroot` only, never `/home/data`.

### X. Zero Secrets in Source Control
Secrets, API keys, connection strings with credentials, tokens, and Cosmos keys are never committed to source control. Runtime secrets live in Azure App Service application settings and GitHub Actions secrets. Service-token access is limited to narrow, specific routes.

## Governance

This constitution is authoritative over development practices in this repository. Amendments require documentation of the change, author approval, and a migration plan for affected workflows.

**Version**: 2.1.0 | **Ratified**: 2026-05-06 | **Last Amended**: 2026-12-26

2.1.0 added the member route category to Principle VIII ([ADR 0020](../system/decisions/0020-supportspark-member-accounts.md)).
