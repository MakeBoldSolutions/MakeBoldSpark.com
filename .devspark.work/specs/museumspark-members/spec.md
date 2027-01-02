---
source: "DevSpark — © 2026 Make Bold Solutions. Source: https://dev.makeboldspark.com"
devspark_version: "9.12.0"
classification: full-spec
risk_level: high
target_workflow: specify-full
required_artifacts: spec, plan, tasks
recommended_next_step: plan
required_gates: checklist, analyze, critic
depends_on: ["museums-api"]
---

# Feature Specification: MuseumSpark accounts, favorites and trips

**Feature Branch**: `museumspark-members`
**Created**: 2026-12-28
**Status**: In Progress
**Input**: "Write the stage 3 spec for accounts, favorites and trips"

## Product Owner TLDR

People who use MuseumSpark (`museum.makeboldspark.com`) can ask for an account, mark museums as favorites or visited, and
build trips: museums by day, with cities, dates, visit lengths and notes. What they save is private and follows them to any
device. Browsing stays public and keeps working when ApiSpark is down. This is stage 3 of the plan in the museums API
spec, and AI trip planning (stage 4) builds on its trips.

## Rationale Summary

### Core Problem

MuseumSpark helps people choose museums but remembers nothing. A visitor who finds ten museums for a trip has to keep the
list somewhere else.

### Decision Summary

- **Museum accounts are separate from other accounts.** Principle VIII requires each member app to have its own policy,
  sessions and store. Someone with a SupportSpark account needs a second account here. One login for all sites would need
  a constitution amendment and is not part of this spec.
- **Accounts work as they do in SupportSpark** (ADR 0020): session cookie, administrator approval, no email. The two apps
  may share code, but not data, sessions or cookies.
- **What members save is kept apart from the museums.** The museum database can be deleted and imported again. Member
  data cannot be recreated, so it has its own database.
- **A removed museum stays in a member's lists.** MuseumSpark merges and removes museums; six went on 2026-12-28. The
  saved name is kept and the entry is marked as no longer listed.
- **The site is made safe before sign-in opens.** See User Story 1.

### Key Drivers

- Favorites and trips show where a person plans to be and when, so they are private data.
- MuseumSpark is hosted on GitHub Pages, so everything private has to come from ApiSpark.

### Source Inputs

- `.devspark.work/specs/museums-api/spec.md`: stages 1 to 5, and the rule that a museum ID is never reused.
- `.knowledge/governance/constitution.md` principles I, II, III, VII, VIII and IX; ADR 0020 and ADR 0021.
- MuseumSpark `.knowledge/reference/planned-api.md`, sections 4 and 5: the feature list is reused. Its FastAPI server,
  JWT sign-in, `/api/v1` paths and `viewer`/`editor` roles are superseded.

### External Contracts

- `GET /api/public/museums/{museumId}` and the imported museums behind it decide which museums can be saved.
- MuseumSpark pages use the same `museum_id` in `/museums/{museumId}`.

### Reviewer Guidance

Check User Story 1 first: until it is done, a script in museum text could act as the signed-in member.

## Minimum Sufficient Change

```yaml
minimum_sufficient_change:
  minimum_valuable_outcome: "An approved member saves favorites and visited museums and sees them on another device."
  explicitly_not_required:
    - "One login shared with SupportSpark or other sites"
    - "Email: verification, password reset links or notices"
    - "Favorites for visitors without an account"
    - "Sharing a trip, or planning one together"
    - "Stops other than museums, times, routes, maps or travel times"
    - "Changing a trip without a connection"
    - "AI trip planning (stage 4)"
    - "Reviews, public notes or corrections from members"
    - "Editing museums (stage 5)"
  acceptable_manual_operations:
    - "An administrator approves accounts and passes on password reset codes"
    - "An administrator runs the museum import after MuseumSpark publishes new data"
```

## Clarifications

Settled:

1. **Who can open an account?** Anyone can ask, and an administrator approves each request, as in SupportSpark (product
   owner, 2026-12-28). Without email nobody proves an address is theirs, and open registration invites automated
   sign-ups. If waiting for approval proves too slow, add email verification first; do not simply remove approval.

## User Scenarios & Testing

### User Story 1 - Make the site safe for sign-in (Priority: P1, MuseumSpark)

A member's saved data cannot be read or changed by text or scripts that come from elsewhere.

**Why this priority**: The session cookie is hidden from scripts, but any script on the page can still send requests as
the member. The site has two such openings today:

- `MuseumDetailPage.tsx` inserts `content_description` as HTML. Language models write that text from museum websites and
  Wikipedia.
