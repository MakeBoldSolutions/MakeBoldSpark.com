# ADR 0017: Keep legacy read APIs and demo-site chat public

## Status

Accepted (2026-12-15).

## Context

WebSpark served its recipe, CMS and prompt-variant reads without sign-in, and its chat hub was open.
Published sites depend on both: Mechanics of Motherhood and Texecon read the APIs at build time, and
BootstrapSpark and TailwindSpark use the variant list and chat from the browser. The first import into
ApiSpark required Admin for all of them, which would break those sites when WebSpark is retired.

## Decision

- GET actions under `/api/recipespark`, `/api/webcms` and `/api/promptspark/variant` are anonymous, at their
  original addresses and in their original format. Unapproved recipes are returned to administrators only.
- `/chatHub` is anonymous. Cross-origin browser access is limited to the configured demo sites.
- All writes, the management screens and `/promptSparkHub` still require Admin.

## Consequences

- These routes are public but sit outside the `/api/public/*` category in constitution Principle VIII.
  The constitution has not been amended; that needs the author's approval.
- The origin list stops other websites' pages, not scripts. Chat use is bounded by the shared daily model budget.
- New public consumers should use `/api/public/*`.
