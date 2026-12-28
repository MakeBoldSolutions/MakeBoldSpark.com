---
type: entity-layer
layer: architecture
title: "SupportSpark Members"
source_of_truth:
  - src/MakeBoldSpark.Api/Features/SupportSpark
  - src/MakeBoldSpark.Api/Features/Members
last_verified: 2026-12-28
---

# SupportSpark Members

Accounts, private updates, pictures and invitations for `support.makeboldspark.com`. Decision record: ADR 0020.
Routes: `.knowledge/system/contracts/supportspark.yaml`; a test compares it with the served OpenAPI document.

## Behavior

- Accounts, sessions, the origin check and account administration are in `Features/Members`, shared with MuseumSpark (ADR 0022).
- Off unless `SupportSpark:Enabled` is true; until then every member and administrator route answers 503.
- Its SQLite database (`ConnectionStrings:SupportSpark`) holds members, sessions, updates, pictures and reports. Startup
  migrates only this database. If that fails, these routes answer 503 and the rest of the site runs.
- Member routes use their own cookie, `__Secure-SupportSpark`. It is unrelated to the CMS JWT and portal Identity, and
  neither of those opens a member route.
- Every member request other than GET must come from an allowed origin: `https://support.makeboldspark.com` or an
  entry in `SupportSpark:DevelopmentOrigins`.
- A new account waits for an administrator, who approves, blocks or deletes accounts, creates one-time reset codes and
  resolves reports in the CMS under SupportSpark.
- An update the caller may not read answers 404, the same as one that does not exist.
- Request logs for these routes omit the member and the record number.
- Pictures not attached to a message within a day are removed.

## Operating it

- Back up the database file. It is the only copy of what members wrote.
- To stop the service without a deployment, set `SupportSpark:Enabled` to false and restart the site.
