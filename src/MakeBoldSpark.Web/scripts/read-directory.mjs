import { readFileSync } from "node:fs";

// The one list of sites. Other projects also read it from https://makeboldspark.com/subsites.json.
export function readDirectory() {
  const source = new URL("../../MakeBoldSpark.Api/wwwroot/subsites.json", import.meta.url);
  const { groups, subsites } = JSON.parse(readFileSync(source, "utf8"));
  const sites = subsites.map((site) => ({
    ...site,
    slug: site.displayName.toLowerCase().replace(/[^a-z0-9]+/g, "-"),
    // Shown on the card, so people know where they are going before they click.
    host: new URL(site.url).host + (new URL(site.url).host === "makeboldspark.com" ? new URL(site.url).pathname : "")
  }));
  return {
    sites,
    groups: groups.map((group) => ({ ...group, sites: sites.filter((site) => site.group === group.id) }))
  };
}
