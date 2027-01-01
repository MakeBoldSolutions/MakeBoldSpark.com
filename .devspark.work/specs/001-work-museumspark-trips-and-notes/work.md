# MuseumSpark trips and notes

**Status**: In Progress

The ApiSpark part of MuseumSpark's "Trips and notes in an account". Requirements: `.devspark.work/specs/museumspark-members/spec.md`, User Story 5. Decisions: ADR 0022.
Contract: `museumspark-members.yaml` 1.2.0. The plan for both parts is in the MuseumSpark repository, `.devspark.work/specs/012-work-ps-003-trips-and/work.md`.

**Built**: storage, routes and tests. **After the merge**: install on the server, check that `/api/members/museumspark/plan` answers 401, and test a restore (SC-007), before
the MuseumSpark part goes live.
