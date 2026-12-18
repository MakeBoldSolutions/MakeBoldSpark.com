# WebSpark / ApiSpark dependency review

Reviewed December 17, 2026 across the 11 repositories in `C:\NUGET`, with read-only public HTTP checks. Intended backend: `https://makeboldspark.com`; legacy backend: `https://web.makeboldspark.com`.

## Main finding: production has not completed the consolidation

The live ApiSpark health response identifies source revision **`ecdf50a633742e15fe6d2314e8314ecf99aac50b`**, whose local Git commit is dated **October 11, 2026**, before the WebSpark consolidation. The current local ApiSpark HEAD is `51961be`. Its `Program.cs` registers the imported modules at line 185 and maps them at line 465, but those compatibility routes are absent from the live root-domain host.

| Route | `makeboldspark.com` | `web.makeboldspark.com` |
| --- | --- | --- |
| `/` | 200, ApiSpark landing page | 200, WebSpark application; no redirect to the root domain |
| `/api/WebCMS/websites/1` | **404** | **200**, JSON |
| `/api/recipespark/categories` | **404** | **200**, JSON |
| `/api/PromptSpark/Variant` | **404** | **200**, 37 variants |
| `/chatHub` with a plain GET | **404** | 400, consistent with a SignalR endpoint requiring a connection ID |

Additional root-domain checks: `/api/WebCMS/websites/2`, `/api/recipespark/recipes?pageNumber=1&pageSize=1` and `/AsyncSpark` return **404**. `/api/health` and the existing `/api/public/recipes` return **200**. The root-domain host is running, but its old compatibility surface is missing. The plain hub GET does not establish or test a chat session.

Do not redirect or retire the old host until the consolidated ApiSpark deployment and its data have been accepted. Changing client URL strings alone cannot resolve the missing routes.

## Remaining old-host references that affect users

| Location | Evidence | Effect |
| --- | --- | --- |
| ApiSpark site catalog | `ApiSpark/src/MakeBoldSpark.Api/wwwroot/subsites.json:632` and `:663` | The active `web` entry and its `links.site` still advertise `https://web.makeboldspark.com`. The live `https://makeboldspark.com/subsites.json` also contains that address. |
| TailwindSpark project catalog | `TailwindSpark/apps/demo-app/public/data/projects.json:436` | The MakeBoldSpark project card still links to WebSpark. Confirmed in the published `https://tailwind.makeboldspark.com/data/projects.json`. |
| ApiSpark imported footer | `ApiSpark/src/MakeBoldSpark.Portal/Views/Shared/Sections/Footer/_footer.cshtml:100` | The migrated portal footer still links to WebSpark. Publishing the consolidated application without correcting it would retain that link. The original WebSpark footer has the equivalent link at line 95. |
| Texecon content snapshot | `Texecon/client/src/data/fetch-report.json:2` and `:5` | The checked-in content report records a successful fetch from WebSpark on **December 7, 2026**. Current fetch code targets ApiSpark, but a failed request can silently retain the existing cached content. |

TailwindSpark reads its same-origin saved catalog in production (`src/types/projects-api.ts:271`), and its explicit refresh script downloads `https://makeboldspark.com/subsites.json` (`scripts/sync-projects-data.mjs:8`). Correct the upstream ApiSpark catalog before refreshing the Tailwind snapshot, otherwise the old link will be imported again.

## Sites whose current source already targets ApiSpark

