import { readDirectory } from "./scripts/read-directory.mjs";

export default function (eleventyConfig) {
  const { sites } = readDirectory();
  eleventyConfig.addWatchTarget("../MakeBoldSpark.Api/wwwroot/subsites.json");
  eleventyConfig.addFilter("displayDate", (value) => new Intl.DateTimeFormat("en-US", { year: "numeric", month: "short", day: "numeric", timeZone: "UTC" }).format(new Date(value)));
  eleventyConfig.addFilter("siteBySlug", (list, slug) => list.find((site) => site.slug === slug));
  eleventyConfig.addFilter("familyJson", ({ groups }) => JSON.stringify(groups.map(({ id, title, step, sites: members }) => ({
    id, title, step, sites: members.map(({ id: siteId, displayName, url, tagline }) => ({ id: siteId, name: displayName, url, tagline }))
  })), null, 2));
  eleventyConfig.addCollection("articles", (collectionApi) => {
    const articles = collectionApi.getFilteredByGlob("./src/content/articles/**/*.md");
    const known = new Set(sites.map((site) => site.slug));
    for (const article of articles) {
      if (!known.has(article.data.system)) {
        throw new Error(`Unknown system '${article.data.system}' in ${article.inputPath}`);
      }
    }
    return articles.sort((left, right) => new Date(right.data.published) - new Date(left.data.published));
  });
  return {
    dir: { input: "src", output: "_site", includes: "_includes", data: "_data" },
    templateFormats: ["md", "njk"],
    markdownTemplateEngine: "njk",
    htmlTemplateEngine: "njk"
  };
}
