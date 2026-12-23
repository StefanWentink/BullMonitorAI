# Signal Forge — parallel rebuild plan

**Status:** Architecture and execution plan in progress. A separate SignalForge solution contains application, infrastructure, portal API/static research prototype, Aspire AppHost and infrastructure tests. The portal and HTTPS AppHost were smoke-tested. A FINRA parser, downloader and durable import, a SQL Server model with migration, a sync worker and a portal sync page (`/sync.html`: queue, progress, cancel) exist. They were verified with 29 offline tests and a real run via a local SQL Server `SignalForge` database (a separate database; BullMonitor was not touched): a 59-day FINRA import, cancellation, duplicate rejection, an all-403 failure guard and worker-restart recovery. Progress is durable job state polled every 2 seconds. FINRA completion is provisional: the current client can classify denied 403/404 dates as missing files, and does not check imported dates for corrections; see the [source catalogue](SIGNALFORGE-DATA-SOURCE-CATALOG.md#critical-finra-quality-caveat). Only FINRA is a source so far; no calculation host exists. The AppHost runs the worker (which applies migrations on startup in development) and the portal. The AppHost still uses SDK 13.6.5 despite the installed CLI upgrade; warning ASPIRE010 remains and CLI-bundle-dependent features are unavailable.

**Product name:** Signal Forge. Project and namespace prefix: `SignalForge`.

**Backlog:** [SignalForge epics and acceptance criteria](../../BACKLOG.md#signalforge-rebuild).

**Legacy reference:** [BullMonitor roadmap](../../ROADMAP.md), [data-source incident and probes](../TipRanks-Analysis.md#incident-and-recovery-22-december-2026).

**SF-00 progress:** [Initial source-code inventory](SIGNALFORGE-LEGACY-INVENTORY.md); actual database and backup/restore remain unverified.

## 1. Purpose and decisions

Build a trustworthy, explainable investment-research application around data we can actually obtain, understand, retain and validate. Preserve the existing data and Aspire-based conventions while redesigning syncing, calculation, API and portal. Support learning both AI-assisted development and, where useful and permitted, AI features in the application.

**Agreed:** work in parallel in the existing repository; use new `SignalForge.*` projects for new infrastructure and services; copy, adapt and test any reused implementation in those projects instead of referencing BullMonitor implementation projects. Preserve the existing application and its data throughout the transition. Aspire remains the orchestration approach, with distinct syncing, calculation and portal responsibilities. For development, use the existing SQL Server instance with a separate SignalForge database, not the BullMonitor database.

**Not yet decided:** primary investment horizon and audience, stock universe, acceptable budget, deployment model, first production source, exact database name, access credentials, backup/recovery arrangement and data-retention policy. Do not treat 2–12 weeks, free-only access, a particular provider or a deployment target as approved requirements. Make these decisions before the affected implementation is committed.

**Why a parallel rebuild?** The current application contains valuable data and research, but the TipRanks outage exposed reliance on a fragile source and assumptions about freshness. Replacing a provider inside the existing scoring engine would retain those assumptions. A new track allows each part to be verified without destabilizing the current system.

## 2. Boundaries and project approach

Logical flow: **provider → sync → owned data → calculation/research → portal API → UI**. Aspire composes and observes the hosts; it is not the business boundary. The following project names are proposed, not a requirement to create empty layers:

| Project / application | Responsibility | Dependencies and exclusions |
|---|---|---|
| `SignalForge.AppHost` | Local orchestration and service/resource wiring | Composes hosts; no business logic |
| `SignalForge.ServiceDefaults` | Shared host observability, health and service configuration | No domain rules |
| `SignalForge.Domain` | Domain concepts and invariants | No EF, provider, HTTP or UI dependencies |
| `SignalForge.Application` | Use cases and application-owned ports | Depends on domain; no infrastructure implementation |
| `SignalForge.Infrastructure` | Persistence, source adapters and external clients | Implements application ports; hosts select registrations |
| `SignalForge.Sync` | Sync job host, scheduling and operation controls | Invokes use cases; no scoring decisions |
| `SignalForge.Calculation` | Historical datasets, features, experiments and calculation jobs | No provider fetches during a calculation |
| `SignalForge.Portal.Api` | Portal HTTP API and presentation contracts | Delegates to use cases; does not expose persistence entities |
| `SignalForge.Portal` | New portal application | Renders API responses; no duplicate scoring rules |

Split infrastructure further only when distinct responsibilities or dependencies justify it; every resulting new project must use the `SignalForge` prefix. Apply Clean Architecture within each feature: dependencies point inward, domain rules are testable without I/O, use cases orchestrate through ports, and implementations remain replaceable. Lifetimes, messaging, mediator usage and storage technology are engineering decisions to justify rather than automatic requirements. Keep the system small enough for a hobby project.

Copy selectively, with attribution to the original location and review of correctness, license and dependencies. A copy is a new SignalForge-owned implementation with its own tests and documentation; do not silently link legacy code or share a mutable implementation project. External libraries remain subject to normal license and dependency review.

## 3. Data safety and ownership

1. Inventory source tables, schemas, keys, row counts, date ranges, portfolios, identity mappings, provider history, and existing job writers. Do not treat a table name or an import timestamp as proof of data meaning or historical availability.
2. Verify backup **and restore** on an isolated copy before any migration experiment. Never run experimental migrations or cleanups against the only copy of user data.
3. Begin with a least-privilege, read-only legacy adapter and an isolated development database. New writes belong in a separate SignalForge database on the existing SQL Server instance, with independent migration ownership and credentials. Confirm the target database and access controls before connecting; do not allow both applications to write the same logical records.
4. Catalogue provenance, event/effective date, filing/publication and actual source-availability date where known, ingestion time, revisions and license restrictions. Unknown availability remains unknown; do not fabricate historical timestamps.
5. Reconcile imports by identity, counts and representative values; preserve corporate-action semantics and original records. Design resumable migration, verification, rollback, backup and recovery before any cutover. No automatic deletion or production cutover.

The initial EF model separates sync jobs, FINRA file retrievals and per-file volumes, retaining trade date, retrieval time and nullable source-publication time. Separate file records can represent later corrections; they do not themselves guarantee deduplication, correction detection, transactional imports, leases or restart recovery. SQL `rowversion` supports optimistic concurrency but is not a job claim mechanism. For example, two retrieved versions can have different volumes without silently overwriting the earlier record. The design-time factory intentionally targets an unusable placeholder server and is for offline migration generation only; no runtime connection, migration application or database creation is configured. Require an explicit, independently verified target and least-privilege credentials before enabling any database operation. The local EF CLI 10.0.5 warned that it is older than EF runtime 10.0.14; align tooling before relying on migrations operationally.

Historical records may still be useful even when exact point-in-time availability is unknown, but must be excluded from strict historical claims or reported separately with that limitation. Confirm retention and AI-use rights for each source, including historical TipRanks data.

## 4. Source discovery

Compare independent information categories rather than maximizing field count. For each dataset record provider and endpoint, live probe outcome, allowed uses, cost, rate limit, market/universe coverage, historical depth, update/publication lag, revisions, identifier mapping, supported export, maintenance risk and data-quality tests. Mark claims as verified, unverified or blocked; do not bypass access restrictions. See the [prioritized source catalogue](SIGNALFORGE-DATA-SOURCE-CATALOG.md) for current evidence and probe order.

### Multi-source ingestion architecture

FINRA is only the first vertical slice used to prove the pipeline; it is not the data strategy. The current priority is broad, deep history, with value judged later by analysis. Sources are independent adapters:

- **Shared layer:** sync jobs, a `DataSources` registry (a source can be marked retired without touching others, as with TipRanks) and `Retrievals` (origin, retrieved-at, published-at if known, SHA-256 content hash, length, record count, job). Never invent a publication time.
- **Per-source layer:** each adapter owns its parser, normalized tables and tests; tables are not forced into one generic shape. Source files such as FINRA reference a retrieval for provenance.
- **Raw first:** keep raw content (storage location and retention still to be decided) so parsers can be re-run. Corrections and revisions are new rows; event, publication and ingestion dates stay separate.
- **Legacy adapter:** BullMonitor data is imported read-only as another source, labelled as legacy with unreliable dates; it may be the only copy of the TipRanks history.

| Category | Candidates, not yet approved | Particular concern |
|---|---|---|
| Prices, volume and corporate actions | Existing Polygon/Massive integration; alternatives to research | Historical entitlement, adjustments, gaps and delisted securities |
| Company financials | SEC EDGAR | Filing date versus reporting period and amendments |
| Insiders | SEC Forms 3/4/5 | Accession/row identity, transaction codes, amendments and availability |
| Institutional ownership | SEC 13F | Reporting and bulk-publication lag; manager and issuer mapping |
| Short data | FINRA | Historical coverage and publication dates; volume is not short interest |
| Macro | FRED | Original release and revisions/vintages |
| Estimates, analyst actions and events | Alpha Vantage, Finnhub, Zacks, FMP and others | Coverage, historical entitlement, quotas and retention |
| News or sentiment | Sources to investigate | Licensing, historical availability, independence and AI rights |

Initial Polygon tests were synthetic; grouped-endpoint entitlement, limits and live behavior remain unverified. SEC requests from the prior investigation returned 403; no successful live insider import was demonstrated. See [prior probes](../TipRanks-Analysis.md#offline-recovery-and-data-quality-probes).

## 5. Historical research and scoring

A historical run must use only information demonstrably available by its decision timestamp. Specify exchange calendar/time zone, publication and revision policy, universe membership, delistings, corporate actions, execution time, currency, costs and missing-data treatment. Track what cannot be known and avoid unqualified historical performance claims. Snapshot or version inputs, feature definitions, configurations and results so experiments are reproducible.

Start with simple, explainable benchmarks: broad market/universe and transparent price or risk baselines as appropriate to the chosen goal. Introduce independent data categories one at a time; measure marginal benefit, coverage, stability, drawdown and sensitivity to costs across chronological training/validation/held-out periods. Avoid repeated selection on the holdout; reserve a genuinely untouched evaluation where feasible. Report uncertainty and negative results. No score weights or ML predictions are promoted solely because an in-sample result looks attractive.

Represent missing information as missing, not negative or neutral by default; expose freshness, source and coverage. Separate model results from human-readable AI explanations. Any AI usage requires licensed inputs, attributable outputs, evaluation and a clear failure mode; it is not a substitute for evidence.

## 6. Services and user experience

- **Sync:** durable, observable job state; source-specific quotas; idempotent imports; bounded retries; cancellation; partial failure and gap reporting. Choose a job store/scheduler only after evaluating operational needs.
- **Calculation:** repeatable jobs isolated from live source requests, explicit dataset/model versions, explainable features and backtest results. No shared mutable calculation state assumed.
- **Portal API:** versioned, use-case-oriented contracts; server-owned calculations; provenance, coverage and error states exposed consistently. Secure administrative operations before exposure.
- **Portal:** start with data health, sync results, research/baseline comparisons and a stock view linking results to inputs. Defer feature parity until it supports a validated use case. Preserve accessible, usable status and error reporting.

### Sync control and progress direction

Start with a single portal-facing API for both reads and sync controls, and a distinct background sync worker. Separate API areas and permissions; do not perform imports inside HTTP requests or create a separate deployable sync API without a demonstrated security, scaling or deployment need. The API and worker coordinate through application-owned ports and a durable job store, not direct worker-to-browser calls. Storage, scheduler and transport remain unselected; no job routes or worker exist yet.

The planned contract supports job submission, status retrieval, cancellation requests and progress events, with stable IDs, queued/running/completed/partial/failed/cancelled states, stages, counts, timestamps and explicit errors. A total or percentage is optional when unknowable. Progress streaming is a convenience over durable status: reconnecting clients must be able to recover state, and terminal results and cancellation outcomes must not be inferred from a disconnected stream. Include authentication and authorization for administrative controls before exposure; define duplicate submissions, concurrent execution, recovery and idempotent writes before implementation.

**Rationale and example:** keeping one API avoids a second deployment and duplicate frontend integration while the worker keeps long imports out of request lifetimes. If a browser closes during an import, durable job status must still show its actual result when the user returns; an in-memory-only progress feed cannot meet that requirement. A future separate API can reuse the application contracts when isolation is justified.

## 7. Phases and gates

Epic status and work ordering are owned by [BACKLOG.md](../../BACKLOG.md#signalforge-rebuild); this section defines the intended outcomes.

| Phase | Deliverable | Gate before moving forward |
|---|---|---|
| 0 — Preserve | Data/application inventory, ownership map, verified isolated restore | Backup and restore demonstrated; open product decisions recorded |
| 1 — Discover | Dataset catalogue and authorized small-scale probes | First dataset selected with terms, coverage, limits and actual access verified |
| 2 — Thin slice | Minimal SignalForge Aspire hosts, read-only legacy sample, isolated sync store and portal status | One authorized source can sync, resume and show provenance without changing legacy data |
| 3 — History | Point-in-time dataset and deterministic research pipeline | Future-data, revisions, missingness and reproducibility tests pass; unknown history disclosed |
| 4 — Score | Simple baseline, incremental model experiments and risk reporting | Out-of-sample comparison against agreed benchmarks with costs and limitations documented |
| 5 — Product | Purpose-built portal, APIs, portfolio use cases and optional AI | Each feature has traceable inputs, explicit confidence and tested failure states |
| 6 — Transition | Parallel operation, reconciliation, migration and cutover plan | User-approved cutover, verified restoration/rollback and no data loss |

Phases may overlap where safe, but dependent gates cannot be bypassed. The thin slice is not permission to connect new writers to the existing production data.

## 8. Lessons and references from BullMonitor

- [TipRanks incident and offline probes](../TipRanks-Analysis.md#offline-recovery-and-data-quality-probes): stale snapshots can influence scores; earliest-baseline fallback can introduce future data into historical scoring; real impact is not yet quantified.
- [Stock evaluation philosophy](../../.github/docs/STOCK-EVALUATION-PHILOSOPHY.md): captures original investment questions and favored signals. It describes an older scoring design and is a hypothesis source, not a SignalForge specification.
- [Scoring backtest findings](../../.github/skills/scoring-engine/BACKTEST-FINDINGS.md): contains prior experiments and their caveats; do not assume past selected weights generalize or are point-in-time safe.
- [BullMonitor project overview](../../.github/docs/PROJECT-OVERVIEW.md): inventory starting point. Verify against code because some architecture descriptions are historical.
- [BullMonitor backlog](../../BACKLOG.md): preserve feature history, test learnings and unresolved work. Legacy epics are not automatically SignalForge commitments.
- [ML backlog](../ML/ML_BACKLOG.md): prior ML results and prerequisites; reassess under the new datasets and validation protocol.

**Concrete difference:** Previously an old TipRanks baseline could contribute to a current score or be inserted into a historical computation. In SignalForge an input has explicit source and availability; a historical run either proves it existed by the decision time or marks it unavailable. A missing input is visible rather than silently made current. Exact score/rank effects must be measured, not assumed.

## 9. Documentation and governance

Keep this document as the architectural rationale and phase map; keep actionable epic status, dependencies and acceptance criteria in the central backlog. Update both as decisions or implementation change. Record data-source evidence, experiments and significant architecture decisions in their appropriate existing documentation areas, linking rather than duplicating claims. Label proposed, measured and superseded material clearly. Every scoring or architecture change records functional and technical rationale, an example of expected effect, tests and observed outcome.

Open decisions and blockers stay visible in the backlog. Do not delete existing documents, data, services or code simply because a replacement is planned.
