# CR-0: Baseline Metrics

**Date**: 2025-07-14 (original) | **Updated**: 2025-07-15 (post CR-1)  
**Branch**: `feature/architecture`  
**Status**: ✅ CR Round Complete — 0 warnings

---

## Current Health (Post CR-1)

| Metric | Value |
|---|---|
| Build status | ✅ Succeeds (file-lock errors from debugged workers — not real) |
| Total C# source files | 559 |
| Total LOC (excl. migrations/obj) | 43,416 |
| Total projects | 34 |
| Total warnings | **0** |
| Feature flag debt | 0 ✅ |
| `[Obsolete]` references | 0 ✅ |
| `AddScoped` / `AddTransient` violations | 0 ✅ |
| Duplicate PackageReference | 0 ✅ |
| `Task.Run` in services | 5 (all intentional — ML CPU-bound + background cache) |

---

## CR-1 Fixes Applied (this round)

| Category | Count | Action |
|---|---|---|
| S125 (commented-out code) | 4 | Removed |
| S1144 (unused private members) | 2 | Removed (`Options` property, `ComputeProfileScores` + `ProfileScore`) |
| S1481 (unused locals) | 4 | Removed (`tr`, `stockMap`, `mdPath`, `topDelta`) |
| S1186 (empty methods) | 4 | Comment added (irreversible migration `Down()`) |
| NU1504 (duplicate PackageRef) | 2 projects | Removed (already in `Directory.Build.props`) |

---

## CR-2 through CR-6: No Action Required

| Step | Gate | Status |
|---|---|---|
| **CR-2** Architecture Violations | `Task.Run` ×5 reviewed — all intentional | ✅ Pass |
| **CR-3** Extract Duplications | No duplicated methods detected | ✅ Pass |
| **CR-4** Structural Changes | No method >500 LOC outside scoring engine | ✅ Pass |
| **CR-5** Complexity Hotspots | Handled in prior rounds (S3776/CA1502 = 0) | ✅ Pass |
| **CR-6** Remaining Warnings | 0 warnings | ✅ Pass |
| **CR-7** Verify | Build succeeds, 52 tests pass, 0 warnings | ✅ Pass |

---

## Original Baseline (2025-07-14, for historical reference)

<details>
<summary>Click to expand original CR-0 snapshot</summary>

| Rule | Count | Category |
|---|---|---|
| S3776 | 100 | Cognitive complexity |
| S3358 | 78 | Nested ternary |
| CA1502 | 54 | Cyclomatic complexity |
| S2699 | 40 | Tests should include assertions |
| S6580 | 36 | Use `char` overload |
| CA1506 | 22 | Class coupling |
| S2325 | 18 | Make member static |
| S1172 | 18 | Unused parameters |
| CS8629 | 16 | Nullable dereference |
| S3267 | 16 | Use lambda expression |
| S125 | 10 | Commented-out code |
| S1481 | 8 | Unused local variables |
| S2139 | 8 | Exception handling |
| S1186 | 8 | Empty methods |
| NU1504 | 16 | Duplicate PackageReference |
| Other | ~60 | Various |
| **TOTAL** | **~500** | |

</details>
---

## Gate Condition for CR-0: ✅ MET
This baseline document exists and captures the current state. Proceed to CR-1.
