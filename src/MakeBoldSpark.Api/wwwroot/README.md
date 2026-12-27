# wwwroot ownership

## Hand-maintained

- `subsites.json`: the one list of sites. The home page is built from it, and TailwindSpark downloads it.
- `assets/makebold/`

To add a site, add an entry to `subsites.json` with a `group` (see `groups` in the same file), then run `npm run build`
and `npm run check:links` from `src/MakeBoldSpark.Web`. An entry without a `group` is published in the file but gets no
card on the home page. Use that for a page that another card already links to under `more`.

## Build-generated

Do not edit these paths directly. Run `npm run build` from `src/MakeBoldSpark.Web` or build `MakeBoldSpark.Api`.

- `index.html`
- `about/`
- `insights/`
- `spark-bar.js`: the bar for project sites. Usage is at the top of the file. `data-site` is the `id` in `subsites.json`.

`npm test` fails when a page has a dead link, links to itself, jumps into the middle of another page, or has a different menu.
