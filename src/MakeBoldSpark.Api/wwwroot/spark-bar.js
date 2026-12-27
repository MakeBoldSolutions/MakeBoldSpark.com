// The Make Bold Spark family bar. Generated from subsites.json: do not edit.
// Use:  <script src="https://makeboldspark.com/spark-bar.js" data-site="tailwind" defer></script>
// It stores nothing, sends nothing, and leaves the page as it was if it cannot run.
(() => {
  const family = [
  {
    "id": "plan",
    "title": "Plan",
    "step": 1,
    "sites": [
      {
        "id": "dev",
        "name": "DevSpark",
        "url": "https://dev.makeboldspark.com",
        "tagline": "From Requirements to Working Software"
      }
    ]
  },
  {
    "id": "build",
    "title": "Build",
    "step": 2,
    "sites": [
      {
        "id": "apitest",
        "name": "ApiTestSpark",
        "url": "https://demo.makeboldspark.com/api-test-spark/host-api",
        "tagline": "From API Contracts to Feature Stories"
      },
      {
        "id": "nuget",
        "name": "NuGet Packages",
        "url": "https://nuget.makeboldspark.com/",
        "tagline": "Documentation for the Package Suite"
      },
      {
        "id": "demo",
        "name": "DemoSite",
        "url": "https://demo.makeboldspark.com/",
        "tagline": "Working .NET Examples"
      }
    ]
  },
  {
    "id": "design",
    "title": "Design",
    "step": 3,
    "sites": [
      {
        "id": "bootstrap",
        "name": "BootstrapSpark",
        "url": "https://bootstrap.makeboldspark.com",
        "tagline": "Accelerating Application Delivery"
      },
      {
        "id": "tailwind",
        "name": "TailwindSpark",
        "url": "https://tailwind.makeboldspark.com",
        "tagline": "Modern UI Foundations"
      },
      {
        "id": "ui",
        "name": "UISampleSpark",
        "url": "https://ui.makeboldspark.com",
        "tagline": "One Problem, Nine Ways to Build It"
      }
    ]
  },
  {
    "id": "measure",
    "title": "Measure",
    "step": 4,
    "sites": [
      {
        "id": "git-spark",
        "name": "GitSpark",
        "url": "https://git-spark.makeboldspark.com",
        "tagline": "Git Repository Reporting for Any Repo"
      },
      {
        "id": "github-stats",
        "name": "GitHub Stats Spark",
        "url": "https://github-stats.makeboldspark.com",
        "tagline": "GitHub User and Owned Repository Stats"
      }
    ]
  },
  {
    "id": "use",
    "title": "Use",
    "step": 5,
    "sites": [
      {
        "id": "teach",
        "name": "TeachSpark",
        "url": "https://teach.makeboldspark.com",
        "tagline": "AI Worksheets for Teachers"
      },
      {
        "id": "trivia",
        "name": "TriviaSpark",
        "url": "https://makeboldspark.com/TriviaSpark",
        "tagline": "Learning Through Interactive Experiences"
      },
      {
        "id": "arrow",
        "name": "ArrowSpark",
        "url": "https://arrow.makeboldspark.com/",
        "tagline": "A Puzzle Game with Arrows"
      },
      {
        "id": "museum",
        "name": "MuseumSpark",
        "url": "https://museum.makeboldspark.com",
        "tagline": "Plan Your Museum Trips"
      },
      {
        "id": "barcode",
        "name": "Barcode Lab",
        "url": "https://barcode.makeboldspark.com/",
        "tagline": "Barcodes and QR Codes"
      },
      {
        "id": "dataanalysis",
        "name": "DataSpark",
        "url": "https://dataanalysis.makeboldspark.com",
        "tagline": "Turning Data into Delivery Insight"
      },
      {
        "id": "mom",
        "name": "Mechanics of Motherhood",
        "url": "https://mechanicsofmotherhood.com/",
        "tagline": "Real Recipes for Real Moms"
      },
      {
        "id": "keypresscounter",
        "name": "Keypress Counter",
        "url": "https://keypresscounter.makeboldspark.com",
        "tagline": "Windows Input and Performance Monitor"
      },
      {
        "id": "art",
        "name": "ArtSpark",
        "url": "https://art.makeboldspark.com",
        "tagline": "Discover Art Collections"
      },
      {
        "id": "support",
        "name": "SupportSpark",
        "url": "https://support.makeboldspark.com",
        "tagline": "Focused Human-Centered Workflows"
      }
    ]
  },
  {
    "id": "background",
    "title": "Background",
    "sites": [
      {
        "id": "simpleblog",
        "name": "Simple Blog",
        "url": "https://simpleblog.makeboldspark.com",
        "tagline": "Reusable Technical Insight"
      },
      {
        "id": "wpm",
        "name": "Web Project Mechanics",
        "url": "https://wpm.makeboldspark.com",
        "tagline": "Two Decades of Content Management"
      }
    ]
  }
];
  const home = "https://makeboldspark.com/";
  const script = document.currentScript;
  const siteId = script?.dataset.site;
  const group = family.find((entry) => entry.sites.some((site) => site.id === siteId));
  if (!group || document.querySelector("spark-bar")) return;
  const site = group.sites.find((entry) => entry.id === siteId);

  const make = (tag, props = {}, ...children) => {
    const { attrs = {}, ...rest } = props;
    const element = Object.assign(document.createElement(tag), rest);
    for (const [name, value] of Object.entries(attrs)) element.setAttribute(name, value);
    element.append(...children);
    return element;
  };
  const link = (entry) => entry.id === siteId
    ? make("span", { className: "here", textContent: entry.name, attrs: { "aria-current": "true" } })
    : make("a", { href: entry.url, textContent: entry.name });

  const css = `
    :host { all: initial; color-scheme: dark; display: block; position: relative; z-index: 2147483000; font: 500 14px/1.4 "Inter Tight", system-ui, sans-serif; }
    * { box-sizing: border-box; margin: 0; padding: 0; }
    a { color: inherit; text-decoration: none; }
    a:hover { text-decoration: underline; }
    a:focus-visible, button:focus-visible { outline: 2px solid #ff9a73; outline-offset: 2px; }
    nav, .next { background: #040605; color: #f7f4ef; }
    .row { align-items: center; display: flex; gap: 8px; margin: 0 auto; max-width: 1280px; min-height: 38px; padding: 0 16px; }
    .mark { fill: #e2552b; flex: none; height: 13px; width: 26px; }
    .home { align-items: center; display: inline-flex; font-weight: 800; gap: 8px; white-space: nowrap; }
    .sep { color: #a29c94; }
    .site { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    button { background: none; border: 1px solid #5d5955; border-radius: 6px; color: inherit; cursor: pointer; font: inherit; margin-left: auto; padding: 3px 10px; white-space: nowrap; }
    button:hover { border-color: #f7f4ef; }
    .panel { background: #161615; border-top: 1px solid #3a3835; box-shadow: 0 18px 40px rgba(0,0,0,.4); color: #f7f4ef; left: 0; max-height: calc(100vh - 60px); overflow: auto; position: absolute; right: 0; top: 100%; }
    .panel[hidden] { display: none; }
    .groups { display: grid; gap: 20px 24px; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); margin: 0 auto; max-width: 1280px; padding: 20px 16px 24px; }
    h2 { color: #ff9a73; font-size: 14px; font-weight: 800; margin-bottom: 4px; }
    ul { list-style: none; }
    li a, .here { display: block; padding: 4px 0; }
    .here { color: #a29c94; }
    .next { padding: 14px 0; }
    .next .row { flex-wrap: wrap; gap: 4px 20px; }
    .next a { text-decoration: underline; text-underline-offset: 3px; }
    .next b { font-weight: 800; }
    @media (max-width: 560px) { .stage, .stage + .sep { display: none; } .row { padding: 0 12px; } }
  `;
  const mark = () => {
    const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
    svg.setAttribute("viewBox", "0 0 52 26");
    svg.setAttribute("class", "mark");
    svg.setAttribute("aria-hidden", "true");
    const path = document.createElementNS(svg.namespaceURI, "path");
    path.setAttribute("d", "M0 26 28 8v18zM30 6 40 0l12 26H30z");
    svg.append(path);
    return svg;
  };
  const sep = () => make("span", { className: "sep", textContent: "\u203a", attrs: { "aria-hidden": "true" } });
  // A constructed style sheet also works where a page's security policy forbids inline styles.
  const sheet = new CSSStyleSheet();
  sheet.replaceSync(css);
  const mount = (name, ...children) => {
    const host = document.createElement(name);
    const root = host.attachShadow({ mode: "open" });
    root.adoptedStyleSheets = [sheet];
    root.append(...children);
    return host;
  };

  const panel = make("div", { className: "panel", id: "all", hidden: true }, make("div", { className: "groups" },
    ...family.map((entry) => make("section", {},
      make("h2", { textContent: entry.title }),
      make("ul", {}, ...entry.sites.map((member) => make("li", {}, link(member))))))));
  const button = make("button", { type: "button", textContent: "All projects", attrs: { "aria-expanded": "false", "aria-controls": "all" } });
  const show = (open) => { panel.hidden = !open; button.setAttribute("aria-expanded", String(open)); };
  button.addEventListener("click", () => show(panel.hidden));

  const bar = mount("spark-bar", make("nav", { attrs: { "aria-label": "Make Bold Spark projects" } }, make("div", { className: "row" },
    make("a", { className: "home", href: home }, mark(), "Make Bold Spark"), sep(),
    make("span", { className: "stage", textContent: group.title }), sep(),
    make("span", { className: "site", textContent: site.name }), button), panel));
  bar.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && !panel.hidden) { show(false); button.focus(); }
  });
  document.addEventListener("click", (event) => { if (!event.composedPath().includes(bar)) show(false); });

  // At the end of the page: what is beside this project, and what comes after it.
  const beside = group.sites.filter((entry) => entry.id !== siteId).slice(0, 3);
  const after = group.step ? family.find((entry) => entry.step === group.step + 1) : undefined;
  const list = (label, sites) => make("span", {}, make("b", { textContent: `${label}: ` }),
    ...sites.flatMap((entry, index) => index ? [", ", link(entry)] : [link(entry)]));
  const rows = [make("span", { textContent: `${site.name} is part of Make Bold Spark.` })];
  if (beside.length) rows.push(list(`Also in ${group.title}`, beside));
  if (after) rows.push(list(`Next, ${after.title}`, after.sites.slice(0, 3)));
  const next = mount("spark-next", make("aside", { className: "next", attrs: { "aria-label": "Related Make Bold Spark projects" } }, make("div", { className: "row" }, ...rows)));

  const place = () => { document.body.prepend(bar); document.body.append(next); };
  if (document.body) place(); else document.addEventListener("DOMContentLoaded", place);
})();
