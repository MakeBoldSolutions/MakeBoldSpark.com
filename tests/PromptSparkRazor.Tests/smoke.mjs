import { spawn } from "node:child_process";
import { access, mkdir, readdir, writeFile } from "node:fs/promises";
import { fileURLToPath } from "node:url";
import path from "node:path";

const testRoot = path.dirname(fileURLToPath(import.meta.url));
const project = path.join(testRoot, "host", "PromptSparkRazor.TestHost.csproj");
const portalViews = path.resolve(testRoot, "../../src/MakeBoldSpark.Portal/Areas/PromptSpark/Views");
const renderDirectory = path.join(testRoot, "rendered");
const baseUrl = process.env.PROMPTSPARK_RAZOR_URL ?? "http://127.0.0.1:5679";
const targets = [
  "/PromptSpark", "/PromptSpark/Home/KitchenSink",
  "/PromptSpark/Home/LearnMore", "/PromptSpark/Home/PageDisplay", "/PromptSpark/Home/Privacy",
  "/PromptSpark/Home/TestOnPageNavigation",
  "/PromptSpark/Explorer", "/PromptSpark/Explorer/Create", "/PromptSpark/Explorer/Details",
  "/PromptSpark/Explorer/SparkError",
  "/PromptSpark/ChatCompletion", "/PromptSpark/ChatCompletion/Enhanced",
  "/PromptSpark/ChatCompletion/PickDefinition", "/PromptSpark/ChatCompletion/Variant",
  "/PromptSpark/EnhancedChatCompletion", "/PromptSpark/EnhancedChatCompletion/PickDefinition",
  "/PromptSpark/EnhancedChatCompletion/Variant", "/PromptSpark/EnhancedChat",
  "/PromptSpark/Definitions", "/PromptSpark/Definitions/Details", "/PromptSpark/Definitions/Edit",
  "/PromptSpark/Definitions/Delete", "/PromptSpark/Definitions/Refresh",
  "/PromptSpark/DefinitionTypes", "/PromptSpark/DefinitionTypes/Details",
  "/PromptSpark/DefinitionTypes/Edit", "/PromptSpark/DefinitionTypes/Delete",
  "/PromptSpark/DefinitionTypes/Refresh",
  "/PromptSpark/Responses", "/PromptSpark/Responses/Create", "/PromptSpark/Responses/Details",
  "/PromptSpark/Responses/Edit", "/PromptSpark/Responses/Delete",
  "/PromptSpark/UserPrompts", "/PromptSpark/UserPrompts/Details", "/PromptSpark/UserPrompts/Edit",
  "/PromptSpark/UserPrompts/Delete",
  "/PromptSpark/Workflow", "/PromptSpark/Workflow/Chat", "/PromptSpark/Workflow/AddNode", "/PromptSpark/Workflow/DeleteNode",
  "/PromptSpark/Workflow/Details", "/PromptSpark/Workflow/EditNode",
  "/PromptSpark/Workflow/Flowchart", "/PromptSpark/Workflow/Tree",
  "/PromptSpark/Shared/Error", "/PromptSpark/Shared/NotFound", "/PromptSpark/Shared/ConfirmRefresh"
];
const partials = [
  "navigation", "footer", "footer-scripts", "validation", "user-prompt-detail",
  "definition-responses", "gpt-responses", "tree-node"
].map((name) => `/__partial/${name}`);

async function collectFiles(directory, prefix = "") {
  const entries = await readdir(directory, { withFileTypes: true });
  const files = [];
  for (const entry of entries) {
    const relative = path.join(prefix, entry.name);
    if (entry.isDirectory()) files.push(...await collectFiles(path.join(directory, entry.name), relative));
    else files.push(relative);
  }
  return files;
}

function run(command, args, options = {}) {
  return new Promise((resolve, reject) => {
    const child = spawn(command, args, { stdio: "inherit", ...options });
    child.once("error", reject);
    child.once("exit", (code) => code === 0 ? resolve() : reject(new Error(`${command} exited ${code}`)));
  });
}

