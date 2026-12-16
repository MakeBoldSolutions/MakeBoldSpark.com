# Publish checklist

Use this to publish ApiSpark to `makeboldspark.com` for the first time since the WebSpark consolidation. The background and the full settings list are in [WebSpark consolidation](WEBSPARK-CONSOLIDATION.md).

**Why this release needs server changes:** the live version (`ecdf50a`, .NET 10) had its database paths in `appsettings.json`. This version does not. Without the settings below it starts, but recipes, CMS and Family Memories return errors because it opens empty databases inside the app folder.

The example paths use `C:\websites\makeboldspark`, which comes from the old settings file. Confirm the real folder on the server first. On a Linux App Service, use the matching `/home/data` paths instead.

## 1. Before you start

- [ ] CI has passed on the `main` commit you are publishing.
- [ ] You know where the live app folder and the live database are.
- [ ] The server has the .NET 11 runtime: `dotnet --list-runtimes` shows `Microsoft.AspNetCore.App 11.x`. On IIS, install the .NET 11 Hosting Bundle and restart IIS.
- [ ] On IIS, the WebSocket Protocol feature is on. Chat falls back to a slower connection without it.
- [ ] None of the `use-apispark` site branches have been merged yet.

## 2. Back up

Stop the site first, so the database files are complete.

- [ ] Copy the whole live app folder.
- [ ] Copy the live database, including any `-wal` and `-shm` files beside it.
- [ ] Write down the current server settings. Keep secrets in a password manager, not in a file.

## 3. Copy the WebSpark data

Create a permanent folder outside the app folder, such as `C:\websites\makeboldspark\webspark`. The site's account needs read and write access to it.

Stop the local ApiSpark app, then copy these from `src\MakeBoldSpark.Api\Data\WebSpark`:

- [ ] `identity.db`: PromptSpark and admin accounts
- [ ] `prompts.db`: includes the 37 prompts with their new workloads
- [ ] `trivia.db`
- [ ] `jshow.db`
- [ ] `recipe-chat.db`
- [ ] `workflows` folder

Also copy the trivia shows from the local `C:\websites\makeboldspark\JShow` folder into a `jshow` folder there. This is optional: without it, the site lists only the shows already in `jshow.db`.

Do not copy the `prompts.before-*.db` files, which are local backups. Do not replace the live `makeboldspark.db` with the local one.

## 4. Set the server settings

Set these as environment variables on the app pool or App Service. Do not put them in the published `web.config`, because the next publish overwrites it.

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
| Daily AI limits, shared by every site | `Llm__DailyRequestLimit` (default 30), `Llm__DailyConversationLimit` (default 20, counted inside the first) |
| BootstrapSpark and TailwindSpark weather | `OpenWeatherMapApiKey` |
| DemoSite AI features | `Llm__ServiceKeys__0__Name`, `Llm__ServiceKeys__0__Hash` (see step 7) |
| Password recovery email | `Identity__Email__SmtpHost`, `__Port`, `__From`, `__Username`, `__Password` |
| Logs outside the app folder | `MakeBoldSpark__LogFilePath`, such as `C:\websites\makeboldspark\logs\apispark-.txt` |

- [ ] Set a spending limit on the OpenAI account. The daily limits reset whenever the app restarts.
- [ ] On IIS, set the app pool's Load User Profile to True. Otherwise a restart can sign administrators out.

## 5. Publish

```powershell
git switch main
git pull
dotnet publish src/MakeBoldSpark.Api -c Release -o C:\publish\apispark
```

- [ ] `C:\publish\apispark` contains no `.db` files.
- [ ] Stop the site, replace the app folder's contents, then start the site. Leave the data folders alone.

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

**If something is wrong, roll back:** stop the site, restore the old app folder and settings, and start it. Restore the database backup only if data was damaged, because that loses any edits made since.

## 7. Connect DemoSite

1. In the published folder, run `dotnet MakeBoldSpark.Api.dll new-llm-service-key demosite`. It shows the key once.
2. Add the two `Llm__ServiceKeys__0__*` values to ApiSpark.
3. On DemoSite, set `ApiSpark__BaseUrl=https://makeboldspark.com`, `ApiSpark__LlmEnabled=true` and `ApiSpark__IntegrationToken=<the key>`.
4. Restart both sites and try a DemoSite chat.

## 8. Move the other sites

Merge each `use-apispark` branch, then check the site before starting the next one.

- [ ] Approve any of the 26 unapproved recipes that Mechanics of Motherhood should keep.
- [ ] Compare the Mark Hazleton page on TexEcon, whose text differed between WebSpark and the local ApiSpark data.
- [ ] TailwindSpark: chat and weather work.
- [ ] BootstrapSpark: chat and weather work.
- [ ] TexEcon: pages and menus are complete.
- [ ] Mechanics of Motherhood: recipes and categories are complete.
- [ ] ShareSmallBiz.com: chat works. This site has no automatic deployment, so publish it yourself.

## 9. Before turning WebSpark off

- [ ] Change the `web.makeboldspark.com` links in the site footer (`_footer.cshtml`) and the site list (`subsites.json`).
- [ ] Search the remaining sites and the blog for links to `web.makeboldspark.com`.
- [ ] Redirect `web.makeboldspark.com` to `makeboldspark.com`.
- [ ] Keep a copy of WebSpark's data and its last release.
