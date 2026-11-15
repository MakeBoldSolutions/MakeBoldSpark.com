---
type: entity-layer
layer: architecture
title: "Family Memories"
source_of_truth:
  - src/MakeBoldSpark.Api/Features/FamilyMemories
  - .knowledge/system/family-memories-api.md
last_verified: 2026-11-15
---

# Family Memories

## Behavior

- Public readers get only published memories from `GET /api/public/family-memories` (anonymous, with a dedicated CORS policy). There is no public submission endpoint.
- Editors manage memories through the admin routes under `/api/admin/makeboldspark/family-memories` (list, get, create, update, delete), all requiring `AdminOnly`. The CMS exposes them at `/cms/family-memories`.
- Integration guidance is in `.knowledge/system/family-memories-api.md`; the OpenAPI contract is `.knowledge/system/contracts/family-memories.yaml`.
