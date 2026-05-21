# E-18 Design: Service Boundary Separation

## Problem

The single `BullMonitor.Api` process runs portal reads, sync orchestration, and ML training on the same thread pool, memory space, and DB connection pool. ML training (159K+ rows, LightGBM tree building) saturates CPU and memory, causing portal HTTP requests to queue and stock detail pages to take 5-10+ seconds.

## Decision

Split into two processes — a read-only **API** for the portal and a **Worker** for sync + ML training.

### Key Choices

- **Two processes, not three**: Sync and ML don't run simultaneously (both manually triggered).
- **No service bus**: HTTP triggers between API and Worker. Upgrade to queue only if needed for deployment topology.
- **Aspire orchestration**: Both services in `BullMonitor.AppHost`.
- **Shared SQL Server**: Worker uses heavier batched writes; API uses read-optimised queries.

## Endpoint Classification

| Boundary | Endpoint Group | Count | Notes |
|---|---|---|---|
| **Portal (API)** | `/api/analysis/*` | 10 GET | Scoring, leaderboard, conviction picks |
| | `/api/stocks/*` | 4 GET | Stock lookup |
| | `/api/portfolio/*` | 9 GET/POST/DELETE | Portfolio management |
| | `/api/refs/*`, `/api/rates/*`, `/api/macro/*` | 5 GET | Reference data |
| | `/api/ml/models`, `/predict`, `/status` | 3 GET | ML inference (read-only) |
| **Worker** | `/api/sync/*` | 16 POST + 1 GET | All sync triggers + progress |
| | `/api/ml/train*` | 3 POST | ML training triggers |
| | `/api/seed/*` | 1 POST | Database seeding |

## Sub-Stories

| ID | Title | Effort |
|---|---|---|
| E-18.1 | Create `BullMonitor.Worker` project | S |
| E-18.2 | Trim `BullMonitor.Api` (remove sync/ML-training) | S |
| E-18.3 | Aspire AppHost orchestration | S |
| E-18.4 | Frontend proxy routing | S |
| E-18.5 | Sync progress from Worker | XS |
| E-18.6 | ML training session from Worker | XS |

## Acceptance Criteria

- [ ] Worker process runs sync and ML training independently
- [ ] Api serves portal reads without competition from sync/ML
- [ ] Stock detail page < 1s during ML training on Worker
- [ ] Both services visible in Aspire dashboard
- [ ] Single-process fallback for simple dev setups
