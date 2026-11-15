---
type: entity-layer
layer: architecture
title: "ArrowSpark Reactions"
source_of_truth:
  - src/MakeBoldSpark.Api/Features/ArrowSparkReactions
last_verified: 2026-11-15
---

# ArrowSpark Reactions

## Behavior

- One anonymous, write-only route: `POST /api/public/arrowspark/reactions`. There is no read path.
- CORS allows only `https://arrow.makeboldspark.com` plus explicitly configured development origins, and only `POST` with `Content-Type`. Wildcards or paths in configured origins fail startup.
- Per-IP fixed-window rate limit of `RateLimitPerMinute` requests per minute (default 10), held only in limiter memory.
- Content type must be `application/json` (utf-8) or the response is 415. The body is size-limited before parsing (413). The validator rejects invalid payloads with a 400 problem naming the property.
- Storage is insert-only: one `<guid>.json` per reaction in `ArrowSparkReactions:StoragePath`, written to a temp name and renamed. Only the received time, truncated to the minute, is stored. A missing directory is a 5xx, never a silent drop. 202 is returned only after the rename. At `MaxFiles` (default 10,000) the endpoint returns 503.
- The `Disabled` option makes the endpoint return 410 and store nothing.
- Every response sets `Cache-Control: no-store` and `X-Content-Type-Options: nosniff`; failures log only the exception type and trace id.
