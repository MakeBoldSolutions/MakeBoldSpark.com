# ADR 0023: ArtSpark moves into MuseumSpark

## Status

Accepted (2026-12-29). The owner asked to move ArtSpark into MuseumSpark, retire `art.makeboldspark.com`, and let
MuseumSpark's administration replace ArtSpark's.

## Context

ArtSpark showed the collection of the Art Institute of Chicago, one of the museums in MuseumSpark. It was a separate
site with its own accounts, database and administration.

## Decision

- **MuseumSpark shows the collection.** Its pages read the museum's public API from the browser. ApiSpark is not needed
  to browse.
- **One account.** Saved artworks and the AI chat use the MuseumSpark account (ADR 0022). Principle VIII is unchanged:
  this is one member app, not one login for several.
- **One administration.** The MuseumSpark page in the CMS approves, blocks, resets and deletes accounts. ArtSpark's
  roles, lockouts and moving of collections between users have no successor.
- **ApiSpark reads the artwork itself** when a member saves it or asks about it, so a browser cannot supply its facts.
- **The chat is for members only**, 20 questions a day each, inside the daily limit all sites share. ArtSpark's was open
  to anyone. Nothing asked or answered is stored or logged.

## Not moved

- Accounts and passwords. ArtSpark never checked email addresses, so an account there does not prove who owns one here.
- Personal collections, reviews and profile photos. The two public collections are part of MuseumSpark's own pages.

## Consequences

- Saving and chatting need the Art Institute's API to answer.
- ArtSpark's database stays in the archive made when its site is retired.
