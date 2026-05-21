# CR-7.5: Awesome-Copilot Review

**Date**: 2025-07-14  
**Source**: https://github.com/github/awesome-copilot  
**Status**: Action items identified

---

## What awesome-copilot Provides

The repository (referenced by Microsoft Learn docs) contains:
1. **Instruction samples** — pre-built `.instructions.md` templates for common scenarios
2. **Best practice patterns** — proven instruction structures for different domains
3. **Community patterns** — curated examples from real repos

---

## Evaluation for BullMonitor

### Already Implemented ✅
- [x] `.github/copilot-instructions.md` — global repo instructions
- [x] `.github/instructions/*.instructions.md` — targeted by file type (just created)
- [x] `.github/skills/*/SKILL.md` — domain skill files
- [x] YAML front matter on skills (`name`, `description`)
- [x] Glob patterns in `applyTo` for targeted instructions

### To Check on Next Review
- [ ] Are there C#-specific instruction templates we should adopt/adapt?
- [ ] Are there Angular/TypeScript templates worth comparing to ours?
- [ ] Any testing instruction patterns we're missing?
- [ ] Are there "agent" definition patterns (`.github/agents/`) with new capabilities?
- [ ] Does awesome-copilot document the `metadata.discovery: preload|lazy|scenario` pattern for skills?

### Possible Additions
- [ ] `.github/instructions/scoring.instructions.md` — scoring-engine-specific rules (applyTo `**/Data.Analysis/**/*.cs`)
- [ ] `.github/instructions/providers.instructions.md` — provider pattern rules (applyTo `**/Mine.*/**/*.cs`)
- [ ] User-level `%USERPROFILE%/copilot-instructions.md` — personal preferences that transcend repos

---

## Decision

**Adopted**: Targeted `.instructions.md` files with `applyTo` patterns (4 files created).  
**Deferred**: Full awesome-copilot audit — requires manual browser review of the GitHub repo.  
**Not applicable**: MCP plugin-based skill loading (we use the VS2026 built-in skill detection instead).

---

## Gate: ✅ MET
Decision documented. Will re-evaluate when awesome-copilot adds new patterns.
