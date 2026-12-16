# PromptSpark Razor render verification

This isolated .NET 11 MVC fixture host is read-only. It links the real `Areas/PromptSpark/Views/**/*.cshtml` templates and available PromptSpark DTO, workflow, response-service, ErrorViewModel, and ApplicationStatus source files; it does not copy or edit production Razor, controller, CSS, or root configuration files. Fixture controllers expose GET render routes for active non-partial PromptSpark area pages, supplemental routes for legacy/orphan views, and dedicated GET routes for otherwise unreferenced partial templates. The real PromptSpark navigation JSON and Portal `wwwroot` files (including `webspark.min.css`, `PromptSpark.min.css`, `brand-refresh.css`, and `promptspark-workspace.css`) are used directly.

Run the build and HTTP smoke checks from this folder:

```sh
node smoke.mjs
```

The runner compiles linked Razor templates, serves synthetic in-memory fixture models, asserts HTTP 200/nonempty/error-free output for each target, checks authenticated desktop/mobile navigation and active markers, selected form/link contracts, stylesheet availability and order, and saves rendered HTML plus `report.json` under `rendered/` for inspection. No POST handler, database, AI, external service, production controller, sign-in flow, or secret is used. The host assigns a fictional authenticated principal to each fixture request solely to evaluate existing signed-in rendering conditions.

Explorer checks also reject the old card composition, require its dedicated library
stylesheet, and render both empty-library and load-error scenarios. The runner invokes
`explorer-client.test.mjs` against the actual rendered inline script with minimal DOM
adapters to verify search, format/recent filters, counts, clear/reset, no-match state,
and restoration of CSS grid display. These are client contract tests, not a browser
or live-service test. Visual checks must use the real compiled base/area CSS bundles.

## Response controller and SQLite persistence checks

Run the separate direct-invocation contract harness with:

```sh
dotnet run --project ResponseController.Tests/ResponseController.Tests.csproj
```

It compiles the actual ResponsesController, PromptSparkBaseController, ResponseService, GPTDbContext, entities, mapper, DTOs, and ErrorViewModel. Reflection and recording-service checks verify authorization, POST, antiforgery, binding, and rejected input. Additional checks use the production service with a real, ephemeral SQLite database and production EF relationships: creation maps valid references and metadata, unknown references redisplay field errors, edits preserve keys/metadata, deletion removes only the response even when its ID collides with an unrelated prompt, and missing records return 404. No production database, AI provider, or application secret is accessed. This is direct action invocation and service integration, not a full HTTP authentication test.

## Test-only support types and source-export limitations

Some Portal/shared dependencies remain absent from this source export:

- `DefinitionDto`, `DefinitionResponseDto`, `DefinitionTypeDto` (the authentic `OutputType` declaration), `UserPromptDto`, `Workflow`, `Node`, `Answer`, `EditNodeViewModel`, `IResponseService`, `ErrorViewModel`, and `ApplicationStatus` are linked from their actual source files.
- `BuildVersion` and `ServiceStatus` are minimal compile-only types because those dependencies of the actual `ApplicationStatus` source are not exported. The namespace-only `PromptSpark.Domain.Models.OpenAI` import, `Truncate`/`ContentToString` Razor helpers, and two Meta partials are also test-only compile/render support; they are not substitutes for production services or behavior.

The Razor harness verifies compilation and fixture rendering of linked actual templates; the controller harness verifies response CRUD contracts and real SQLite persistence. Neither is a full HTTP/authentication or AI integration test. The active `.github/workflows/promptspark-regression.yml` runs the complete Portal build, both harnesses, and workflow unit/browser tests on PRs targeting main.
