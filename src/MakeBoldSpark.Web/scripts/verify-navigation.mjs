import { readdir, readFile } from "node:fs/promises";
import path from "node:path";
import { readDirectory } from "./read-directory.mjs";

// Pages the API application serves itself. The static build cannot see them.
const servedByApi = new Set(["/api-test-spark/", "/recipes/", "/cms/login", "/Identity/Account/Login", "/TriviaSpark"]);
const signIn = ["/recipes/", "/cms/login", "/Identity/Account/Login?ReturnUrl=%2FPromptSpark"];
const origin = "https://makeboldspark.com";

const linksIn = (html) => [...html.matchAll(/<a\b[^>]*?\bhref="([^"]*)"/g)].map((match) => match[1].replaceAll("&amp;", "&"));
const part = (html, tag) => html.match(new RegExp(`<${tag}\\b[\\s\\S]*</${tag}>`))?.[0] ?? "";

/** Throws when a visitor could meet a dead link, a link to the page they are on, or a menu that differs between pages. */
export async function verifyNavigation(root) {
  const pages = new Map();
  for (const file of await readdir(root, { recursive: true })) {
    if (!file.endsWith("index.html")) continue;
    const url = `/${file.split(path.sep).join("/").replace(/index\.html$/, "")}`;
    pages.set(url, await readFile(path.join(root, file), "utf8"));
  }

  const problems = [];
  const menus = new Set();
  const reachable = new Set(["/"]);
  for (const [url, html] of pages) {
    if (/\{\{|\{%/.test(html)) problems.push(`${url} shows template code`);
    const menu = linksIn(part(html, "nav"));
    menus.add(menu.join(" "));
    const main = part(html, "main");
    // The last footer: an article has one of its own.
    const footer = html.slice(html.lastIndexOf("<footer>"));
    for (const href of signIn) {
      if (!linksIn(footer).includes(href)) problems.push(`${url} footer is missing ${href}`);
    }

    for (const href of linksIn(html)) {
      const target = new URL(href, origin + url);
      if (target.origin !== origin) continue;
      if (href.startsWith("#")) {
        if (!html.includes(`id="${href.slice(1)}"`)) problems.push(`${url} jumps to missing ${href}`);
        continue;
      }
      if (target.hash) problems.push(`${url} jumps into another page: ${href}`);
      if (!pages.has(target.pathname) && !servedByApi.has(target.pathname)) problems.push(`${url} has a dead link: ${href}`);
      if (pages.has(target.pathname)) reachable.add(target.pathname);
    }
    for (const href of linksIn(main)) {
      if (!href.startsWith("#") && new URL(href, origin + url).href === origin + url) problems.push(`${url} links to itself: ${href}`);
    }
  }
  const home = linksIn(part(pages.get("/") ?? "", "main"));
  for (const site of readDirectory().groups.flatMap((group) => group.sites)) {
    if (!home.includes(site.url)) problems.push(`The home page does not list ${site.displayName}`);
  }
  if (menus.size !== 1) problems.push("The menu is not the same on every page");
  for (const url of pages.keys()) if (!reachable.has(url)) problems.push(`Nothing links to ${url}`);
  if (problems.length) throw new Error(`Navigation problems:\n${problems.join("\n")}`);
  return pages.size;
}
