# Workflow explorer regression checks

Run from this directory:

```sh
npm ci
npx playwright install chromium
npm test
```

Requires Node 24 and the .NET 11 SDK. On Linux CI, use
`npx playwright install --with-deps chromium`. A preinstalled Chromium can be
selected with `PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH`.

`npm run test:unit` runs dependency-free Node tests for the shipped JavaScript's
validation, ID normalization, graph layout and edge references.
`npm run test:browser` builds/starts a read-only .NET test host and runs Chromium
assertions for navigation, search, safe text, loading/error/empty states,
refresh/retry, and desktop/402px/320px Fit and Reset.

## What is real and what is isolated

- The host **compiles the production Flowchart.cshtml through a linked Content
  item** and serves the production CSS and JavaScript without copying them.
  Razor URL generation, filename escaping, tag helpers, asset versioning and
  the existing area route are exercised.
- The first browser test and graph smoke test read the repository's actual
  `WebSpark.Portal/wwwroot/workflows/chatassistant.json`. Other browser tests
  intercept the data response with deterministic fixtures.
- The test host's controller is an intentionally small, read-only adapter.
  It is **not** the production WorkflowController, full WebSpark layout,
  authentication, editor, persistence or chat runtime. Those are unchanged.
  No application secrets, database or AI provider is required.
- The unit loader adds a test-only hook inside the shipped script's outer IIFE
  in a Node VM. It does not copy algorithms or expose production globals.

The suite is separate from the existing MSTest application tests because it
must drive JavaScript in a real browser without restoring the Portal's entire
application dependency graph or running its asset build.

## Enabling CI

The active `.github/workflows/promptspark-regression.yml` runs the complete Portal
and asset build, Razor render checks, controller/SQLite persistence checks, and
this suite on pull requests targeting main and pushes to main/the current design
branch. `ci/workflow-explorer-tests.yml` remains an optional standalone template;
it is not the installed workflow. Manual dispatch becomes available when the
active workflow is present on the default branch.

Pushing workflow changes requires an appropriately authorized GitHub connection.
Local installation does not establish that a remote run has passed; verify the
new check on the PR after pushing.

The active workflow retains browser screenshots/traces and rendered HTML on
failure. Tests exit nonzero when an assertion fails. Require the
`build-and-regression` job through branch protection where the repository plan
supports it. The current private repository returned HTTP 403 when protection
was queried; enforcement cannot be assumed.
