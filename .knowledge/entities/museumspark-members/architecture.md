---
type: entity-layer
layer: architecture
title: "MuseumSpark Members"
source_of_truth:
  - src/MakeBoldSpark.Api/Features/MuseumSpark
  - src/MakeBoldSpark.Api/Features/Members
last_verified: 2027-01-01
---

# MuseumSpark Members

Accounts, favorites, trips, notes and visits for `museum.makeboldspark.com`. Decision record: ADR 0022. Routes:
`.knowledge/system/contracts/museumspark-members.yaml`; a test compares it with the served OpenAPI document. The site
hides its account pages until its build sets `VITE_ACCOUNTS` to `on`.

## Behavior

- Accounts work as in SupportSpark: an administrator approves them in the CMS under MuseumSpark, and creates reset codes.
  The code is shared (`Features/Members`); the database, cookie (`__Secure-MuseumSpark`), policy and routes are not.
- Off unless `MuseumSpark:Enabled` is true; until then every member and administrator route answers 503.
- Changes must come from `https://museum.makeboldspark.com` or an entry in `MuseumSpark:DevelopmentOrigins`.
- Only an imported museum can be a favorite. A museum that is new on the site cannot be one until an administrator imports. Trips, notes and visits take any museum.
- A favorite keeps the museum's ID and its name at that time. After an import removes the museum, the favorite is
  returned with that name and `listed: false`.
- When the museum database is off or empty, favorites can be read and removed but not added.
- `/plan` holds trips, notes on museums, membership cards and visits (`MuseumSparkPlans.cs`, limits in `PlanModels.cs`). The site keeps the same limits in its own code.
- Saving a trip replaces its days and stops. Every save starts by taking SQLite's write lock, so a version is checked and changed in one step.
- A visit is one date or none for each museum. It has no version: the last one saved counts. Moving visits from a browser changes none that are in the account.
- `format` is the format of trips. Raise it in `PlanRules` when an older site would lose something by saving a trip, and keep reading the older rows.
- `/art` holds what replaced ArtSpark (ADR 0023): saved artworks of the Art Institute of Chicago, and an AI chat about
  one artwork. ApiSpark reads the artwork from `api.artic.edu`; when that fails, nothing is saved or asked.
- The chat needs `Llm:Enabled` and `OPENAI_API_KEY`. A member can ask 20 questions a day, counted in memory.
- Request logs omit the member and the museum. Administrators cannot see favorites.

## Operating it

- The database is `ConnectionStrings:MuseumSpark`, outside the app folder. Startup creates and migrates only this database.
- Back it up. Unlike the museum database, it cannot be imported again.
- To restore it: stop the site's application pool, keep the current database file and its `-wal` and `-shm` files somewhere else, copy the one file from the
  backup to its place, and start the pool. The backup's `backup.json` names the original place of each database. Everything saved since that backup is gone.
- To test a restore: save a trip and a note with a test account, make a backup, delete both on the site, restore, and look for them. Do this while nobody else
  is using an account.
- To stop the service without a deployment, set `MuseumSpark:Enabled` to false and restart the site.
