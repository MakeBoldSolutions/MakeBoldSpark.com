# PromptSpark page and navigation coverage

Scope: the existing `WebSpark.Portal` ASP.NET application under `/PromptSpark/*`.
The React review artifact and the standalone PromptSpark.Chat application are
separate products and are not substitutes for these Razor changes.

## Active HTML surfaces

| Controller / route group | Pages and view reuse |
| --- | --- |
| Home | Index (`/PromptSpark`), Chat, LearnMore, KitchenSink |
| Explorer | Index, Create, Details, SparkError on the Details error path |
| ChatCompletion | Index and PickDefinition selection, Variant; attribute routes `/PromptSpark/ChatCompletion` and `/PromptSpark/ChatCompletion/{id}/{slug}` |
| EnhancedChatCompletion | PickDefinition selection and Variant; attribute routes `/PromptSpark/EnhancedChat` and `/PromptSpark/EnhancedChat/{id}/{slug}` |
| DefinitionTypes | Index, Details, Edit (also Create), Delete confirmation, Refresh |
| Definitions | Index, Details, Edit (also Create), Delete confirmation, Refresh failure page; successful Refresh redirects to Details |
| UserPrompts | Index, Details, Edit, Delete confirmation; Refresh uses Details |
| Responses | Index, Details, Edit, Create, Delete confirmation |
| Workflow | Index, Details, AddNode, EditNode, Flowchart, Tree |
| Shared | Error, including inherited controller Error actions and chat failure paths |

Partials used by those pages are compiled and rendered separately where
possible. The map retains its already-refreshed dedicated layout.

## Navigation and action corrections

- Desktop and mobile navigation use the same menu configuration. Workflows,
  Enhanced Chat and Learn More are included alongside browsing, chat and the
  existing authenticated management links.
- Active highlighting uses the actual request path with a segment boundary,
  including attribute-routed Enhanced Chat URLs.
- Breadcrumb links use MVC URL generation instead of assuming that a
  controller class name is its URL prefix.
- Definition selection links target the existing Index action, not a
  nonexistent PickDefinition action.
- Workflow JSON export targets the existing GetWorkflowData action with a
  download attribute. Unsupported workflow import/create/duplicate/export-all
  placeholder controls are no longer offered as working actions.
- Existing destructive operations have proper confirmation views wherever
  their existing GET actions return a confirmation model.
- Response Create uses actual DTO fields and the matching server binding
  whitelist; positive linked IDs and valid enum values are checked before
  calling persistence.
- Connection diagnostic buttons check the actual Enhanced Chat health GET
  and report **server reachability**, not a fictitious SignalR round trip.
- KitchenSink demonstration navigation links now lead to existing pages.
- Scoped shell overrides neutralize the legacy base stylesheet's globally fixed
  semantic headers/footers, so nested page headers and the footer retain their
  natural heights. Responsive checks use the actual compiled CSS bundles.

## Non-HTML and legacy routes

JSON/API actions, chat send/reset actions and write endpoints do not have
independent page layouts. Their routes and current authorization are preserved.
The existing `admin` navigation designation means authenticated visibility in
this application's implementation; this refresh does not introduce new role
restrictions.

Workflow DeleteNode is a pre-existing destructive GET that redirects after
deletion; its old confirmation template is not returned by that action.
Refresh GETs can invoke services. Neither kind of endpoint is invoked against
real data during validation, and changing their write policy is outside this
visual/navigation refresh.

These full-page templates have no current controller view target and are
categorized as supplemental, not claimed as active routes:
ChatCompletion/Enhanced; Home/Privacy, PageDisplay and TestOnPageNavigation;
Workflow/DeleteNode; Shared/NotFound.

## Verification boundary

Run `node smoke.mjs` to compile the actual linked Razor templates and render
fixtures for the scoped pages, navigation, forms and partials. Run the
ResponseController.Tests console project to verify the actual production
Response Create action with a recording service, including invalid input and
authorization/antiforgery metadata. See README for commands and explicit
test-only dependencies.

This is not a full Portal build or a live backend/authentication/AI integration
test. The local repository export is partial; the existing full-application
dependencies and frontend build must still be available when rebuilding the
branch locally. No merge or deployment is performed.