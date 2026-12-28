---
source: "DevSpark — © 2026 Make Bold Solutions. Source: https://dev.makeboldspark.com"
devspark_version: "9.12.0"
classification: full-spec
risk_level: medium
target_workflow: specify-full
required_artifacts: spec, plan, tasks
recommended_next_step: plan
required_gates: checklist, analyze, critic
depends_on: ["museums-api"]
---

# Feature Specification: Museum search by art, place and meaning

**Feature Branch**: `museum-search`
**Created**: 2026-12-28
**Status**: Draft
**Input**: "What kind of embeddings can we build to allow for free-text search and proximity search across all the museum dataset? Like 'closest to A with a good Monet?'" and "write the search spec, starting with the art facts and 'near me' search"

## Product Owner TLDR

A visitor to MuseumSpark (`museum.makeboldspark.com`) can ask for the closest museum with a good Monet and see how far it
is, how many Monets it has and where that number comes from. The first two slices need no server and no AI: they add
facts about which museum owns which artists, and a distance search that runs in the browser. Later slices add search by
meaning ("a quiet house with gardens") and whole sentences. Trip planning gets its own spec, built on this one.

## Rationale Summary

### Core Problem

MuseumSpark finds museums by name, place and type. It cannot say what a museum owns or how far away it is. The data
cannot answer either question reliably today:

| Measured on 2026-12-28, in the 1,263 published museums | Result |
|---|---|
| Museums with a position | 1,256. Most were checked or set with Google Places |
| Museums whose main text or artist fields mention Monet | 23 |
| Museums matched by exact name to a Monet owner in Wikidata | 58 of 100 collections. The text of 45 never mentions him |
| Museums with `signature_artists` | 9. Two unrelated museums have the same list of five famous painters |
| Large collections not found in the dataset | Metropolitan Museum of Art, Museum of Modern Art, National Gallery of Art |

### Decision Summary

- **Facts decide who owns what.** Embeddings find text with a similar meaning. They cannot count paintings, and they
  would repeat an invented artist list with confidence. Ownership comes only from a named source.
- **Distance is calculated, never embedded.**
- **Ranking runs in the browser.** With about 1,300 museums this is instant. It keeps search working when ApiSpark is down
  (ADR 0003), and the visitor's position never has to leave the device.
- **ApiSpark does only what needs a secret key:** comparing the meaning of a query, and turning a sentence into filters.
- **AI fills in the filters; it never chooses or describes museums in the results.** The visitor sees and can change the filters.
- **No vector database.** A few thousand vectors fit in memory and can all be compared for each query (Principle III).
- **"Good" has a fixed meaning** that is shown to the visitor (FR-012), instead of a hidden score.

### Key Drivers

- An answer that sends someone 100 miles for a painting has to be right and say where it comes from.
- Google limits how long its positions may be stored, so search cannot be built on them.
- Every AI call costs money and public pages have no sign-in.

### Source Inputs

- `.devspark.work/specs/museums-api/spec.md`: the open question about Google data, and User Story 4 (nearby).
- `.devspark.work/specs/museumspark-members/spec.md`: FR-022, browsing does not depend on ApiSpark.
- `.knowledge/governance/constitution.md` principles I, II, III, IV, VII, VIII and IX; ADR 0003.
- Wikidata, queried on 2026-12-28: the 200 painters found in the most US museums give about 8,000 artist and museum
  pairs and 22,000 paintings.
- MuseumSpark `scripts/builders/build-location-data.py` and `reports/locations`: open replacements for the Google
  positions and addresses. 1,079 museums have an accepted position from OpenStreetMap, Wikidata or IMLS, 142 matches wait
  for a person, and 96 museums have no match. No museum uses them yet.

### External Contracts

- Wikidata Query Service: paintings with creator (`P170`), collection (`P195`) and inventory data. Wikidata is CC0.
- OpenStreetMap: ODbL, requires attribution and has share-alike terms for derived databases.
- `museum_id` keeps its meaning, as in the museums API spec.

### Reviewer Guidance

Check the definition of "good" (FR-012) and the open questions first. They decide what visitors see and what may be published.

## Minimum Sufficient Change