const viewFiles = (await collectFiles(portalViews)).filter((file) => file.endsWith(".cshtml"));
const supplementalViewFiles = new Set([
  "ChatCompletion/Enhanced.cshtml",
  "Home/Privacy.cshtml",
  "Home/PageDisplay.cshtml",
  "Home/TestOnPageNavigation.cshtml",
  "Workflow/DeleteNode.cshtml",
  "Shared/NotFound.cshtml"
]);
const activeViewFiles = viewFiles.filter((file) => {
  const name = path.basename(file);
  return !name.startsWith("_") &&
    name !== "_ViewImports.cshtml" &&
    name !== "_ViewStart.cshtml" &&
    !supplementalViewFiles.has(file.replaceAll(path.sep, "/"));
});
const representedRoutes = new Set(targets);
for (const viewFile of activeViewFiles) {
  const viewPath = viewFile.replaceAll(path.sep, "/").replace(/\.cshtml$/, "");
  const route = viewPath === "Home/Index"
    ? "/PromptSpark"
    : `/PromptSpark/${viewPath.replace(/\/Index$/, "")}`;
  if (!representedRoutes.has(route)) throw new Error(`Active Razor view has no GET fixture route: ${viewFile}`);
  await access(path.join(portalViews, viewFile));
}

await run("dotnet", ["build", project, "--no-restore"]);
const host = spawn("dotnet", ["run", "--no-build", "--project", project, "--urls", baseUrl], {
  cwd: path.join(testRoot, "host"),
  stdio: "inherit",
  env: { ...process.env, ASPNETCORE_ENVIRONMENT: "Development" }
});

