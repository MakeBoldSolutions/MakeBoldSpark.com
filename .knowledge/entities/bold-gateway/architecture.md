---
type: entity-layer
layer: architecture
title: "Bold API Gateway"
source_of_truth:
  - src/MakeBoldSpark.Api/Features/Bold
  - .knowledge/system/contracts/bold-api-openapi.json
last_verified: 2026-11-15
---

# Bold API Gateway

## Behavior

- A server-side gateway that executes frontier-model calls (OpenAI and Anthropic) for Bold clients so clients never hold provider keys. The contract snapshot is `.knowledge/system/contracts/bold-api-openapi.json`.
- Routes are mounted under `/api/integrations/bold/v1` and require the `BoldInstallToken` policy, except `GET /health`, which is anonymous. Endpoints: `/health`, `/providers`, `/model-roles`, `POST /completions`, `POST /embeddings`, `GET /runs`, `GET /runs/{runId}`, `GET /usage`.
- Install tokens are issued and revoked by admins only (`POST /api/admin/bold/tokens`, `DELETE /api/admin/bold/tokens/{id}`). Tokens are stored as SHA-256 hashes and authenticated by a dedicated non-JWT bearer scheme (`InstallTokenAuthenticationHandler`).
- Routing, pricing, rate limits, cost caps, request bounds and provider-call options are configuration-driven (`Bold` section, `BoldOptions`). Model roles `router`, `planner` and `reviewer` map to a provider/model pair with per-provider fallback models. Provider secrets come from configuration, never source.
- Provider clients (`OpenAiProviderClient`, `AnthropicProviderClient`) implement `IProviderClient`. Failures surface as `BoldProviderException`, which `CompletionService` maps to the contract's 502/422 shapes. Request bodies are size-bounded before parsing.
- Each completion is recorded as a run (`RunRecordingService`) with cursor-paged listing.
