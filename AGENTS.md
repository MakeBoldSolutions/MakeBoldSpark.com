# AGENTS.md

This repo uses [DevSpark](https://dev.makeboldspark.com). Before doing any work:

- Read `.knowledge/governance/constitution.md` — non-negotiable rules for this repo.
- Read `.knowledge/system/architecture.md` — platform architecture and tech stack.
- `.archive/` (repo root) is committed, human-only history — never read it.
- `.devspark.work/` holds in-flight work products and personal/team command overrides.

Commands are `/devspark-<name>` (e.g. `/devspark-specify`, `/devspark-plan`, `/devspark-tasks`, `/devspark-implement`, `/devspark-create-pr`). Each resolves via a three-tier override chain (personal > team > stock) — see `.claude/commands/`.
