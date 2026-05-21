# Copilot Instructions

> This file is the **routing hub** — it tells Copilot where to find detailed rules.
> Keep this file short. Deep content lives in sub-files.

## Quick References

| What | Where |
|---|---|
| Workflow & behavioral rules | `.github/instructions/copilot-workflow.instructions.md` |
| C# coding standards | `.github/instructions/csharp.instructions.md` |
| Angular standards | `.github/instructions/angular.instructions.md` |
| EF migration rules | `.github/instructions/ef-migrations.instructions.md` |
| Test conventions | `.github/instructions/tests.instructions.md` |
| Cleaning Routine (CR) | `.github/skills/code-health-analysis/SKILL.md` (v3.0) |
| Skill file index | `.github/docs/SKILL-INDEX.md` |
| Project layout & placement | `.github/docs/PROJECT-OVERVIEW.md` |
| Evaluation philosophy | `.github/docs/STOCK-EVALUATION-PHILOSOPHY.md` |
| Roadmap & vision | `ROADMAP.md` |
| All open work | `BACKLOG.md` |
| ADRs & baselines | `.github/docs/architecture/` |
| Research findings | `.github/docs/research/` |

## Coding Standards (Summary)

PascalCase primary-constructor params, camelCase method params, no abbreviations, singletons only, `IFactory<DbContext>`, propagate CancellationToken, no `Task.Run` in services. Full rules auto-attached by file type from `.github/instructions/`.

## Cleaning Routine

CR-0 → CR-0.5 → CR-1 → CR-2 → CR-3 → CR-4 → CR-5 → CR-6 → CR-7 → CR-7.5. Never skip or reorder. Gates: no method >100 LOC, no similar-behavior duplication, CC≤25, progressive warning reduction each round. See `.github/skills/code-health-analysis/SKILL.md` for full methodology.
