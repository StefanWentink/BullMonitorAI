---
description: EF Core migration rules
applyTo: "**/Migrations/**"
---

# Migration Rules

- Migrations are **never manually written** — always generated via `dotnet ef`
- Generate with: `dotnet ef migrations add <Name> --project src\BullMonitor.Data.EF --startup-project src\BullMonitor.Api`
- Entities live in `BullMonitor.Data.Abstractions/Entities/`
- Fluent configuration lives in `BullMonitor.Data.EF/Configurations/`
- Migration files are excluded from analyzers (generated code)
- Do not edit migration files after creation — create a new migration instead
