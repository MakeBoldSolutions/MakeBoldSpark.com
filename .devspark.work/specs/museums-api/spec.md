---
source: "DevSpark — © 2026 Make Bold Solutions. Source: https://dev.makeboldspark.com"
classification: full-spec
risk_level: medium
target_workflow: specify-full
required_artifacts: spec, plan, tasks
recommended_next_step: implement
required_gates: checklist, analyze, critic
---

# Feature Specification: Museums API and lighter museum pages

**Feature Branch**: `museums-api`
**Created**: 2026-12-28
**Status**: In Progress
**Input**: "Look into how we can create a museum API in ApiSpark to make MuseumSpark a lighter web app with a full API backend."

## Product Owner TLDR

MuseumSpark (`museum.makeboldspark.com`) is a static site with 1,269 museums. Opening one museum downloads every museum
in its state. Stage 1 gives each museum its own small file, so museum pages open quickly. Stage 2 puts the museums in
ApiSpark behind a public, read-only API that other sites and apps can use, and that later stages (accounts, saved trips,
trip planner, editing) build on. Browsing MuseumSpark keeps working when the API is down.

## Rationale Summary

### Core Problem

Museum pages load far more data than they show, and there is no server on which to build favourites, trips or editing.

### Decision Summary

- **Browsing stays static.** This follows ADR 0003. The browse list is about 0.1 MB compressed and is filtered in the
  browser, so an API call for each search would be slower and would tie the site's availability to the VM.
- **MuseumSpark does not call the API in stage 2.** The API serves other clients and prepares for stage 3. The first
  MuseumSpark feature that needs it is accounts.
- **MuseumSpark's data files stay the master copy.** ApiSpark holds an imported copy that can be rebuilt at any time.
  Editing in ApiSpark (stage 5) would reverse this and needs its own decision.
- **Fields are allowed by name, not blocked by name.** A field added to the pipeline later stays private until someone
  adds it to the contract.
- **Import reads the published site, not the repository**, so data that MuseumSpark withholds never reaches ApiSpark.

### Key Drivers

- Later stages need stable museum IDs and a server-side copy of the museums.
- Google content and internal notes must not be republished.

### Source Inputs

- MuseumSpark `.documentation/history/architecture/MuseumAPI.md` (January 2026 API plan): list and detail shapes reused.
  Its Azure hosting, `/api/v1` paths and JWT accounts are superseded by this repository's constitution and ADR 0020.
- `.knowledge/governance/constitution.md` principles I, II, VII, VIII and IX; ADR 0003.
- Contract: `.knowledge/system/contracts/museums.yaml`.

### External Contracts

- `https://museum.makeboldspark.com/data/index/all-museums-enriched.json`: `museums[]`, each with a unique `museum_id`.
  The published file excludes `google_reviews`, `google_reviews_count`, `google_rating` and `row_notes_internal`;
  MuseumSpark's build fails if any of them would be published.

### Reviewer Guidance

Settle the Google data question under Clarifications first. It decides whether the API can return addresses and whether
User Story 4 can be built.

## Minimum Sufficient Change

```yaml
minimum_sufficient_change:
  minimum_valuable_outcome: "A museum page downloads only that museum; anyone can list and read museums through a public API."
  explicitly_not_required:
    - "Accounts, favourites, visited museums or trips (stage 3)"
    - "AI trip planning (stage 4)"
    - "Creating or editing museums in ApiSpark (stage 5)"
    - "Changing MuseumSpark's browse page to use the API"
    - "Scheduled imports"
  acceptable_manual_operations:
    - "An administrator starts an import after MuseumSpark publishes new data"
```

## Clarifications

Open:

1. **Google-sourced details.** 1,264 of 1,269 museums have an address recorded as coming from Google Places, and opening
   hours and business status are Google data too. Google limits how long most of its content may be stored; place IDs are
   the main exception. [NEEDS CLARIFICATION: check Google's current terms, then either replace these fields from open
   sources or leave them out.] The default in this spec is to **leave them out**. IMLS records, already used for 966
   museums, and OpenStreetMap, used for 376, are the likely replacements; OpenStreetMap data requires attribution. The
   same question applies to what MuseumSpark already publishes.

## User Scenarios & Testing

### User Story 1 - Open a museum quickly (Priority: P1, stage 1, MuseumSpark)

A visitor opens a museum page from the list, a search engine or a shared link and downloads only that museum.

**Why this priority**: It helps every visitor and needs no server.

**Independent Test**: Open a California museum page and measure the museum data downloaded.

**Acceptance Scenarios**:

1. **Given** any of the 1,269 museums, **When** its page opens, **Then** the only museum data loaded is that museum's file.
2. **Given** an unknown museum ID, **When** its page opens, **Then** the visitor sees "Museum not found" and a link to browse.
3. **Given** a network failure, **When** a page opens, **Then** the visitor sees a different message with a retry.

### User Story 2 - List and read museums through the API (Priority: P1, stage 2)

A developer of another site or app searches museums and reads one museum without an account or key.

**Why this priority**: It is the base for every later stage.

**Independent Test**: Import a test file, then call the list and detail routes from a page on another origin.

**Acceptance Scenarios**:

1. **Given** imported museums, **When** a client filters by state and searches a name, **Then** it receives matching museums, the total number of matches, and a stable order.
2. **Given** a page size above the maximum or an unknown sort, **When** requested, **Then** the answer is 400 and names the parameter.
3. **Given** an unknown museum ID, **When** requested, **Then** the answer is 404.
4. **Given** any response, **When** inspected, **Then** it contains only fields in the contract.

