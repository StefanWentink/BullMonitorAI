# E-24 Design: Weekly Snapshot Compaction

## Problem

`TipRanksRating` and `ZacksRating` snapshots stored daily — within a week values barely change, creating 5–7 near-identical rows per stock per week with no analytical value.

## Approach

For each completed week (Mon–Sun): keep only the first record, set its date to Monday, delete the rest. Current (running) week is never touched.

## Implementation Steps

### Step 1 — Discover weeks with work

`GetNonMondayDatesExcludingCurrentWeek()` → returns dates where `DATEPART(dw, Date) != 2 AND Date < @thisMonday`.

### Step 2 — Get compactable records

`GetCompactionCandidates(DateOnly weekMonday)` → all records in `[monday, monday+7)`, grouped by StockId.

### Step 3 — Compact

Per stock per week:
1. If any record is on Monday → keep it, delete others.
2. If none on Monday → update earliest record's Date to Monday, delete others.

### Step 4 — Orchestration

`SnapshotCompactionService`:
- `CompactAll(ct)` — all historical weeks
- `CompactPreviousWeek(ct)` — last week only

Endpoints: `POST /sync/compact-snapshots` and `POST /sync/compact-snapshots/all`.

## Design Notes

- Idempotent (no work when all dates are Monday)
- Follows QueryService pattern (no raw SQL)
- Logs rows deleted/updated per table per week
- Dry-run mode for initial validation

## Acceptance Criteria

- [ ] Compaction for completed weeks only
- [ ] Historical one-time compaction runs successfully
- [ ] Current week never touched
- [ ] Rows-deleted logged per table per week
- [ ] Dry-run mode available