try {
  let ready = false;
  for (let attempt = 0; attempt < 80; attempt++) {
    try {
      const response = await fetch(`${baseUrl}/health`);
      if (response.ok) { ready = true; break; }
    } catch { /* The host is still starting. */ }
    await new Promise((resolve) => setTimeout(resolve, 250));
  }
  if (!ready) throw new Error("Fixture host did not become ready.");

  await mkdir(renderDirectory, { recursive: true });
  for (const target of [...targets, ...partials]) {
    const response = await fetch(new URL(target, baseUrl));
    const html = await response.text();
    if (!response.ok) throw new Error(`${target}: expected HTTP 200, received ${response.status}`);
    if (!html.trim()) throw new Error(`${target}: rendered an empty response`);
    if (/unhandled exception|invalidoperationexception|the view .* was not found|http error 500/i.test(html)) {
      throw new Error(`${target}: response contains an ASP.NET render error`);
    }
    const outputName = target.replace(/^\/+/, "").replaceAll("/", "__") || "promptspark-home";
    await writeFile(path.join(renderDirectory, `${outputName}.html`), html);
  }

  const home = await (await fetch(new URL("/PromptSpark", baseUrl))).text();
  for (const label of ["Explore Sparks", "Workflow Chat", "Core Sparks", "Spark Variants", "User Prompts", "Responses"]) {
    if (!home.includes(label)) throw new Error(`Signed-in navigation fixture did not include '${label}'.`);
  }
  for (const asset of [
    "/dist/css/webspark.min.css", "/dist/css/PromptSpark.min.css",
    "/css/brand-refresh.css", "/css/promptspark-workspace.css", "/css/promptspark-explorer.css"
  ]) {
    const response = await fetch(new URL(asset, baseUrl));
    if (!response.ok) throw new Error(`${asset}: production CSS asset returned HTTP ${response.status}`);
  }
  const brandStyleIndex = home.indexOf("/css/brand-refresh.css");
  const workspaceStyleIndex = home.indexOf("/css/promptspark-workspace.css");
  if (brandStyleIndex < 0 || workspaceStyleIndex <= brandStyleIndex) {
    throw new Error("PromptSpark workspace CSS is missing or is not loaded after brand-refresh.css.");
  }

  const responsesPage = await (await fetch(new URL("/PromptSpark/Responses", baseUrl))).text();
  const desktopNavStart = responsesPage.indexOf('<div class="collapse navbar-collapse" id="areaNav">');
  const mobileNavStart = responsesPage.indexOf('<div class="offcanvas offcanvas-start" tabindex="-1" id="areaNavCanvas"');
  if (desktopNavStart < 0 || mobileNavStart <= desktopNavStart) {
    throw new Error("Desktop and mobile PromptSpark area navigation containers were not rendered.");
  }
  const desktopNav = responsesPage.slice(desktopNavStart, mobileNavStart);
  const mobileNav = responsesPage.slice(mobileNavStart);
  for (const [nav, label] of [[desktopNav, "desktop"], [mobileNav, "mobile"]]) {
    for (const href of ["/PromptSpark/Explorer", "/PromptSpark/Workflow", "/PromptSpark/Responses"]) {
      if (!nav.includes(`href="${href}"`)) throw new Error(`${label} navigation is missing ${href}.`);
    }
    const responseAnchor = [...nav.matchAll(/<a\b([^>]*)href="\/PromptSpark\/Responses"([^>]*)>/g)]
      .map((match) => `${match[1]}${match[2]}`);
    if (!responseAnchor.some((attributes) => /\bactive\b/.test(attributes))) {
      throw new Error(`${label} navigation did not mark the current Responses path active.`);
    }
  }

  const explorerCreate = await (await fetch(new URL("/PromptSpark/Explorer/Create", baseUrl))).text();
  const explorer = await (await fetch(new URL("/PromptSpark/Explorer", baseUrl))).text();
  if (!explorer.includes("ps-explorer-library") || !explorer.includes('class="ps-explorer-row"') ||
      explorer.includes("ps-spark-card-header") || !explorer.includes("/css/promptspark-explorer.css")) {
    throw new Error("Explorer still uses the legacy card composition or is missing its library stylesheet.");
  }
  for (const [scenario, text] of [["empty", "No sparks in the library yet."], ["error", "Fixture-only library load error."]]) {
    const response = await fetch(new URL(`/PromptSpark/Explorer?scenario=${scenario}`, baseUrl));
    const html = await response.text();
    if (!response.ok || !html.includes(text)) throw new Error(`Explorer ${scenario} fixture did not render correctly.`);
    await writeFile(path.join(renderDirectory, `PromptSpark__Explorer__${scenario}.html`), html);
  }
  await run("node", [path.join(testRoot, "explorer-client.test.mjs")]);
  if (!/<form\b[^>]*method="post"/i.test(explorerCreate) || !explorerCreate.includes("__RequestVerificationToken")) {
    throw new Error("Explorer/Create fixture no longer renders its expected POST form and antiforgery field.");
  }
  const workflowDetails = await (await fetch(new URL("/PromptSpark/Workflow/Details", baseUrl))).text();
  const definitionEditor = await (await fetch(new URL("/PromptSpark/Definitions/Edit", baseUrl))).text();
  const definitionList = await (await fetch(new URL("/PromptSpark/Definitions", baseUrl))).text();
  for (const text of ["Valid settings", "Invalid settings", "Unsupported fixture model.", "Profile default", "Review settings"]) {
    if (!definitionList.includes(text)) throw new Error(`Variant model checks must render ${text}.`);
  }
  for (const field of ["Model", "Temperature", "ReasoningEffort"]) {
    if (!definitionEditor.includes(`for="${field}"`) || !definitionEditor.includes(`id="${field}"`)) {
      throw new Error(`Definition editor is missing the associated ${field} label/control.`);
    }
  }
  if (!definitionEditor.includes("Inherit model/profile default") || !definitionEditor.includes("__RequestVerificationToken")) {
    throw new Error("Definition editor must offer inheritance and antiforgery protection.");
  }
  if (!workflowDetails.includes("/PromptSpark/Workflow/AddNode") || !workflowDetails.includes("/PromptSpark/Workflow/Flowchart")) {
    throw new Error("Workflow details fixture is missing expected navigation links.");
  }

  for (const [view, label] of [["Chat", "Chat"], ["Flowchart", "Map"], ["Tree", "Outline"], ["Details", "Edit"]]) {
    const html = await (await fetch(new URL(`/PromptSpark/Workflow/${view}`, baseUrl))).text();
    const tabs = html.match(/<nav class="ps-workflow-tabs"[\s\S]*?<\/nav>/)?.[0] ?? "";
    const current = [...tabs.matchAll(/<a\b[^>]*>/g)].map((match) => match[0]).filter((tag) => tag.includes('aria-current="page"'));
    if ((tabs.match(/<a\b/g) ?? []).length !== 4 || current.length !== 1 || !current[0].includes(`/PromptSpark/Workflow/${view}?`)) {
      throw new Error(`Workflow ${label} must link all four views and mark itself current.`);
    }
  }

  const report = {
    result: "PASS",
    build: "PASS",
    activeTemplateCount: activeViewFiles.length,
    supplementalTemplateCount: supplementalViewFiles.size,
    fullViewGetRouteCount: targets.length,
    partialGetRouteCount: partials.length,
    htmlFileCount: targets.length + partials.length + 2,
    explorerStateGetCount: 2,
    explorerClientChecks: "PASS",
    activeTemplates: activeViewFiles.map((file) => file.replaceAll(path.sep, "/")),
    supplementalTemplates: [...supplementalViewFiles],
    fullViewGetRoutes: targets,
    partialGetRoutes: partials,
    htmlOutputDirectory: renderDirectory
  };
  await writeFile(path.join(renderDirectory, "report.json"), `${JSON.stringify(report, null, 2)}\n`);
  console.log(`PASS: built and rendered ${activeViewFiles.length} active templates (${supplementalViewFiles.size} supplemental) via ${targets.length} full-view GET routes and ${partials.length} partial GET routes; HTML and report captured in ${renderDirectory}`);
} finally {
  host.kill("SIGTERM");
}