```yaml
minimum_sufficient_change:
  minimum_valuable_outcome: "A visitor picks an artist and a place and sees the nearest museums that own that artist's work, with the count and source."
  explicitly_not_required:
    - "Knowing whether a work is on display today"
    - "Drive times, routes or a map"
    - "Trip planning: museums along a route, or day plans (separate spec)"
    - "Suggestions based on a member's favorites or visits"
    - "Search by photo"
    - "A chat assistant"
    - "Accounts: search is public"
    - "Works that are not paintings, in the first version"
    - "Scheduled updates of the art facts"
  acceptable_manual_operations:
    - "The owner runs the art facts and position updates and reviews the report before publishing"
    - "The owner resolves collection names that do not match a museum"
    - "An administrator rebuilds the embeddings after a museum import"
```

## Clarifications

Open:

1. **Are OpenStreetMap positions acceptable?** Its share-alike terms may apply to the published position data.
   [NEEDS CLARIFICATION: product owner.] The default follows the existing location builder: OpenStreetMap first, then
   Wikidata, then IMLS, with the source of each position recorded and OpenStreetMap credited on the site.
2. **Which missing museums are added?** The dataset started from the Walker reciprocal list, which leaves out some of the
   largest museums. [NEEDS CLARIFICATION: product owner.] The default is to add every US and Canadian museum that owns
   at least 10 paintings by artists on the list, and to list them for approval first. The first run found 39 of them, in
   MuseumSpark `reports/art/review.csv`.
3. **How much may AI search cost?** [NEEDS CLARIFICATION: product owner.] The default is 500 paid calls a day for slices
   C and D together, separate from the limit for other AI features. After that, search continues without AI.

## User Scenarios & Testing

### User Story 1 - Trust what the site says about art (Priority: P1, slice A)

The owner builds a list of which museum owns works by which artist, each with a source.

**Why this priority**: Every other story gives wrong answers without it.

**Independent Test**: Build the list, then compare ten museums with their own online collections.

**Acceptance Scenarios**:

1. **Given** the Wikidata results, **When** the list is built, **Then** every collection is matched to a museum, marked as not covered with a reason, or reported as undecided.
2. **Given** two museums with similar names, such as the Portland museums in Oregon and Maine, **When** matched, **Then** a name alone is not enough and the place or website must agree.
3. **Given** an artist named only in AI-written text, **When** the list is built, **Then** no ownership is recorded.
4. **Given** a failed or incomplete download, **When** the list is built, **Then** the previous list stays and the reason is shown.

### User Story 2 - Find the closest museum with an artist (Priority: P1, slice B)

A visitor chooses an artist and a place and sees the nearest museums that own that artist's work.

**Why this priority**: It answers the question that started this work, without a server.

**Independent Test**: Choose Monet and Pittsburgh with ApiSpark stopped, and compare the order with a hand-made list.

**Acceptance Scenarios**:

1. **Given** Monet and Pittsburgh, **When** the visitor searches, **Then** museums that own a Monet are listed nearest first, each with its distance, the number of works and the source.
2. **Given** "strong collections only", **When** it is on, **Then** only strong collections are listed. If a museum with fewer works is closer, one line says so and links to it.
3. **Given** "Use my location", **When** the visitor allows it, **Then** distances are from there and no request contains the position.
4. **Given** the visitor refuses their location, **When** they return to the search, **Then** they can type a place instead and are not asked again.
5. **Given** a place name that exists in several states, **When** typed, **Then** the visitor chooses the right one.
6. **Given** an artist no museum owns, **When** searched, **Then** the page says so and does not show unrelated museums as matches.
7. **Given** a search, **When** its address is shared, **Then** it opens with the same artist and named place. A device position is never in the address.

### User Story 3 - Search by meaning (Priority: P2, slice C)

A visitor types what they are looking for, such as "quiet house museum with gardens", and finds museums whose text means that.

**Why this priority**: It covers questions that no filter fits, but it is less certain than facts.

**Independent Test**: Run the question set (FR-020) and compare the results with the agreed answers.

**Acceptance Scenarios**:

1. **Given** words that do not appear in a museum's text, **When** the meaning is close, **Then** the museum is found, with the passage that matched.
2. **Given** the exact name of a museum, **When** typed, **Then** that museum is first.
3. **Given** a search by meaning and a place, **When** combined, **Then** only matching museums are listed, nearest first.
4. **Given** ApiSpark is down or the daily limit is reached, **When** the visitor searches, **Then** search by name, artist and place still works and one line says that search by meaning is unavailable.

### User Story 4 - Ask in a sentence (Priority: P3, slice D)

A visitor types "closest to Pittsburgh with a good Monet" and sees the filters it was turned into.

**Why this priority**: It is the most natural way to ask, but it is a shortcut to the first three stories.

**Independent Test**: Run the sentences in the question set and compare the filters.

**Acceptance Scenarios**:

1. **Given** that sentence, **When** submitted, **Then** the filters show Monet, strong collections and Pittsburgh, and each can be removed or changed.
2. **Given** a sentence with a known artist and "near" a known place, **When** submitted, **Then** the browser reads it without AI.
3. **Given** a sentence that cannot be understood, **When** submitted, **Then** it is searched as plain text and the visitor is told.
4. **Given** text that tries to give the AI instructions, **When** submitted, **Then** the result is still only filters from the allowed list.

### Edge Cases

- **One collection, several museums:** the Fine Arts Museums of San Francisco own works shown at two addresses. Their
  works are listed for both museums, marked as shared, unless the source says where a work is.
- **Private collections and foundations without a museum** are marked as not covered.
- **Works "after", "attributed to" or "workshop of" an artist** are not counted.
- **Loans:** the owner is counted, not the borrower.
- **Artist names:** accents, first names and common other names find the same artist. Manet and Monet are never merged.
- **Museum without a position:** it is listed after the others with "distance unknown".
- **Closed museums** are left out of search by artist or distance.
- **Several museums at one address** all appear.
- **Places outside the US and Canada** give no match in the place list. A device position there still works.

## Requirements

### Functional Requirements

Slice A, data (MuseumSpark):

- **FR-001**: Each ownership record MUST have the museum ID, the artist's Wikidata ID and name, the number of paintings,
  up to five notable works, the source and the date it was read.
- **FR-002**: Records MUST come only from Wikidata, a museum's own website or a manual entry with a web address as its
  source. AI-written text and the existing `signature_artists` values MUST NOT be a source.
- **FR-003**: The first list MUST cover at least the 200 painters found in the most museums in the dataset.
- **FR-004**: Building the list MUST report undecided collection names with their number of works, largest first, and MUST
  keep manual matches between runs. A failed run MUST leave the previous list unchanged.
- **FR-005**: Every published position MUST have a recorded source that allows republishing. Positions that come only from
  Google MUST be replaced or removed.
- **FR-006**: `signature_artists` values without a source MUST be removed from the published data.

Slice B, search by artist and distance (MuseumSpark):

- **FR-007**: The site MUST let a visitor combine an artist, a place or their location, a largest distance and the
  existing filters.
- **FR-008**: Search by artist and distance MUST work without ApiSpark, and MUST NOT send the visitor's position anywhere
  or store it after the page closes.
- **FR-009**: The browser MUST ask for a location only after the visitor chooses "Use my location".
- **FR-010**: Place names MUST come from a file on the site with an open license, covering US and Canadian cities and towns.
- **FR-011**: Distances MUST be labelled as straight-line and shown in miles, with kilometres available.
- **FR-012**: A collection is **strong** for an artist when the museum owns at least 4 of the artist's paintings, or at
  least 10% of all the artist's paintings in the list. The page MUST explain this next to the filter.
- **FR-013**: Results MUST be sorted by distance when a place is given, otherwise by number of works. Ties are sorted by name.
- **FR-014**: Each result MUST show why it matched, with a link to the source, and the page MUST say that a work may not
  be on display.
- **FR-015**: The museum page MUST list the museum's artists from the same records.

Slice C, search by meaning (ApiSpark, then MuseumSpark):

- **FR-016**: ApiSpark MUST build embeddings for each museum in parts (summary, sections of the description, highlights),
  store them in the museum database with the model name and a hash of the text, and rebuild only parts that changed.
- **FR-017**: A search MUST combine words and meaning, and return museum IDs, a score and the matching passage. It MUST
  NOT accept or return positions.
- **FR-018**: A result below an agreed score MUST be left out, so that a poor match is not shown as an answer.
- **FR-019**: A passage written by AI MUST be labelled as such, as on museum pages.
- **FR-020**: Before slice C is planned, at least 50 real questions with agreed answers MUST be written down. They MUST
  cover artists, places, meaning, names, and questions with no good answer. Tests MUST report results against them, and a
  change of model MUST NOT ship if results get worse.

Slice D, sentences (ApiSpark, then MuseumSpark):

- **FR-021**: The AI's answer MUST be checked against a fixed form: artist, place name, strong only, museum type, largest
  distance and remaining text. Anything else MUST be dropped. Artists and places MUST be looked up in the site's lists.
- **FR-022**: The browser MUST first try to read the sentence itself, and call ApiSpark only when that fails.

Operation, slices C and D (ApiSpark):

