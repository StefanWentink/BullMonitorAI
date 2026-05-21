# BullMonitor Documentation Architecture

## Structure

```
.github/
├── copilot-instructions.md          # SLIM: routing hub with pointers only (~40 lines)
├── instructions/                    # Auto-attached instructions (VS2026 applyTo globs)
│   ├── copilot-workflow.instructions.md  # Behavioral rules & iteration protocol
│   ├── csharp.instructions.md       # C# coding standards (applyTo: **/*.cs)
│   ├── angular.instructions.md      # Angular conventions (applyTo: ui/**/*.ts, ui/**/*.html)
│   ├── ef-migrations.instructions.md # EF migration rules (applyTo: **/Migrations/**)
│   └── tests.instructions.md        # Test conventions (applyTo: tst/**/*.cs)
├── skills/                          # Domain knowledge — read on demand by skill name
│   └── {topic}/SKILL.md             # Detailed technical reference per domain
├── docs/                            # Living project documentation
│   ├── SKILL-INDEX.md               # Complete skill file listing
│   ├── PROJECT-OVERVIEW.md          # Project layout, placement rules, perf notes
│   ├── STOCK-EVALUATION-PHILOSOPHY.md # Scoring philosophy, trusted signals
│   ├── DOCUMENTATION-ARCHITECTURE.md  # This file
│   ├── architecture/                # ADRs + structural docs + design specs
│   │   ├── ADR-001-four-pillar-scoring.md
│   │   ├── ADR-002-breakout-weight-changes.md
│   │   ├── CR-0-baseline-metrics.md
│   │   ├── E-18-service-boundary-design.md
│   │   └── E-24-snapshot-compaction-design.md
│   ├── research/                    # Backtest findings, empirical evidence
│   │   ├── breakout-fingerprint-findings.md
│   │   └── skip-period-quintile-findings.md
│   └── changelog/                   # Per-phase completion summaries
│       └── PHASE-1-COMPLETE.md
├── agents/                          # Agent definitions
│   └── bullmonitor.agent.md
└── plugin/                          # MCP plugin config
    └── plugin.json

root/
├── README.md                        # Public-facing project description
├── ROADMAP.md                       # Vision, architecture snapshot, what's next
├── BACKLOG.md                       # All open work items (scannable)
└── DEVELOPMENT.md                   # Getting started, build, deploy

docs/                                # External data references (API probes, schemas)
└── tipranks-api-v2/probes/          # Raw JSON samples from providers

tst/docs/                            # Test output artifacts (generated, not authored)
└── BacktestResults/                 # CSV/MD outputs from backtest runs
```

## Principles

### 1. Single Responsibility per File
Each file has ONE purpose. No mixing of coding standards with project layout with roadmap.

### 2. Auto-attach via `.instructions.md`
Use Visual Studio 2026's `applyTo` glob patterns so relevant rules are automatically included
in Copilot context when editing specific file types — no need to reference them manually.

### 3. Skills = Deep Reference (read on demand)
Skills are for when Copilot needs detailed domain knowledge. They're explicitly loaded via
the skill list in `copilot-instructions.md`. Keep them detailed and technical.

### 4. Instructions = Always-on Rules (auto-attached)
Instructions are brief, actionable rules that apply to every edit in matching files.
Keep them under 100 lines. No explanations — just rules.

### 5. ADRs for Architecture Decisions
Every non-trivial architecture or scoring change gets an ADR documenting:
- Context (what problem)
- Decision (what we chose)
- Consequences (what changes)
- Evidence (empirical data if available)

### 6. Research = Summarized Findings
Raw backtest CSVs stay in `tst/docs/BacktestResults/`. But summarized, actionable findings
get a human-readable doc in `.github/docs/research/`.

---

## CR Step: Documentation Cleanup

Added to the CR methodology between CR-0 and CR-1:

### CR-0.5: Documentation Restructure
**Goal**: Ensure documentation is current, non-duplicated, and discoverable.

| Action | Output |
|---|---|
| Audit all .md files for stale/duplicate content | Deletion list |
| Extract coding standards from copilot-instructions → .instructions.md files | Targeted instruction files |
| Extract ADR-worthy decisions from docs/ and chat history | ADR files |
| Summarize raw research outputs | Research summary docs |
| Update skill files if domain knowledge changed | Updated SKILL.md |
| Slim down copilot-instructions.md to pointer + identity | Leaner global instructions |

**Gate**: No duplicate content across files. Every doc has a single owner.

### CR-7.5: Awesome-Copilot Review
**Goal**: Check https://github.com/github/awesome-copilot for useful additions.

| Action | Output |
|---|---|
| Review awesome-copilot instruction samples | Adoption list |
| Check for applicable .instructions.md templates | New/improved instruction files |
| Review prompt engineering patterns | Updated copilot-instructions if applicable |

**Gate**: Decision documented (adopted / not applicable / deferred).
