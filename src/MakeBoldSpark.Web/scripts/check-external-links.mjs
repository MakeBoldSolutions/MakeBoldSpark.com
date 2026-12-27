// Opens every site in the directory. Not part of "npm test", which must work without a network.
import { readDirectory } from "./read-directory.mjs";

const { sites, groups } = readDirectory();
const links = [...new Set(sites.flatMap((site) => [site.url, ...(site.more ?? []).map((link) => link.url)]))];
const landing = new Map();
const results = await Promise.all(links.map(async (url) => {
  try {
    const response = await fetch(url, { headers: { "User-Agent": "Mozilla/5.0 (link check)" }, signal: AbortSignal.timeout(30_000) });
    landing.set(url, response.url);
    return response.ok ? null : `${url} answered ${response.status}`;
  } catch (error) {
    return `${url} failed: ${error.message}`;
  }
}));
const problems = results.filter(Boolean);
// Two cards that open the same page are how visitors end up going in circles.
const cards = groups.flatMap((group) => group.sites);
for (const [index, site] of cards.entries()) {
  const same = cards.slice(index + 1).find((other) => landing.get(other.url) && landing.get(other.url) === landing.get(site.url));
  if (same) problems.push(`${site.displayName} and ${same.displayName} open the same page: ${landing.get(site.url)}`);
}
console.log(`${links.length} links checked, ${problems.length} problems.`);
if (problems.length) {
  console.error(problems.join("\n"));
  process.exitCode = 1;
}
