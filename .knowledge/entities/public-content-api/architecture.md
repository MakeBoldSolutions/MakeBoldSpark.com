---
type: entity-layer
layer: architecture
title: "Public Content API"
source_of_truth:
  - src/MakeBoldSpark.Api/Features/PublicContent
  - src/MakeBoldSpark.Api/Features/MakeBoldSpark
  - src/MakeBoldSpark.Api/Features/Health
last_verified: 2026-11-15
---

# Public Content API

## Behavior

- Anonymous, read-only content: `GET /api/public/content/articles`, `/content/articles/{slug}` and `/content/tags`, plus the site read API under `/api/public/makeboldspark`.
- Admin management of the same data is under `/api/admin/makeboldspark` and requires `AdminOnly`.
- Health: `GET /api/health` is anonymous and shallow; `GET /api/admin/health/deep` checks the databases and requires `AdminOnly`.
- Contract: `.knowledge/system/contracts/makeboldspark.yaml`.
