# WebSpark local verification — December 14, 2026

Local implementation completed on branch `010-webspark-consolidation`. All commands ran under C:/NUGET. Nothing was deployed, pushed, published or archived; no production database or paid model request was used.

| Check | Result |
|---|---|
| ApiSpark solution regression | 642 passed, 4 existing skips (231 existing API + 411 imported portal) |
| DemoSite solution regression | 700 passed, 3 opt-in live NASA tests skipped |
| Final workflow/real-cookie boundary checks after the final path guard | 4 passed |
| Standalone response controller / real SQLite harness | 42 checks passed |
| Authentic Razor rendering | 40 active templates + 6 supplemental, 48 full-view GETs and 8 partials passed |
| Workflow JS tests | 25 passed |
| Workflow Chrome tests | 16 passed, including narrow viewport, error/retry, streaming and HTML response rejection |
| Release publish | ApiSpark and DemoSite passed; no SQLite files in either output |
| Published assets | ApiSpark Portal assembly and /portal/css assets present; DemoSite catalog contains 2 projects / 31 classes |
| Repository independence | Inspected 22 ApiSpark and 11 DemoSite project references; all targets exist within their own repository |
| DemoSite provider boundary | No direct OpenAI endpoint, chat/completions path or OPENAI_API_KEY setting in active C# |
| Data rehearsal | Eight new stores verified; repeated preparation and synthetic copied recipe/account/role/prompt/session checks passed; unknown unbaselined tables rejected |

Logs/TRX and publish outputs are in each repository's ignored `artifacts/webspark-migration/` directory. API full regression is `final-tests.log`, with separate Razor, SQLite and workflow logs. Final focused verification is `final-focused.log`. DemoSite uses `final-tests.log` and `publish.log`. Imported warning debt remains (nullable/XML documentation/analyzer warnings); builds and tests have no errors. CI now includes the standalone harnesses; remote Linux CI has not been executed in this session.

The four retained imported skips cover earlier API-key expiry/inactive cases and older time-based rate/expiry tests. Active tests additionally exercise the session quota and expired-session rejection deterministically. NASA live contract checks stay opt-in.

Security verification covers real Identity cookie access, CSRF rejection/acceptance, unchanged default JWT authentication, protected imported CMS reads/writes, integration scope rejection, backend-owned model settings, output budget, provider concurrency/day budget, and conversation ownership. Persistence checks retain destination Version concurrency, image foreign keys, cancellation safety and copied role/session identities.

Production acceptance is separate: reconcile actual divergent CMS/recipe snapshots on copies, verify owner recovery/2FA/SMTP and persistent Data Protection settings, configure narrow expiring integration credentials and model/provider budgets, deploy candidates and validate real workflows before traffic cutover or legacy retirement. See [operations and rollback](WEBSPARK-CONSOLIDATION.md).
