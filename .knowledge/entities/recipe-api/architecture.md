---
type: entity-layer
layer: architecture
title: "Recipe API"
source_of_truth:
  - src/MakeBoldSpark.Api/Features/Recipe
  - src/MakeBoldSpark.Recipe/Models
  - .knowledge/system/recipe-maintenance-data-model.md
last_verified: 2026-11-15
---

# Recipe API

## Behavior

- Public read access is anonymous: recipe list, recipe by id and categories under `/api/public`.
- Publisher maintenance of recipes and categories lives under `/api/publish` and requires the `Publisher` policy (`Admin` or `Publisher` role). Create, update and delete use the `publisher-recipe-mutation` rate-limit policy. Update and delete take an `If-Match` header for optimistic concurrency, and requests can be scoped by `domainId`.
- Data is stored in the Recipe project's own EF Core context with its own migrations. The data model is described in `.knowledge/system/recipe-maintenance-data-model.md`; the contract is `.knowledge/system/contracts/recipe.yaml`.
