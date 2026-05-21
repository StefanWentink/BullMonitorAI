---
description: C# and .NET 10 coding standards for BullMonitor
applyTo: "**/*.cs"
---

# C# Standards

## Naming
- Primary-constructor parameters: **PascalCase** (these are fields)
- Method parameters: **camelCase**
- No abbreviations: `cancellationToken` not `ct`, `cancellation` not `ct`
- Private helpers: descriptive verb phrases (`FetchAndInsertPrices`, `ComputeAndAssignRsRatings`)
- Static helpers: `internal` by preference, not `public` unless cross-project access required

## Patterns
- Use **primary constructors** for all services
- Prefer **expression-bodied members** for single-expression methods
- Use **pattern matching** (`is`, `switch`) over explicit null checks
- Use `DateOnly` / `TimeOnly` for date-only concepts — never `DateTime`
- Async methods must propagate `CancellationToken` to every awaitable call
- Never `Task.Run` from a service — only via `SyncEndpointHelper.AcceptAsync`

## DI Lifetime
- **All services are stateless singletons** — register with `AddSingleton`
- Never `AddScoped` or `AddTransient`
- Never inject `DbContext` directly — use `IFactory<BullMonitorDbContext>` and `await using`
- `IMemoryCache`, `ILogger<T>`, `IOptions<T>` are all singleton-safe

## Scoring Engine
- Pure static — no I/O, no DI
- Sub-scores return `ScoreResult?` — null = data unavailable (not zero)
- `WeightedScore` re-normalises dynamically when inputs null — never hardcode 0
- Score modifiers applied **after** `WeightedScore`, never inside it
- New signals → add weight to `StockAnalysisOptions` as configurable property
- Market-wide signals (FRED, VIX) do NOT go in scoring engine — they don't differentiate stocks

## Provider Pattern
- Providers implement `IExternalDataProvider<ProviderResult<TData>>`
- Stateless — no instance state beyond injected options
- Never throw from `GetSnapshot` — wrap in `ProviderResultFactory.CreateFailure`

## Access Modifiers
- Static helpers: `internal` unless cross-project
- Do not suppress S1133 warnings — mark dead code for removal instead
