---
type: entity-layer
layer: architecture
title: "CMS Admin App"
source_of_truth:
  - src/MakeBoldSpark.Cms/client/src/cms
  - src/MakeBoldSpark.Recipe.Client/client/src/recipes
last_verified: 2026-11-15
---

# CMS Admin App

## Behavior

- A React single-page admin app embedded in the solution (`MakeBoldSpark.Cms`, client under `client/`). Administrators sign in through the admin authentication endpoint and the app uses the returned token; `ReauthPrompt` handles expiry.
- CRUD pages are configuration-driven: `entityConfigs.ts` declares entities and `EntityCrudPage` renders list and edit for each. Overrides in `cms/overrides/` supply field editors: Markdown (source-first, sanitized preview, constrained YouTube embeds), rich text, masked credential fields, blog and site selectors, and a menu tree.
- Family memories are managed in the same app.
- The Recipe client (`MakeBoldSpark.Recipe.Client/client`) is a separate React app for recipe and category maintenance (`recipes/`, `auth/`, `api/`) that shares the Make Bold branding.
