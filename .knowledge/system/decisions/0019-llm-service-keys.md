# ADR 0019: Service keys for LLM integrations

## Status

Accepted (2026-12-15).

## Context

DemoSite reads one fixed credential from its settings. The only credential ApiSpark could issue for it was a JWT that
lasts at most 24 hours, so AI chat would have stopped every day until someone replaced it. Raising the JWT lifetime would
have produced a long-lived credential that can only be revoked by changing the signing key, which signs everyone out.

## Decision

- `Llm:ServiceKeys` lists callers by name, SHA-256 hash and optional expiry. ApiSpark never stores the key itself.
- Keys are 32 random bytes, created by `new-llm-service-key`. A fast hash is enough because they cannot be guessed.
- The key is sent as the bearer value, so callers need no new setting or header. The `llmkey_` prefix tells it from a JWT.
- Only the LLM policy names the service-key scheme. A key grants `llm.invoke` on `/api/integrations/llm/v1/*` and
  cannot authenticate on any other route.
- JWTs with scope `llm.invoke` and their 24-hour limit are unchanged.

A token endpoint with automatic renewal was rejected: DemoSite would still hold a long-lived secret, with more code on both sides.

## Consequences

- Removing a key's entry revokes that caller without affecting others. Two entries can overlap during rotation.
- A leaked key works until it is removed or expires. The daily model limits bound what it can spend.
- This ADR serves as the specification: it is a small change to one authorization policy with no route or contract change.
