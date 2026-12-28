---
type: entity-layer
layer: architecture
title: "Museums API"
source_of_truth:
  - src/MakeBoldSpark.Api/Features/Museums
last_verified: 2026-12-28
---

# Museums API

A public, read-only copy of the museums on `museum.makeboldspark.com`, for other sites and apps and for later stages
(accounts, trips). MuseumSpark itself does not call it. Contract: `.knowledge/system/contracts/museums.yaml`; tests
compare it with the served OpenAPI document and with real responses.

## Behavior

- MuseumSpark's data files are the master copy. An administrator imports what that site publishes with
  `POST /api/admin/museums/import`. The address comes from `Museums:SourceUrl` and must be HTTPS; redirects are refused.
- An import replaces everything or changes nothing. Removing more than 5% of museums needs `confirm_removals=true`.
  Every import, including a refused one, is recorded in the `Imports` table.
- `Museum` lists the fields that are kept. Anything else in the source is ignored, so a new field stays out until it is
  added to the class, a migration and the contract.
- Address, position, hours, phone and business status are left out because they came from Google. For the same reason
  there is no "nearby" route yet.
- Links that are not web addresses, such as `javascript:void(0);`, are dropped.
- Public routes answer any origin, may be cached for five minutes, and are limited per address
  (`Museums:RequestsPerMinute`, 300 if not set).

## Operating it

- The database is `ConnectionStrings:Museums`. Without it the museum routes answer 503 and the rest of the site runs.
  There is no default, because in production it would be inside the replaceable app folder.
- Startup creates and migrates only this database. It needs no backup: import again to rebuild it.
- After the first start the list is empty until someone runs an import.
