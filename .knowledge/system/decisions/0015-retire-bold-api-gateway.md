# ADR 0015: Retire the Bold API Gateway

## Status

Accepted (2026-12-13). Supersedes ADRs 0012, 0013 and 0014.

## Context

The Bold API gateway made OpenAI and Anthropic calls for the Bold Desktop and Bold CLI clients.
DevSpark is now the only Make Bold Solutions methodology, and the `bold` and `bold-web`
repositories have been removed. A live endpoint that can spend provider credit should not outlive
its clients.

## Decision

- Remove the gateway: its `/api/integrations/bold/v1/*` and `/api/admin/bold/*` routes, the
  `BoldInstallToken` scheme and policy, provider clients, the `Bold` configuration section, the
  contract snapshot and the knowledge entity.
- Keep the `BoldInstallTokens` and `BoldRuns` tables. Migrations run on startup, so dropping them
  would delete stored records as a side effect of a deployment. The `RetireBoldGateway` migration
  changes the EF model only.
- Move `BoundedRequestBody` to ArrowSpark reactions, its only remaining user.

## Consequences

Retired routes return 404. Both tables remain unused until a separate, explicitly approved
migration drops them. The `Bold` provider keys in the hosting environment are no longer read and
should be removed there and revoked with the providers if nothing else uses them.
