import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import vm from "node:vm";

// Exercise the actual rendered inline client code, not a copied filtering algorithm.
// Minimal DOM adapters check selector/event/state contracts; screenshots check layout.
const html = await readFile(new URL("./rendered/PromptSpark__Explorer.html", import.meta.url), "utf8");
const script = [...html.matchAll(/<script\b[^>]*>([\s\S]*?)<\/script>/g)]
  .map(match => match[1]).find(text => text.includes("class SparkExplorer"));
assert.ok(script, "The rendered Explorer client script must exist.");

function element(initialClasses = []) {
  const classes = new Set(initialClasses);
  return {
    dataset: {}, style: {}, value: "", textContent: "", listeners: {}, attributes: {},
    addEventListener(type, handler) { this.listeners[type] = handler; },
    setAttribute(name, value) { this.attributes[name] = String(value); },
    focus() { this.focused = true; },
    classList: {
      add(name) { classes.add(name); },
      remove(name) { classes.delete(name); },
      contains(name) { return classes.has(name); },
      toggle(name, force) {
        const add = force ?? !classes.has(name);
        if (add) classes.add(name); else classes.delete(name);
      }
    }
  };
}
const ids = Object.fromEntries(
  ["sparkSearch", "sparkGrid", "emptyState", "visibleSparks", "clearSearch", "resetFilters"]
    .map(id => [id, element(id === "emptyState" ? ["d-none"] : [])])
);
const pills = ["all", "Markdown", "Text", "recent"].map(filter => {
  const pill = element(filter === "all" ? ["active"] : []);
  pill.dataset.filter = filter;
  return pill;
});
const rows = [
  { definitiontype: "Fixture", description: "Synthetic template", outputtype: "Markdown", updated: new Date().toISOString().slice(0, 10) },
  { definitiontype: "Guide", description: "Another category", outputtype: "Text", updated: "2000-01-01" }
].map(dataset => Object.assign(element(), { dataset }));
const document = {
  listeners: {},
  getElementById(id) { assert.ok(ids[id], `Unknown client ID: ${id}`); return ids[id]; },
  querySelectorAll(selector) {
    if (selector === ".ps-filter-pill") return pills;
    if (selector === "#sparkGrid [data-outputtype]") return rows;
    assert.fail(`Unexpected client selector: ${selector}`);
  },
  querySelector(selector) {
    assert.equal(selector, '.ps-filter-pill[data-filter="all"]');
    return pills[0];
  },
  addEventListener(type, handler) { this.listeners[type] = handler; }
};
const context = vm.createContext({ document, setTimeout, clearTimeout, Date, console });
vm.runInContext(`${script}\nglobalThis.Explorer = SparkExplorer;`, context);
new context.Explorer();
const count = () => Number(ids.visibleSparks.textContent);
const click = filter => pills.find(pill => pill.dataset.filter === filter)
  .listeners.click({ preventDefault() {} });
const search = async text => {
  ids.sparkSearch.value = text;
  ids.sparkSearch.listeners.input({ target: ids.sparkSearch });
  await new Promise(resolve => setTimeout(resolve, 350));
};
assert.equal(count(), 2, "Initial visible count");
click("Text");
assert.equal(count(), 1, "Format filter");
assert.equal(rows[0].style.display, "none");
assert.equal(rows[1].style.display, "", "Visible rows retain their CSS grid display");
assert.equal(pills[2].attributes["aria-pressed"], "true");
await search("no match");
assert.equal(count(), 0);
assert.equal(ids.emptyState.classList.contains("d-none"), false);
ids.clearSearch.listeners.click();
assert.equal(count(), 1, "Clear search retains the active format filter");
assert.equal(ids.sparkSearch.focused, true);
ids.resetFilters.listeners.click();
assert.equal(count(), 2, "Reset restores all rows");
assert.equal(ids.emptyState.classList.contains("d-none"), true);
click("recent");
assert.equal(count(), 1, "Recent filter excludes old dates");
ids.resetFilters.listeners.click();
await search("SYNTHETIC");
assert.equal(count(), 1, "Case-insensitive description search");
await search("text");
assert.equal(count(), 1, "Output-format search");
ids.resetFilters.listeners.click();
document.listeners.keydown({ ctrlKey: true, key: "k", preventDefault() {} });
assert.equal(ids.sparkSearch.focused, true);
console.log("PASS: Explorer selector/event, search, format/recent filtering, clear/reset, count, empty-state and grid-display contracts.");