# Changelog

<!-- markdownlint-disable MD024 -->

## [Unreleased]

### Added

- **Visited museums for MuseumSpark members**:
  `/api/members/museumspark/plan/visits` keeps which museums a member has been
  to, with a date if they want (ADR 0022).
- **Trips and notes for MuseumSpark members**: `/api/members/museumspark/plan`
  keeps a member's trips, notes on museums and membership cards. A change based
  on an old version is refused with the newest one (ADR 0022).
- **ArtSpark's features for MuseumSpark members**: save artworks of the Art
  Institute of Chicago and ask AI about them, under
  `/api/members/museumspark/art`. They replace ArtSpark's own accounts and
  administration (ADR 0023).
- **MuseumSpark accounts and favorites**: `/api/members/museumspark` lets
  approved members of `museum.makeboldspark.com` sign in and save museums.
  Administrators manage accounts in the CMS under MuseumSpark. It is off until
  `MuseumSpark:Enabled` is `true` and `ConnectionStrings:MuseumSpark` is set
  (ADR 0022).
- **Museums API**: `/api/public/museums` lists, filters and returns the museums
  of `museum.makeboldspark.com`. An administrator imports them with
  `POST /api/admin/museums/import`. It is off until `ConnectionStrings:Museums`
  is set.

### Changed

- **AI models and limits**: Character chats use `gpt-6-luna`, like every other
  AI feature. The daily limit shared by all sites is 200 requests, up from 30.
  Character chats keep their limit of 20 inside it.

### Security

- **Log files no longer show what a member saved**: the request log wrote the whole
  address of member routes, with the IDs of museums and artworks. It now writes the
  route's pattern, as ADR 0020 and ADR 0022 say. It never wrote who the member was.
- **Registration is closed**: The public Register page answered anyone and
  created an account at once. It now returns 404 unless
  `WebSpark:AllowRegistration` is `true`. Existing accounts still work, and
  SupportSpark sign-up is separate and unchanged.
- **Build tools**: cssnano 10.3 and semver 6.3.2 replace versions with known
  vulnerabilities. Neither runs on the server, and the Portal looks the same.

### Fixed

- **ApiTestSpark cards**: A long address no longer runs past the edge.
- **Missing Portal styles**: A package built from a fresh clone left out the
  Portal stylesheet and script, so TriviaSpark, PromptSpark and sign-in showed
  plain links. They are now always included, and a missing file fails the build.
- **Missing Portal files**: Icons, the default profile picture and the form
  checking scripts had wrong addresses.
- **Old styles after an update**: The public stylesheet address now changes with
  its content, so Cloudflare and browsers do not keep showing the old one.

### Changed

- **Member accounts**: SupportSpark and MuseumSpark share one implementation of
  accounts and sessions. SupportSpark's routes, cookie, settings and database
  are unchanged.
- **Public site navigation**: The home page is now the one directory of all
  sites, and each card opens the project's own site. Every page has the same
  menu: Sites, Articles, About. Old addresses (`/ecosystem.html`,
  `/vision.html`, `/systems/*`, `/insights/<system>/`) redirect (ADR 0021).
- **Family bar**: `/spark-bar.js` lets each project site show its place in
  Make Bold Spark and link to the others (ADR 0021).
- **Name**: Pages, titles and help text say Make Bold Spark, not WebSpark.
  Namespaces, settings, database names and NuGet package IDs keep the old
  name, because changing them would break stored data and other projects.
- **`subsites.json`**: Wrong descriptions and addresses are corrected, missing
  sites are added, and the retired `web` entry is removed.
- **.NET 11**: All projects now target .NET 11 and current package versions.
  The host needs the .NET 11 runtime before the next deployment (ADR 0016).

### Removed

- **`/assets/makebold/catalog.json`**: `subsites.json` is the one list.
- **Bold API gateway**: The `/api/integrations/bold/v1/*` and
  `/api/admin/bold/*` routes, install-token authentication and AI provider
  clients. DevSpark replaces Bold. Existing database records are kept
  (ADR 0015).

## [v1.1.0] - 2026-06-23

### Added

- **CMS Admin App**: A branded administrative SPA for authenticated management
  of CMS content, navigation, reusable content, subscribers, newsletters, and
  mail settings.
- **Administrator sign-in**: Credential verification and signed JWT issuance
  for administrator access, with password hashing and login throttling.

### Changed

- Admin access now validates signed credentials instead of accepting any
  well-formed token.

### Architectural Decisions

- **0008**: Secure administrator authentication with signed JWTs.
- **0009**: Embedded CMS SPA as an in-solution project.
- **0010**: Configuration-driven generic CMS CRUD interface.
- **0011**: Reuse shared MakeBold brand assets in the CMS SPA.

### Contributors

- Mark Hazleton

## [v1.0.0] - 2026-06-21

### Added

- **Platform foundation**: Modular .NET 10 API platform with SQLite-backed data,
  OpenAPI, authorization boundaries, health checks, and deployment automation.
- **Static content pipeline**: Eleventy-based Markdown authoring for system and
  insight pages, with safe generated-output replacement and API-build integration.

### Changed

- Generated system, insight, and catalog output now replaces hand-authored
  client-side rendering.

### Architectural Decisions

- **0006**: Static content build pipeline for generated website content.

### Contributors

- Mark Hazleton
- markhazleton
