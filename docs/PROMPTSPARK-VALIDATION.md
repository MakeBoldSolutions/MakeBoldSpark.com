# PromptSpark validation — December 14, 2026

Validation ran locally under C:/NUGET with synthetic databases, principals and model transports. No production data, deployment or paid model calls were used. This is follow-up verification of the approved WebSpark consolidation, including a routing correction within that scope.

The real ApiSpark host exposed a missing area-prefixed definition-type refresh route. Both GET confirmation and POST execution now accept `/PromptSpark/DefinitionTypes/Refresh/{id}` while retaining `/DefinitionTypes/Refresh/{id}`. Both remain protected by the management policy and antiforgery checks.

The extended real-cookie integration test checks the PromptSpark landing page, definition/type/user-prompt/response lists, workflow list/detail/tree/flowchart/data, basic/enhanced chat selection and all refresh confirmations. It verifies that refresh POSTs without CSRF fail before model execution. A temporary SQLite prompt database isolates these checks from actual saved definitions. The test passes along with the existing JWT/cookie isolation and management API CSRF checks.

Results:

- Broader portal regression: 410 passed, 4 existing skips. The separately named 90-second TotalDeadline case was excluded in this follow-up; it passed in the prior full migration run. The final routing correction was then verified by the extended real-host tests in Release.

- Real-host admin-cookie integration and scoped-token tests: 2 passed.
- Razor fixture harness: 40 active templates plus 6 supplemental templates, 48 full-view routes and 8 partial routes passed.
- Workflow JavaScript: 25 passed; Chrome workflow/streaming/error/viewport tests: 16 passed.
- Standalone response-controller / SQLite persistence harness: 42 checks passed.
- DemoSite guided chat, optional backend client and module integration checks: 56 passed.

Logs are in ApiSpark/artifacts/promptspark-*.log and DemoSite/artifacts/promptspark-validation.log. The broader imported regression run is recorded in ApiSpark/artifacts/promptspark-validation.log. Live provider credentials, real saved prompt content and production browser sign-in remain deployment acceptance checks. Existing warning debt is unchanged.
