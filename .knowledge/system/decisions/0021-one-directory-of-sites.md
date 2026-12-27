# ADR 0021: One directory of sites

## Status

Proposed (2026-12-27). Changes part of ADR 0006.

## Context

The public site had four pages that listed the same projects (home, ecosystem, systems and insights), each project also had
a page here besides its own site, and two different menus alternated between pages. Visitors went in circles: a "Docs"
button opened the page it was on, "Read the Vision" under DevSpark opened another vision, and three cards opened the same
demo page. Three lists of projects were maintained separately and disagreed.

## Decision

- The home page is the only directory. A card opens the project's own site and shows its address.
- This site does not describe a project on a page of its own. A project's documentation and vision belong to its site.
- One story orders the projects: Plan, Build, Design, Measure, Use. `groups` in `subsites.json` holds the steps.
- `spark-bar.js`, built from the same list, lets a project site show its place: the project's step, a menu of all
  projects, and what comes next. The site keeps its own design. The bar runs in a shadow root, stores and sends nothing,
  and does nothing when a page does not load it. A script here runs on every site that uses it, so sites that hold
  private member content (SupportSpark) link to this site with plain HTML instead.
- Every page comes from the Eleventy build and has the same menu: Sites, Articles, About.
- `wwwroot/subsites.json` is the only list. `systems.json` and `catalog.json` are removed.
- Old addresses redirect permanently (`Features/PublicSite/MovedPages.cs`).
- `npm test` checks the links and the menu. `npm run check:links` opens every listed site, and is run by hand because it
  needs the network.

## Consequences

- Adding a site is one entry in one file.
- The build now also generates `index.html` and `about/`. They must not be edited directly.
- Projects must keep a useful start page, because nothing here explains them in more than a sentence.
