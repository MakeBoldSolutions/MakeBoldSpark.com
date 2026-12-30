---
type: entity-layer
layer: architecture
title: "MuseumSpark Members"
source_of_truth:
  - src/MakeBoldSpark.Api/Features/MuseumSpark
  - src/MakeBoldSpark.Api/Features/Members
last_verified: 2026-12-29
---

# MuseumSpark Members

Accounts and favorites for `museum.makeboldspark.com`. Decision record: ADR 0022. Routes:
`.knowledge/system/contracts/museumspark-members.yaml`; a test compares it with the served OpenAPI document. The site
hides its account pages until its build sets `VITE_ACCOUNTS` to `on`.

## Behavior

- Accounts work as in SupportSpark: an administrator approves them in the CMS under MuseumSpark, and creates reset codes.
  The code is shared (`Features/Members`); the database, cookie (`__Secure-MuseumSpark`), policy and routes are not.
- Off unless `MuseumSpark:Enabled` is true; until then every member and administrator route answers 503.
- Changes must come from `https://museum.makeboldspark.com` or an entry in `MuseumSpark:DevelopmentOrigins`.
- Only an imported museum can be saved. A museum that is new on the site cannot be saved until an administrator imports.
- A favorite keeps the museum's ID and its name at that time. After an import removes the museum, the favorite is
  returned with that name and `listed: false`.
- When the museum database is off or empty, favorites can be read and removed but not added.
- `/art` holds what replaced ArtSpark (ADR 0023): saved artworks of the Art Institute of Chicago, and an AI chat about
  one artwork. ApiSpark reads the artwork from `api.artic.edu`; when that fails, nothing is saved or asked.
- The chat needs `Llm:Enabled` and `OPENAI_API_KEY`. A member can ask 20 questions a day, counted in memory.
- Request logs omit the member and the museum. Administrators cannot see favorites.

## Operating it

- The database is `ConnectionStrings:MuseumSpark`, outside the app folder. Startup creates and migrates only this database.
- Back it up. Unlike the museum database, it cannot be imported again.
- To stop the service without a deployment, set `MuseumSpark:Enabled` to false and restart the site.