- **FR-023**: The routes MUST be anonymous, change nothing that callers can see, and send the visitor's text in the request
  body, so that it does not reach web server logs. The text MUST NOT be logged and is limited to 300 characters.
- **FR-024**: Calls MUST be limited per address and by a daily limit of their own. Repeated questions MUST be answered
  from memory without another paid call.
- **FR-025**: The feature MUST be off until it is enabled in configuration. While it is off, over its limit or failing,
  it answers 503 or 429 and the rest of ApiSpark runs.
- **FR-026**: The site MUST tell visitors that text typed into the search box is processed by an AI provider, before slice C is on.
- **FR-027**: The OpenAPI contract MUST be agreed before implementation, and tests MUST check the served document against it.
- **FR-028**: Search MUST work with a keyboard and a screen reader, and on a 360-pixel-wide screen.

### Routes (slices C and D)

The contract, `.knowledge/system/contracts/museum-search.yaml`, will hold the details.

| Route | Method | Access | Slice |
|---|---|---|---|
| `/api/public/museums/search` | POST | Anonymous | C |
| `/api/public/museums/interpret` | POST | Anonymous | D |
| `/api/admin/museums/embeddings` | POST | Administrator | C |

Principle VIII describes `/api/public/*` as anonymous and read-only. These routes only read; POST is used to keep the
visitor's words out of addresses and logs. The plan has to record this in an ADR.

### Key Entities

- **Artist**: a Wikidata ID, a name and other names.
- **Holding**: one museum and one artist, with the number of works, notable works, source and date.
- **Collection match**: the decision that a collection in Wikidata is a museum in the dataset, or is not covered, and why.
- **Position**: latitude, longitude and the source they came from.
- **Text part**: one passage of a museum's text, with its embedding, the model name and a hash of the text.
- **Question**: a question with the answers a person agreed on, used to measure search.

**Domain invariant:** a holding shown to a visitor always has a source outside MuseumSpark that says the museum owns the work.

## Success Criteria

### Measurable Outcomes

- **SC-001**: For ten artists checked by hand, at least 95% of the holdings shown are confirmed by the museum's own
  website, and none belongs to a different museum with a similar name.
- **SC-002**: At least 95% of the listed artists' paintings in US and Canadian museum collections are matched to a museum
  or marked as not covered with a reason.
- **SC-003**: Every published position has an open source, and at least 95% of museums have a position.
- **SC-004**: With ApiSpark stopped, "Monet, Pittsburgh" and "Monet, Pittsburgh, strong only" give the agreed answers.
- **SC-005**: Search by artist and distance downloads at most 150 KB compressed beyond what the browse page loads today,
  and only when it is used. Results appear within 100 ms after that on a mid-range phone.
- **SC-006**: A recording of network traffic during "Use my location" contains no position.
- **SC-007**: In the question set, a correct museum is in the first five results for at least 85% of the questions that
  have one, and at least 80% of the questions with no good answer say so.
- **SC-008**: On the production server, 95% of searches by meaning are answered within 1 second.
- **SC-009**: A day at the full AI limit costs less than one US dollar, measured before slice D opens.

## Delivery

| Slice | Contains | Repository | Can ship alone |
|---|---|---|---|
| A | User Story 1: art facts, positions, missing museums | MuseumSpark | Yes. Museum pages gain an artist list |
| B | User Story 2 | MuseumSpark | Yes, after A |
| C | User Story 3 | ApiSpark, then MuseumSpark | Yes, after the question set |
| D | User Story 4 | ApiSpark, then MuseumSpark | Yes, after B and C |

- Slice A settles the Google question for positions in the museums API spec. Once it is live, the nearby route there
  (FR-007) can be built for other clients. MuseumSpark does not need it.
- Slice A adds museums, so an administrator has to run the museum import afterwards.
- After slice B, look at which questions it cannot answer before planning C. If few are left, stop there.
- Trip planning should be specified after B: museums along a route, day plans and drive times need the positions and
  holdings from A, and the trips from the accounts spec.

Status on 2026-12-28: the art facts of slice A are built in MuseumSpark. They cover 615 artists in 266 museums. About
a quarter of the paintings found belong to museums that are not in the dataset, so SC-002 waits for those museums. The positions still have to be moved into the museum records.

Slice B is built in MuseumSpark as the page `/search`. It uses the positions the site already publishes, most of them from
Google, so FR-005 is still open.

**Rolling back:** A and B are files on a static site, so publishing the previous version undoes them. C and D are turned
off in configuration, and the site returns to search by name, artist and place. Embeddings can be deleted and rebuilt.
