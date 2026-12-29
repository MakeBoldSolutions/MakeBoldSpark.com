# Publish checklist

Use this to publish ApiSpark to `makeboldspark.com` for the first time since the WebSpark consolidation. The background and the full settings list are in [WebSpark consolidation](WEBSPARK-CONSOLIDATION.md).

**Why this release needs server changes:** the live version (`ecdf50a`, .NET 10) had its database paths in `appsettings.json`. This version does not. Without the settings below it starts, but recipes, CMS and Family Memories return errors because it opens empty databases inside the app folder.

The example paths use `C:\websites\makeboldspark`, the data folder named in the old settings file. Confirm it on the server first.

## Where each site is published

**Copied to the Azure VM by hand.** These run in IIS on the Windows VM. Pushing to `main` does not update them: build a publish ZIP, copy it over by remote desktop, and switch the IIS site to it.

| Repo | Site | For this move |
|---|---|---|
| MakeBoldSpark.com (ApiSpark) | `makeboldspark.com` | Publish first, steps 1 to 6 |
| demo (DemoSite) | `demo.makeboldspark.com` | Publish second, step 7. The live version does not have the demos moved from WebSpark |
| ShareSmallBiz.com | `sharesmallbiz.com` | Already changed on `main`. Publish last, step 8 |
| WebSpark | `web.makeboldspark.com` | Nothing to publish. Turn off last, step 9 |

**Published automatically by a push to `main`.** The four sites that used WebSpark already point at ApiSpark (merged December 16, 2026).

| Repo | Site | Host | For this move |
|---|---|---|---|
| BootstrapSpark | `bootstrap.makeboldspark.com` | Azure Static Web Apps | Merged. Finish in step 8 |
| TailwindSpark | `tailwind.makeboldspark.com` | GitHub Pages | Merged. Finish in step 8 |
| Texecon | `texecon.com` | GitHub Pages | Merged. Finish in step 8 |
| MechanicsOfMotherhood | `mechanicsofmotherhood.com` | GitHub Pages | Merged. Finish in step 8 |
| SupportSpark | `support.makeboldspark.com` | GitHub Pages | No change needed. It does not use WebSpark |
| github-stats-spark | `github-stats.makeboldspark.com` | GitHub Pages | No change needed. Publishes on dashboard changes and data updates |
| NuGet | `nuget.makeboldspark.com` | GitHub Pages | No change needed. Packages are released separately, by version tag |

For BootstrapSpark, opening a pull request into `main` also starts its Azure workflow.

This covers the repos involved in the move. The VM also runs other sites, which are listed in the platform catalog in the private DemoSite repo.

## 1. Before you start

- [ ] CI has passed on the `main` commit you are publishing.
- [ ] You know where the live app folder and the live database are.
- [ ] The VM has the .NET 11 runtime: `dotnet --list-runtimes` shows `Microsoft.AspNetCore.App 11.x`. DemoSite already runs on .NET 11 there, so it should. If not, install the .NET 11 Hosting Bundle and restart IIS, which briefly interrupts every site on the VM.
- [ ] The IIS WebSocket Protocol feature is on. Chat falls back to a slower connection without it.
- [ ] Publish soon. Until step 6 passes, chat on BootstrapSpark and TailwindSpark does not work, and Texecon and Mechanics of Motherhood show their last saved content.
- [ ] Do not publish a new ShareSmallBiz.com package until step 6 passes. Its chat now uses ApiSpark.

## 2. Back up

Stop the site first, so the database files are complete.

- [ ] Copy the whole live app folder.
- [ ] Copy the live database, including any `-wal` and `-shm` files beside it.
- [ ] Write down the current server settings. Keep secrets in a password manager, not in a file.

## 3. Copy the WebSpark data

Create a permanent folder outside the app folder, such as `C:\websites\makeboldspark\webspark`. The site's account needs read and write access to it.