### User Story 3 - Import museums safely (Priority: P1, stage 2)

An administrator refreshes ApiSpark from MuseumSpark's published data and sees what changed.

**Why this priority**: The API has no content without it.

**Independent Test**: Import a file twice, then import damaged files, and compare the stored museums.

**Acceptance Scenarios**:

1. **Given** new published data, **When** an administrator imports, **Then** the result shows how many museums were added, updated, unchanged and removed.
2. **Given** data that is unreachable, invalid, empty or has duplicate IDs, **When** imported, **Then** nothing changes and the result says why.
3. **Given** data that would remove more than 5% of museums, **When** imported, **Then** it is refused unless the administrator confirms the removal.
4. **Given** a visitor who is not an administrator, **When** they start an import, **Then** the answer is 401 or 403.

### User Story 4 - Find museums near a place (Priority: P3, stage 2)

A client sends a position and a radius and receives museums ordered by distance.

**Why this priority**: Useful for trips, but it waits for map positions we may republish.

**Independent Test**: Import museums at known positions and compare the order and distances.

**Acceptance Scenarios**:

1. **Given** museums with positions, **When** a client asks for those within 50 km, **Then** it receives them nearest first with distances.
2. **Given** a museum without a position, **When** searching nearby, **Then** it is left out and still appears in the normal list.

### Edge Cases

- Some IDs use `zz` in place of a state or province, and the longest ID is 150 characters.
- 876 museums have no reputation and 931 no collection rating. Missing values are omitted, never returned as zero, and
  sort last in either direction.
- Two museums are marked closed. They stay in the list with their status.
- Search text such as `%`, `_`, quotes and accents is treated as text.
- A request during an import sees either the old museums or the new ones, never a mixture.
- Before the first import, the list is empty and returns 200.

## Requirements

### Functional Requirements

Stage 1, MuseumSpark:

- **FR-001**: The site build MUST generate one file per museum, named by museum ID, without private fields.
- **FR-002**: The museum page MUST load only that file, and MUST tell a missing museum apart from a failed download.
- **FR-003**: The build MUST fail if the number of museum files differs from the number of museums in the index.

Stage 2, ApiSpark:

- **FR-004**: `GET /api/public/museums` MUST support text search on name and city; filters for country, state, city, type,
  domain, reputation, collection rating and scored-only; the listed sort orders; and paging (50 by default, 200 at most).
- **FR-005**: `GET /api/public/museums/{museumId}` MUST return one museum or 404.
- **FR-006**: `GET /api/public/museums/facets` MUST return the available filter values with counts.
- **FR-007**: `GET /api/public/museums/nearby` MUST return museums within a radius of up to 200 km, nearest first. It MUST
  NOT ship until map positions are cleared for republishing.
- **FR-008**: `POST /api/admin/museums/import` MUST require the administrator policy, read only from the configured HTTPS
  address without following redirects to another host, limit download size and time, and never accept an address from the
  caller.
- **FR-009**: An import MUST be all-or-nothing, and importing the same data twice MUST change nothing.
- **FR-010**: Public responses MUST contain only fields named in the contract. Google reviews, ratings and internal notes
  MUST NOT be stored or returned.
- **FR-011**: Public routes MUST be read-only, anonymous and callable from any origin without credentials.
- **FR-012**: Public routes MUST be limited per client address, answering 429 when exceeded, and MUST allow caching.
- **FR-013**: Positions sent to the nearby route MUST NOT be written to application logs.
- **FR-014**: Museums MUST be kept in their own SQLite database, outside the deployed application folder.
- **FR-015**: Field names MUST match MuseumSpark's data (`museum_id`, `state_province`), so clients can use either source.
- **FR-016**: The OpenAPI contract MUST be agreed before implementation, and tests MUST check responses against it.

### Key Entities

- **Museum**: identified by `museum_id`, which never changes meaning. Has a name, place, classification, optional scores,
  summary and links.
- **Import**: when it ran, who started it, the date of the source data, the counts and the result.

**Domain invariant:** a museum ID identifies the same museum in MuseumSpark's files, page addresses and the API. Later
stages will save these IDs with members' trips, so an import may remove a museum but must never reuse its ID.

## Success Criteria

### Measurable Outcomes

- **SC-001**: Opening any museum page downloads under 20 KB of museum data. Today a California page downloads 0.9 MB
  before compression.
- **SC-002**: All 1,269 museums can be opened on the site and read through the API.
- **SC-003**: On the production server, 95% of list and detail requests are answered within 200 ms.
- **SC-004**: No response contains a field outside the contract.
- **SC-005**: With ApiSpark stopped, every MuseumSpark page still works.
- **SC-006**: A failed import leaves every stored museum unchanged.

## Delivery

| Stage | Repository | Can ship alone | Deployment |
|---|---|---|---|
| 1 | MuseumSpark | Yes | GitHub Pages, on push to main |
| 2 | ApiSpark | Yes | Normal ApiSpark package; the new database location is added to the private deployment configuration |

Status on 2026-12-28: stage 1 is live. Stage 2 is implemented except User Story 4 (FR-007 and FR-013), which waits for the
Google question. SC-003 still has to be measured on the production server.

Rolling back stage 2 means deploying the previous package. The museum database can be deleted and imported again.