| Site | Current dependency | Review result |
| --- | --- | --- |
| BootstrapSpark | `src/config/env.ts:4` uses root-domain `/chatHub`; `src/components/VariantList.tsx:26` uses root-domain variants; `WeatherForecast.tsx:64` uses the root-domain async weather API | Source already moved. The initial published main bundle contains the root-domain address and no old WebSpark address. Chat/variant dependencies are affected by the missing live compatibility routes. |
| TailwindSpark | `apps/demo-app/src/types/chat-api.ts:104` and `:159`; `weather-api.ts:166` | Chat and weather configuration uses the root domain. Its remaining confirmed old-host use is the project-card link described above. |
| Texecon | `scripts/fetch-content.js:15` and `scripts/refresh-content.js:28` use root-domain `/api/WebCMS/websites/1` | Source already moved; the live endpoint is 404. `fetch-content.js:88` catches failures and uses the existing `texecon-content.json` cache at line 99. Its deployment workflow runs the fetch at `.github/workflows/deploy.yml:90`, so a successful build can still ship old content. |
| Mechanics of Motherhood | `scripts/fetch-data.js:14-15` defaults to root-domain RecipeSpark and WebCMS APIs; `.env.example` agrees | Source already moved. The workflow can override both bases through GitHub repository variables at `.github/workflows/deploy.yml:58-59`. Those remote variable values were not inspected. Both default route families currently return 404 on ApiSpark. |
| ShareSmallBiz | `ShareSmallBiz.Portal/appsettings.json:6` sets `Chat:HubUrl` to root-domain `/chatHub` | Source already moved. The chat view uses the configured URL at `Views/Chat/Index.cshtml:7` and `:268`. The live root-domain hub route is missing; deployment-specific server settings were not inspected. |
| DemoSite | `DemoSite.Web/Modules/Chat/ChatCompletionClient.cs:9` derives the integration endpoint from `ApiSpark:BaseUrl` | No hardcoded legacy backend URL found. Checked-in defaults at `DemoSite.Web/appsettings.json:40` disable LLM integration and leave the backend address empty; enabling it requires the configured ApiSpark base URL and integration key. Production overrides were not inspected. |
| SupportSpark / NuGet | No active reference to the old host found in the reviewed application source | No direct old-host API dependency identified. |
| github-stats-spark | Scraped repository README snapshots mention the old host | Metadata/history links were found in `data/users/markhazleton/repos/WebSpark.json`, `markhazleton.json` and `AsyncSpark.json`; these are not backend API configuration. |

No old WebSpark hostname override was found in the four local .NET hosts' user-secrets files. A targeted local `.env*` search found no match outside inaccessible pytest temporary directories.

## Lower-impact references

- `TailwindSpark/apps/demo-app/src/types/projects-api.test.ts:65` and `:73` use the old address as fixture data.
- The original `WebSpark/README.md`, its AsyncSpark README, and the original/imported NASA smoke-script examples still name the legacy deployment.
- `DemoSite/docs/inventory/IIS-sites.csv`, its Cloudflare inventory and management-handoff artifacts are historical deployment records.
- The local ignored `Texecon/target/` HTML output contains an old-host `dns-prefetch` hint. The checked live Texecon homepage no longer contains that address. Regenerate output after the backend/content refresh instead of editing generated pages.
- Historical DevSpark work, archives and coverage reports were excluded from actionable dependency findings.

## Recommended order

1. Publish the consolidated ApiSpark application and reconcile its persistent CMS, identity, recipe, prompt and trivia data using its existing publish/consolidation procedure.
2. Verify the compatibility API reads, permitted cross-origin chat connections and management routes on **`makeboldspark.com`**. Existing `/api/public/*` health alone is insufficient.
3. Correct the old-host ApiSpark catalog entry and imported footer, then refresh and publish TailwindSpark's project catalog.
4. Refresh Texecon and Mechanics of Motherhood content against ApiSpark; verify the MoM GitHub base-URL variables. Validate BootstrapSpark, TailwindSpark and ShareSmallBiz chat against the root-domain hub.
5. Accept the replacement before adding old-host redirects and retiring WebSpark. Account for the consolidation's demo routes that belong on DemoSite rather than blindly preserving every old path on ApiSpark.

## Evidence and limits

- Public HTTP response metadata and hashes: `C:\NUGET\.webspark-review\live-audit.json` and `C:\NUGET\.webspark-review\live-chunks-and-routes.json` (local evidence).
- Live HTML and directly referenced JavaScript were inspected. A subsequent attempt to enumerate lazy-loaded bundles hit connection resets on three static-site hosts, so this was not an exhaustive browser/session audit.
- No production access logs were reviewed; this identifies configured dependencies and observed responses, not request volumes or all external consumers.
- No application source, DNS, deployment or server settings were changed during this review.