First check whether anyone has changed accounts, prompts, trivia or chats on the live WebSpark site since these copies were made. If so, start from its current databases instead and follow [Prepare data on copies](WEBSPARK-CONSOLIDATION.md#prepare-data-on-copies).

Stop the local ApiSpark app, then copy these from `src\MakeBoldSpark.Api\Data\WebSpark` to the VM:

- [ ] `identity.db`: PromptSpark and admin accounts
- [ ] `prompts.db`: includes the 37 prompts with their new workloads
- [ ] `trivia.db`
- [ ] `jshow.db`
- [ ] `recipe-chat.db`
- [ ] `workflows` folder

Also copy the trivia shows from the local `C:\websites\makeboldspark\JShow` folder into a `jshow` folder there. This is optional: without it, the site lists only the shows already in `jshow.db`.

Do not copy the `prompts.before-*.db` files, which are local backups. Do not replace the live `makeboldspark.db` with the local one.

## 4. Set the server settings

Set these as environment variables on the site's IIS app pool. Do not put them in the published `web.config`, because the next publish overwrites it.

Required:

```text
ASPNETCORE_ENVIRONMENT=Production
Jwt__SigningKey=<keep the live value>
ConnectionStrings__DefaultConnection=Data Source=C:\websites\makeboldspark\makeboldspark.db
ConnectionStrings__MakeBoldSparkConnection=Data Source=C:\websites\makeboldspark\makeboldspark.db
ConnectionStrings__RecipeConnection=Data Source=C:\websites\makeboldspark\makeboldspark.db
WebSpark__DataRoot=C:\websites\makeboldspark\webspark
```

- All three connection strings point to the same file, because the live site keeps its articles, CMS and recipes in one database.
- If the live site uses `Jwt__Authority` and `Jwt__Audience` instead of a signing key, keep those. The app does not start without one or the other.
- Leave `Database__ApplyMigrationsOnStartup` and `Database__SeedOnStartup` unset. This release makes no table changes to the live database.

Needed for specific features:

| Feature | Settings |
|---|---|
| Chat and AI replies | `OPENAI_API_KEY`, `Llm__Enabled=true` |
| Daily AI limits, shared by every site | `Llm__DailyRequestLimit` (default 200), `Llm__DailyConversationLimit` (default 20, counted inside the first) |
| BootstrapSpark and TailwindSpark weather | `OpenWeatherMapApiKey` |
| DemoSite AI features | `Llm__ServiceKeys__0__Name`, `Llm__ServiceKeys__0__Hash` (see step 7) |
| Password recovery email | `Identity__Email__SmtpHost`, `__Port`, `__From`, `__Username`, `__Password` |
| Logs outside the app folder | `MakeBoldSpark__LogFilePath`, such as `C:\websites\makeboldspark\logs\apispark-.txt` |

- [ ] Set a spending limit on the OpenAI account. The daily limits reset whenever the app restarts.
- [ ] Set the app pool's Enable 32-Bit Applications to False. The package is for 64-bit Windows only.
- [ ] Set the app pool's Load User Profile to True. Otherwise a restart can sign administrators out.

## 5. Publish

In PowerShell 7, from the private DemoSite repo:

```powershell
./eng/publish-vm.ps1 -Site ApiSpark
```

This builds the pushed `main` and saves `ApiSpark.zip` in a new dated folder under `C:\NUGET\DemoSite\artifacts\vm-publish`. It stops if the package contains a database or is missing files. The same script builds DemoSite and ShareSmallBiz for steps 7 and 8.

- [ ] The script shows `Ready` and CI `passed`, with the commit you expect.
- [ ] Copy `ApiSpark.zip` to the VM by remote desktop and extract it to a new release folder beside the current one. `web.config` must be at the top of that folder.
- [ ] Give the site's app pool account read access to the new folder.
- [ ] Stop the site, point its physical path at the new folder, then start it. Leave the old release folder and the data folders alone.

## 6. Check the live site

```powershell
$site = 'https://makeboldspark.com'
'/api/health', '/api/public/recipes', '/api/public/makeboldspark/domains', '/api/public/family-memories',
'/api/webcms/websites', '/api/recipespark/recipes', '/api/promptspark/variant',
'/TriviaSpark/JShowMain', '/Identity/Account/Login', '/cms', '/recipes/' | ForEach-Object {
    '{0} {1}' -f (Invoke-WebRequest "$site$_" -SkipHttpErrorCheck).StatusCode, $_
}
(Invoke-RestMethod "$site/api/public/recipes").Count
Invoke-RestMethod "$site/api/async-demo/weather/with-timeout?location=Dallas" | Select-Object success, errorMessage
```

- [ ] Every address returns 200. `/api/health` shows the commit you published.
- [ ] The recipe count matches the live count from before (84 on December 16, 2026).
- [ ] Weather returns `success: True`.
- [ ] You can sign in at `/cms/login`, `/recipes/` and `/Identity/Account/Login`, and open `/PromptSpark`.
- [ ] Anonymous visitors to `/RecipeSpark` and `/PromptSpark` are sent to the sign-in page.

**If something is wrong, roll back:** stop the site, point it back at the old release folder, restore the old settings, and start it. Restore the database backup only if data was damaged, because that loses any edits made since.

## 7. Publish and connect DemoSite

The DemoSite repo has its own IIS deployment guide. Use it for the ZIP, release folder and data folder steps.

1. In the published folder, run `dotnet MakeBoldSpark.Api.dll new-llm-service-key demosite`. It shows the key once.
2. Add the two `Llm__ServiceKeys__0__*` values to ApiSpark.
3. On DemoSite, set `ApiSpark__BaseUrl=https://makeboldspark.com`, `ApiSpark__LlmEnabled=true` and `ApiSpark__IntegrationToken=<the key>`.
4. Build DemoSite with `./eng/publish-vm.ps1 -Site DemoSite`, publish it to the VM and restart both sites.
5. Try a DemoSite chat, and open `https://makeboldspark.com/AsyncSpark`. It should redirect to a working DemoSite page.

## 8. Move the other sites

The first four already use ApiSpark. BootstrapSpark and TailwindSpark need no new build. Texecon and Mechanics of Motherhood use saved content, so refresh it with the first two steps below.

- [ ] Mechanics of Motherhood fetches content while building on GitHub, and Cloudflare blocks that today with a 403. In Cloudflare, stop challenging GET requests to `/api/webcms/` and `/api/recipespark/` on `makeboldspark.com`, then rerun the site's deploy workflow.
- [ ] Texecon's fetch does not run on GitHub, so its builds always use the content saved in the repo. Run `npm run fetch:content` in the Texecon folder on Windows, review the changes, and merge them through a pull request.
- [ ] Approve any of the 26 unapproved recipes that Mechanics of Motherhood should keep.
- [ ] Compare the Mark Hazleton page on TexEcon, whose text differed between WebSpark and the local ApiSpark data.
- [ ] TailwindSpark: chat and weather work.
- [ ] BootstrapSpark: chat and weather work.
- [ ] TexEcon: pages and menus are complete.
- [ ] Mechanics of Motherhood: recipes and categories are complete.
- [ ] ShareSmallBiz.com: chat works. Build it with `./eng/publish-vm.ps1 -Site ShareSmallBiz` and publish it to the VM yourself. It still uses .NET 10.

## 9. Before turning WebSpark off

- [x] Change the `web.makeboldspark.com` links in the site footer (`_footer.cshtml`) and the site list (`subsites.json`).
- [ ] Search the remaining sites and the blog for links to `web.makeboldspark.com`.
- [ ] Redirect `web.makeboldspark.com` to `makeboldspark.com`.
- [ ] Keep a copy of WebSpark's data and its last release.