- `index.html` loads `spark-bar.js` from `makeboldspark.com`. ADR 0021 says sites with private member content use a plain
  link instead.

**Independent Test**: Give a test museum a description containing HTML and a script, and open its page. This can ship
before any account work.

**Acceptance Scenarios**:

1. **Given** a description with HTML tags, **When** the page opens, **Then** the tags appear as text and nothing runs.
2. **Given** a description with bold and italic markers, **When** the page opens, **Then** they are formatted as today.
3. **Given** any page of the site, **When** it loads, **Then** it runs no script from another site and still links to Make Bold Spark.

### User Story 2 - Get an account and sign in (Priority: P1)

A visitor asks for an account, is approved, and signs in on any device. They can change their password or delete the account.

**Why this priority**: Everything else needs to know who is asking.

**Independent Test**: Ask for an account, approve it as an administrator, sign in on two browsers, then delete the account.

**Acceptance Scenarios**:

1. **Given** a visitor, **When** they ask for an account, **Then** they read that it waits for approval. The answer is the same if the address already has an account.
2. **Given** an account that is not approved, **When** its owner signs in with the right password, **Then** they are told it is waiting.
3. **Given** a wrong password or an unknown address, **When** someone signs in, **Then** both get the same answer.
4. **Given** a member signed in on two devices, **When** they change their password on one, **Then** the other is signed out.
5. **Given** a member, **When** they confirm deletion with their password, **Then** the account and everything saved in it are gone.
6. **Given** a SupportSpark session or an administrator token, **When** it is used on a MuseumSpark member route, **Then** the answer is 401.

### User Story 3 - Save favorites (Priority: P1)

A member marks a museum as a favorite in the list or on its page, and sees all favorites in one place.

**Why this priority**: It is the smallest thing that makes an account worth having.

**Independent Test**: Save three museums on one device and open the favorites page on another.

**Acceptance Scenarios**:

1. **Given** a signed-in member, **When** they mark a museum, **Then** it is a favorite on the list, its page and the favorites page.
2. **Given** a favorite, **When** it is marked again from an old tab, **Then** it is still saved once and no error appears.
3. **Given** a signed-out visitor, **When** they choose to save a museum, **Then** they are asked to sign in and return to the same museum afterwards.
4. **Given** a save that fails, **When** the answer arrives, **Then** the mark returns to its earlier state and the member is told.

### User Story 4 - Remember visited museums (Priority: P2)

A member marks a museum as visited, with the date if they want.

**Why this priority**: It helps when choosing what to see next, but favorites work without it.

**Independent Test**: Mark a museum as visited with a date, then hide visited museums in the list.

**Acceptance Scenarios**:

1. **Given** a member, **When** they mark a museum as visited without a date, **Then** it is saved.
2. **Given** a date after tomorrow in UTC or before 1900, **When** saved, **Then** it is refused with a reason.
3. **Given** visited museums, **When** the member turns on "Hide visited" in the list, **Then** those museums are left out.
4. **Given** a museum that is both a favorite and visited, **When** one mark is removed, **Then** the other stays.
5. **Given** visits in a browser, **When** the member agrees to move them, **Then** they are in the account. A visit that is there already keeps its date.
6. **Given** a museum that is not imported or no longer listed, **When** it is marked as visited, **Then** it is saved with the name that the site sends.

### User Story 5 - Plan a trip (Priority: P2)

A member creates a trip with a name, optional dates and a note, adds museums from the list or a museum page, and puts them in order.

**Why this priority**: Trips are the reason for the later stages, but they build on accounts and saving.

**Independent Test**: Create a trip, add three museums, change their order, and open it on another device.

**Acceptance Scenarios**:

1. **Given** a member, **When** they add museums to a trip and reorder them, **Then** the order is the same on every device.
2. **Given** a trip open on two devices, **When** both save changes, **Then** the second is refused and gets the newest version. The site adds the change to it, and for a text that both changed the member chooses.
3. **Given** another member's trip ID, **When** used, **Then** the answer is the same as for an ID that nobody has.
4. **Given** trips and notes in a browser, **When** the member agrees to move them, **Then** they are in the account with everything in them, and moving twice makes no second one.
5. **Given** a trip with a museum that is not imported or no longer listed, **When** it is saved, **Then** it is saved completely.
6. **Given** a note on a museum, **When** it is saved, **Then** every trip with that museum can show it on every device.

### User Story 6 - Manage accounts (Priority: P1)

An administrator approves, blocks and deletes accounts and creates password reset codes in the CMS.

**Why this priority**: With approval, nobody can sign in without it.

**Independent Test**: Approve, block and delete a test account in the CMS.

**Acceptance Scenarios**:

1. **Given** a waiting account, **When** it is approved, **Then** its owner can sign in.
2. **Given** a signed-in member, **When** they are blocked, **Then** their next request is refused.
3. **Given** the account page, **When** an administrator opens it, **Then** it shows no favorites, visits or trips.

### Edge Cases

- **Museum no longer listed:** it stays in favorites, visits and trips with its saved name and no link. The member can
  remove it, and can still edit a trip that contains it. It cannot become a favorite.
- **Museum merged into another:** the old entry is shown as no longer listed. It is not moved to the new museum.
- **New museum not yet imported:** it can be in a trip, have notes and be visited, but it cannot be a favorite yet. The site says so.
- **ApiSpark is down:** browsing and museum pages work. Member pages and save buttons say saving is unavailable.
- **Museum database is off but member database works:** saved items are still shown with their saved names and can be
  removed. Adding answers 503.
- **Session ends while editing:** the member is asked to sign in, and unsaved text stays on the page.
- The same museum cannot be in one trip twice.
- Names and notes are shown as text, never as HTML or Markdown.

## Requirements

### Functional Requirements

Site safety, MuseumSpark:

- **FR-001**: The site MUST show all museum text as text. Only its own bold, italic and paragraph formatting is allowed.
- **FR-002**: The site MUST NOT load scripts from other sites. A plain link MUST replace the family bar.

Accounts, ApiSpark:

- **FR-003**: Member routes MUST be under `/api/members/museumspark`, with their own policy, session cookie and store. No
  other credential may open them, and a museum session MUST NOT work anywhere else.
- **FR-004**: Accounts MUST follow the rules of ADR 0020 for passwords, sessions, sign-in limits, reset codes and equal
  answers for known and unknown addresses. New accounts MUST wait for approval.
- **FR-005**: The cookie MUST be `HttpOnly`, `Secure`, `SameSite=Strict` and limited to `/api/members/museumspark`.
- **FR-006**: Every request that changes something MUST come from `https://museum.makeboldspark.com` or a configured
  development origin. Only those origins may call member routes with credentials.
- **FR-007**: Deleting an account MUST delete its sessions, favorites, visits and trips.
- **FR-008**: An account request MUST require accepting a privacy notice. The notice MUST say what is stored, who can see
  it, how to delete it, and that backups keep deleted data until they expire.

Saving, ApiSpark:

- **FR-009**: Members MUST be able to list, add and remove favorites, and list, add, change and remove visits. Repeating a
  request MUST NOT create a second entry or an error.
- **FR-010**: Members MUST be able to read, save and delete trips and notes on museums. A trip has a name (1 to 100 characters), an optional start date, up
  to 30 days with the town for each night, a note (up to 2,000 characters) and up to 100 museums in order, each with a day and a visit length. It also has
  the to-do notes that are done in it. A note has one of five categories and up to 2,000 characters. A member can have up to 100 trips and 2,000 notes. The
  programs that the member's card is in are kept too.
- **FR-011**: Saving a trip or note MUST send the version that was read. An old version MUST be answered with 409 and the newest version. Sending the same
  again MUST NOT be an error.
- **FR-012**: Only museums in the imported data can become favorites. Their name MUST come from the imported data and never from the caller. Trips, notes and
  visits may have any museum ID, with the name that the site sends. Otherwise a trip with a museum that was not imported yet could not be saved. Only the
  member sees that name, and it is shown as text.
- **FR-012a**: The site makes the IDs of trips and notes. An ID MUST only mean something together with its member.
- **FR-012b**: A saved trip MUST name its format, and a format that the server does not know MUST be refused.
- **FR-013**: Lists MUST show a museum's current name, or the saved name marked as not listed when the museum is gone. An
  import MUST NOT change or delete anything a member saved.
- **FR-014**: A member MUST only reach their own data. Anything else MUST answer 404.

Operation, ApiSpark:

- **FR-015**: Member data MUST be in its own SQLite database, outside the deployed application folder and included in backups.
- **FR-016**: The feature MUST be off until it is enabled in configuration. While it is off, or if its database fails to
  open, its routes answer 503 and the rest of ApiSpark runs.
- **FR-017**: Responses MUST be `no-store`. Request logs MUST leave out the member, the museum and the trip. Names, notes
  and email addresses MUST NOT be logged.
- **FR-018**: Administrators MUST be able to list, approve, block and delete accounts and create reset codes. No
  administrator route may return what a member saved.
- **FR-019**: The OpenAPI contract MUST be agreed before implementation, and tests MUST check the served document against it.
- **FR-020**: If code is shared with SupportSpark, SupportSpark's routes, cookie, database and tests MUST stay unchanged.

Site, MuseumSpark:

- **FR-021**: The site MUST have pages for sign-in, account requests, password reset, account, favorites, visited and
  trips, and save buttons in the list and on museum pages.
- **FR-022**: Browsing MUST NOT depend on ApiSpark. A browser that has never signed in MUST NOT send it any request until
  the visitor opens an account page or chooses to save something.
- **FR-023**: Member pages and save buttons MUST work with a keyboard and a screen reader, and on a 360-pixel-wide screen.

### Routes

The contract, `.knowledge/system/contracts/museumspark-members.yaml`, will hold the details.

| Route under `/api/members/museumspark` | Methods | Access |
|---|---|---|
| `/auth/register`, `/auth/login`, `/auth/logout`, `/auth/reset` | POST | Anonymous |
| `/auth/user` | GET | Member |
| `/account/password`, `/account/delete` | POST | Member |
| `/favorites` | GET | Member |
| `/favorites/{museumId}` | PUT, DELETE | Member |
| `/plan` (trips, notes, cards and visits) | GET | Member |
| `/plan/trips/{tripId}`, `/plan/notes/{noteId}` | PUT, DELETE | Member |
| `/plan/notes` (up to 100, for moving) | POST | Member |
| `/plan/cards` | PUT | Member |
| `/plan/visits` (up to 100, for moving) | POST | Member |
| `/plan/visits/{museumId}` | PUT, DELETE | Member |

| Route under `/api/admin/museumspark` | Methods | Access |
|---|---|---|
| `/accounts` | GET | Administrator |
| `/accounts/{accountId}` | DELETE | Administrator |
| `/accounts/{accountId}/approve`, `/block`, `/reset-code` | POST | Administrator |

### Key Entities

- **Member**: email, name, password hash and status (waiting, active or blocked). Unrelated to SupportSpark members, CMS
  authors and portal users.
- **Session**: a hashed random value with an expiry, belonging to one member.
- **Favorite**: one member and one museum ID, with the saved name.
- **Visit**: one member and one museum ID, with the saved name and an optional date. One per museum; repeat visits are not
  recorded separately. The last date saved counts, without versions.
- **Trip**: belongs to one member. Has a name, a start date, days with a town for the night, a note, a version and ordered stops.
- **Stop**: a type (only `museum` for now), a museum ID with the saved name, a day and a visit length, at one place in one trip.
- **Note**: belongs to one member and one museum, not to a trip. Has a category, a text and a version.

**Domain invariant:** a saved museum ID always means the museum the member chose. An import, merge or removal never
changes it to another museum and never deletes it.

## Success Criteria

### Measurable Outcomes

- **SC-001**: A favorite saved on one device appears on another the next time a page is loaded there.
- **SC-002**: With ApiSpark stopped, a visitor can open the list and every museum page.
- **SC-003**: Tests with two members show that neither can read, change or detect the other's favorites, visits or trips.
- **SC-004**: Tests show that museum sessions, SupportSpark sessions and administrator tokens are each refused on the
  other two groups of routes.
- **SC-005**: After an import that removes a saved museum, every member still has the same number of favorites, visits and stops.
- **SC-006**: On the production server, 95% of requests to list or save favorites are answered within 300 ms.
- **SC-007**: A restore from backup returns a test member's favorites and trips.

SC-006 and SC-007 are checked after deployment, before accounts are announced.

## Delivery

| Slice | Contains | Repository | Can ship alone |
|---|---|---|---|
| 3a | User Story 1 | MuseumSpark | Yes, and it should ship first |
| 3b | User Stories 2, 3 and 6 | ApiSpark, then MuseumSpark | Yes, after 3a |
| 3c | User Story 4 | ApiSpark, then MuseumSpark | Yes, after 3b |
| 3d | User Story 5 | ApiSpark, then MuseumSpark | Yes, after 3b |

Status on 2026-12-28: 3a is live. 3b is installed in ApiSpark, and MuseumSpark's build opens its pages with
`VITE_ACCOUNTS`. 3c is not started.

Status on 2027-01-01: the ApiSpark part of 3d is built, with notes on museums and membership cards, which were not in the first plan. MuseumSpark uses it after
it is installed and SC-007 has passed.

Done on 2026-12-28, before 3b opened:

- The museum import: 1,302 museums, the same IDs and names as the site.
- ADR 0020 is accepted.
- The member database is in the private deployment configuration and in the daily backup.
- MuseumSpark's planned API document, README and roadmap page describe this design.

Still to check with a test account before accounts are announced: SC-006 and SC-007.

**Rolling back:** turn the feature off in configuration and publish the site without its member pages. Keep the member
database; unlike the museum database, it cannot be imported again.
