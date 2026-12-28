# ADR 0022: MuseumSpark member accounts

## Status

Accepted (2026-12-28).

## Context

MuseumSpark (`museum.makeboldspark.com`) is a static site that remembers nothing. Saving favorites, and later visited
museums and trips, needs accounts and shared storage. SupportSpark already has member accounts (ADR 0020), and Principle
VIII requires each member app to have its own policy, sessions and store.

## Decision

- **Separate accounts, shared code.** Accounts, sessions, sign-in limits, the origin check and account administration are
  in `Features/Members`, written once and used by both apps. Each app has its own database, cookie, policy, routes and
  settings, all named after the app. A session works only in the app that created it.
- **The account rules are those of ADR 0020**: administrator approval, session cookie, reset codes from an administrator,
  no email, and the same answers whether or not an address is known.
- **Routes** are `/api/members/museumspark/*` and `/api/admin/museumspark/*`. The contract is
  `system/contracts/museumspark-members.yaml`.
- **Member data is not in the museum database.** That one can be deleted and imported again; this one cannot.
- **A saved museum keeps its ID and its name at the time.** There is no foreign key to the museums, so an import cannot
  change or remove what a member saved. A museum that is gone is returned with `listed: false`.
- **Administrators see accounts, not what members saved.**

## Alternatives rejected

- **One login for all sites.** It needs an amendment to Principle VIII, and a mistake in one site would open the others.
- **A copy of SupportSpark's account code.** Two copies of password and session code would drift apart, and a security fix
  could reach only one.
- **Accounts that work at once.** Without email nobody proves that an address is theirs.

## Consequences

- Someone who uses both sites has two accounts.
- A change in `Features/Members` affects both apps, so both apps' tests must pass.
- The database must be included in backups.
