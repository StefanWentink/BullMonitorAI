---
name: github-actions-ci
description: >-
  GitHub Actions CI/CD pipeline for BullMonitor — .NET 10 build, test, EF migrations, Docker publish, branch strategy
---

# GitHub Actions CI/CD — BullMonitor Reference

## When to read this file
Read before any work involving:
- Adding or modifying `.github/workflows/*.yml`
- Setting up a new project that needs build/test coverage
- Adding Docker image publishing for API or SyncWorker
- Running EF Core migrations in CI

---

## Repository layout for workflows

```
.github/
  workflows/
    ci.yml          ← build + test on every PR and push to main/feature/*
    publish.yml     ← Docker image build + push on merge to main
    migrate.yml     ← EF migrations check (optional, runs on DB schema changes)
```

---

## `ci.yml` — build and test

```yaml
name: CI

on:
  push:
    branches: [main, "feature/**"]
  pull_request:
    branches: [main]

jobs:
  build-and-test:
    runs-on: ubuntu-latest

    steps:
      - uses: actions/checkout@v4

      - name: Setup .NET 10
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: "10.0.x"

      - name: Restore
        run: dotnet restore BullMonitor.sln

      - name: Build
        run: dotnet build BullMonitor.sln --no-restore --configuration Release

      - name: Test
        run: dotnet test BullMonitor.sln --no-build --configuration Release --verbosity normal
```

### Rules
- Always target `ubuntu-latest` — avoids Windows-only path issues and is faster.
- Use `dotnet-version: "10.0.x"` — floating patch keeps it on latest .NET 10.
- `--no-restore` on build and `--no-build` on test — avoids redundant restores in sequence.
- Never use `dotnet run` in CI — always build first, then test.

---

## `publish.yml` — Docker image

```yaml
name: Publish

on:
  push:
    branches: [main]

env:
  REGISTRY: ghcr.io
  IMAGE_NAME: ${{ github.repository }}

jobs:
  publish:
    runs-on: ubuntu-latest
    permissions:
      contents: read
      packages: write

    steps:
      - uses: actions/checkout@v4

      - name: Log in to GHCR
        uses: docker/login-action@v3
        with:
          registry: ${{ env.REGISTRY }}
          username: ${{ github.actor }}
          password: ${{ secrets.GITHUB_TOKEN }}

      - name: Build and push API image
        uses: docker/build-push-action@v5
        with:
          context: .
          file: src/BullMonitor.Api/Dockerfile
          push: true
          tags: |
            ${{ env.REGISTRY }}/${{ env.IMAGE_NAME }}/api:latest
            ${{ env.REGISTRY }}/${{ env.IMAGE_NAME }}/api:${{ github.sha }}

      - name: Build and push SyncWorker image
        uses: docker/build-push-action@v5
        with:
          context: .
          file: src/BullMonitor.SyncWorker/Dockerfile
          push: true
          tags: |
            ${{ env.REGISTRY }}/${{ env.IMAGE_NAME }}/syncworker:latest
            ${{ env.REGISTRY }}/${{ env.IMAGE_NAME }}/syncworker:${{ github.sha }}
```

---

## `migrate.yml` — EF migration check

Runs `dotnet ef migrations list` to verify there are no pending unapplied migrations without actually applying them (the actual migration is applied at startup via `MigrateAsync`).

```yaml
name: EF Migration Check

on:
  pull_request:
    paths:
      - "src/BullMonitor.Data.EF/Migrations/**"
      - "src/BullMonitor.Data.Abstractions/Entities/**"

jobs:
  migration-check:
    runs-on: ubuntu-latest

    steps:
      - uses: actions/checkout@v4

      - name: Setup .NET 10
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: "10.0.x"

      - name: Install EF tools
        run: dotnet tool install --global dotnet-ef

      - name: Restore
        run: dotnet restore BullMonitor.sln

      - name: List migrations (verify no pending)
        run: |
          dotnet ef migrations list \
            --project src/BullMonitor.Data.EF \
            --startup-project src/BullMonitor.Api \
            --no-build
        env:
          ConnectionStrings__BullMonitor: "Server=.;Database=BullMonitor;Trusted_Connection=true;"
```

---

## Dockerfile conventions

Each runnable project has its own `Dockerfile` at `src/<Project>/Dockerfile`.  
Always use multi-stage builds with the official .NET 10 images:

```dockerfile
# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/BullMonitor.Api/BullMonitor.Api.csproj \
    -c Release -o /app/publish --no-self-contained

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "BullMonitor.Api.dll"]
```

- Copy the entire repo context (solution-level `COPY .`) so project references resolve.
- Never install SDK in the runtime image.
- Never embed secrets in the Dockerfile — use environment variables or Azure Key Vault references.

---

## Secrets management

| Secret | Where to store |
|---|---|
| `ConnectionStrings__BullMonitor` | GitHub Actions secret → injected as env var |
| TipRanks cookie | GitHub Actions secret `TIPRANKS_COOKIE` |
| FMP API key | GitHub Actions secret `FMP_API_KEY` |
| Redis connection | Injected via Aspire manifest in production |

Never commit secrets or `.env` files. Add `.env` to `.gitignore`.

---

## Branch strategy

| Branch | Triggers | Action |
|---|---|---|
| `feature/**` | Push | CI only (build + test) |
| `main` | Push (merged PR) | CI + Docker publish |
| PR to `main` | Pull request | CI + migration check |

Use squash-merge to keep `main` history linear. Tag releases as `v{major}.{minor}.{patch}`.
