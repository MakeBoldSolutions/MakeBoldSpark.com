# ADR 0020: SupportSpark member accounts

## Status

Proposed (2026-12-26). Needs author approval, together with constitution amendment 2.1.0.

## Context

SupportSpark (`support.makeboldspark.com`) is a static site. Until now it was a demo: accounts, updates and replies lived
in the visitor's own browser. To be used by real people it needs a server, accounts and shared storage. Principle VII asks
for one backend, so the API belongs here, but no route category allows a signed-in person who is not an administrator.

People write about illness and hardship, so the data is more sensitive than anything else ApiSpark holds.

## Decision

**Routes.** A new category, `/api/members/<app>/*`, serves signed-in members of one app. `/api/members/<app>/auth/*` is
anonymous, for account requests and sign-in only. The contract is `system/contracts/supportspark.yaml`.

**Separate store.** Accounts, updates, replies, relationships, reports and pictures are in their own SQLite database
(`ConnectionStrings:SupportSpark`) with its own context and migrations. Pictures are stored in the database, not in a
folder, so one file is backed up and deleting an account cannot leave pictures behind.

**Separate accounts.** Members are not CMS authors or portal users. A member session is accepted only by the
`SupportSparkMember` policy, and an administrator token is not accepted there.

**Sessions, not tokens.** The browser holds a random value in a cookie (`HttpOnly`, `Secure`, `SameSite=Strict`, limited to
`/api/members/supportspark`). The database holds only its SHA-256 hash. Blocking an account, changing a password or
deleting an account ends its sessions at once, which a signed token could not do. The two sites share the registrable
domain `makeboldspark.com`, so the cookie is same-site.

**Cross-site requests.** Sibling sites on `makeboldspark.com` are also same-site, so the cookie alone is not enough. Every
request that changes something must carry an allowed `Origin`. CORS allows only that origin, with credentials.

**Approval.** Anyone can ask for an account; it cannot sign in until an administrator approves it. This replaces email
verification while no email is sent.

**No email yet.** Invitations appear when the invited person signs in. An administrator creates a one-time code, valid for
24 hours, for a forgotten password.

**Nothing is disclosed about who has an account.** Account requests, invitations and failed sign-ins answer the same way
whether or not the address is known.

**Off by default.** `SupportSpark:Enabled` is `false`; every member route then answers 503. When it is on, start-up applies
pending migrations to the SupportSpark database only. A failure there is logged and leaves the rest of ApiSpark running.

## Rules

- Only the owner and accepted supporters can read an update. Support is one-way: accepting an invitation lets the
  supporter read the member's updates, not the reverse.
- The invited person accepts or declines. A declined invitation cannot be sent again unless that person changes it.
- An owner can delete an update; an owner or an author can delete a reply. Deleting an account deletes everything it wrote.
- A report keeps a copy of the reported text until an administrator resolves it, so deleting a reply does not hide it.
  Administrators see reported text and how many pictures it had, not the pictures; there is no route to browse updates.
- Pictures are recognized by their content, not their name, and limited to 5 MB each and 500 per member. The site
  re-encodes photos before upload, which removes the location that phones store in them.
- Request logs for these routes leave out the member and the record number.

## Alternatives rejected

- **Reuse portal Identity.** One mistake in a role check would let a member reach management pages.
- **JWT in the browser.** It cannot be revoked, and script on the page can read it.
- **Run SupportSpark's Express server.** A second backend to host, secure and back up (Principle VII).

## Consequences

- Before accounts open to people the administrator does not know, email is needed to prove an address.
- Sign-in limits per address use the connection's IP, which can be shared behind a proxy, so they are generous. Guessing is
  held back by a limit per account.
- The database must be included in backups. Backups keep deleted content until they expire.

## Migration plan for amendment 2.1.0

It adds a category and changes no existing route, policy or client. Reviewers check that new member routes name their own
policy, session and store.
