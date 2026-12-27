# Project Guide

## DevSpark Commands

This project uses DevSpark for spec-driven development. Available slash commands:

- `/devspark-specify` — Define requirements and user stories
- `/devspark-plan` — Create implementation plan
- `/devspark-tasks` — Break plan into actionable tasks
- `/devspark-implement` — Execute tasks
- `/devspark-create-pr` — Draft or update a pull request
- `/devspark-pr-review` — Constitution-based PR review
- `/devspark-quickfix` — Lightweight bug fix workflow

See `.devspark/defaults/commands/` for the full list.

## Constitution

Read `.knowledge/governance/constitution.md` before making changes — it defines the project's non-negotiable principles. Supporting architecture/tech-stack detail lives in `.knowledge/system/architecture.md`.

## Tech Stack

- C# / .NET (ASP.NET Core, Web API)
- API-first: OpenAPI/Swagger contracts defined before implementation
- Test-first: tests written before or alongside implementation
- `src/MakeBoldSpark.Web/` — Eleventy (`@11ty/eleventy`) static content build, Node.js LTS. Build-time only; not a runtime dependency of `MakeBoldSpark.Api` and not part of `MakeBoldSpark.slnx`. Generates `MakeBoldSpark.Api/wwwroot/index.html`, `wwwroot/about/**` and `wwwroot/insights/**`, using `wwwroot/subsites.json` as the list of sites.
