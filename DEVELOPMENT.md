# BullMonitor – Developer Startup Guide

## Architecture overview

```
┌─────────────────────────────┐        ┌────────────────────────────────┐
│  Angular 19 UI              │        │  ASP.NET Core 10 API           │
│  http://localhost:4200      │──/api──▶│  http://localhost:5267         │
│  ui/                        │        │  src/BullMonitor.Api           │
└─────────────────────────────┘        └────────────────────────────────┘
          ▲                                          │
   ng serve (terminal)                    Visual Studio / dotnet run
                                                     │
                                          SQL Server / LocalDB
```

The Angular dev server **proxies** every `/api/*` call to the .NET API via
`ui/proxy.conf.json` — you never need to change any URL in the UI.

---

## Prerequisites

| Tool | Version | Check |
|------|---------|-------|
| .NET SDK | 10.x | `dotnet --version` |
| SQL Server or LocalDB | any recent | `sqllocaldb info` |
| Node.js | 18 LTS or 20 LTS (avoid odd-numbered) | `node --version` |
| npm | 9+ | `npm --version` |
| Angular CLI | 19 (global) | `ng version` |

> **Install Angular CLI once:**
> ```powershell
> npm install -g @angular/cli@19
> ```

---

## One-time setup

### 1. Apply EF Core database migrations

Open a **Developer PowerShell** terminal (or any shell with .NET on the PATH):

```powershell
cd D:\repos\BullMonitor\repo1
dotnet ef database update --project src\BullMonitor.Data.EF --startup-project src\BullMonitor.Api
```

This creates the `BullMonitor` database on `(localdb)\mssqllocaldb` using the
connection string in `appsettings.json`.  
If you prefer a full SQL Server instance, override the connection string in
`src\BullMonitor.Api\appsettings.Local.json` (already exists, change `Server=.`
to your instance name).

### 2. Verify local secrets

`src\BullMonitor.Api\appsettings.Local.json` is **not committed** (git-ignored).
Make sure it contains valid values for:

```json
{
  "FinancialModelingPrep": { "ApiKey": "<your FMP key>" },
  "TipRanks":              { "Cookie": "<your TipRanks cookie string>" }
}
```

> **Note:** FMP free tier is limited to **100 requests/day** — it is not used for
> bulk price syncs; only the per-stock detail enrichment calls hit FMP.

---

## Starting the application

### Option A — Visual Studio + separate terminal (recommended)

**Step 1 — Start the API in Visual Studio**

1. Open `BullMonitor.sln` in Visual Studio 2026.
2. Set `BullMonitor.Api` as the startup project (right-click → *Set as Startup Project*).
3. Select the **`http`** launch profile (the toolbar dropdown next to the run button).
4. Press **F5** (debug) or **Ctrl+F5** (run without debug).

The API starts at `http://localhost:5267`.  
The Scalar API explorer opens automatically at `http://localhost:5267/scalar/v1`.

**Step 2 — Start the Angular UI in a terminal**

Open any terminal (PowerShell, the VS *Developer PowerShell*, or VS Code's integrated terminal):

```powershell
cd D:\repos\BullMonitor\repo1\ui
npm start
```

`npm start` runs `ng serve --proxy-config proxy.conf.json` (wired in `package.json`).  
The UI becomes available at **`http://localhost:4200`**.

---

### Option B — Everything from the command line (no Visual Studio needed)

Open **two** separate terminal windows:

**Terminal 1 — API**
```powershell
cd D:\repos\BullMonitor\repo1
dotnet run --project src\BullMonitor.Api --launch-profile http
```

**Terminal 2 — UI**
```powershell
cd D:\repos\BullMonitor\repo1\ui
npm start
```

---

### Option C — VS Code for the UI alongside Visual Studio for the API

1. Start the API in Visual Studio as in Option A, Step 1.
2. Open VS Code:
   ```powershell
   code D:\repos\BullMonitor\repo1\ui
   ```
3. Open the integrated terminal in VS Code (**Ctrl+\`**) and run:
   ```powershell
   npm start
   ```

This is the **recommended workflow** if you want Angular IntelliSense, the Angular
Language Service extension, and the VS Code debugger for TypeScript — while keeping
the full Visual Studio experience for the C# backend.

---

## Accessing the application

| URL | Description |
|-----|-------------|
| `http://localhost:4200` | Angular UI — stock list |
| `http://localhost:4200/stocks/:symbol` | Stock detail page |
| `http://localhost:5267/scalar/v1` | Scalar API explorer (REST docs + try-it) |
| `http://localhost:5267/api/analysis` | Raw JSON — ranked stock list |
| `http://localhost:5267/api/analysis/AAPL` | Raw JSON — single stock detail |

---

## Development workflow tips

### Hot reload
- **API**: Both `dotnet watch` and Visual Studio hot reload are active in `Development`.
- **UI**: `ng serve` watches all TypeScript/SCSS/HTML files and reloads the browser automatically.

### Running backend unit tests
```powershell
cd D:\repos\BullMonitor\repo1
dotnet test
```
Or use the Visual Studio **Test Explorer** (`Ctrl+E, T`).

### Building the UI for production
```powershell
cd D:\repos\BullMonitor\repo1\ui
ng build --configuration=production
```
Output lands in `ui/dist/bullmonitor-ui/browser/`.

### Checking API health without the UI
```powershell
# List all stocks (returns JSON)
Invoke-RestMethod http://localhost:5267/api/analysis | Select-Object -First 3

# Single stock
Invoke-RestMethod http://localhost:5267/api/analysis/MSFT
```

---

## Troubleshooting

| Symptom | Cause | Fix |
|---------|-------|-----|
| UI shows "Failed to load stock data" | API not running | Start the API first (Step 1) |
| API returns 500 on first run | Database not migrated | Run `dotnet ef database update` |
| CORS error in browser console | API port mismatch | Verify API is on `5267`; check `proxy.conf.json` and `Program.cs` `AddCors` |
| `ng: command not found` | Angular CLI not installed globally | `npm install -g @angular/cli@19` |
| Port 5267 already in use | Another API instance running | Stop it or change `applicationUrl` in `launchSettings.json` and `proxy.conf.json` |
| Stale data / no scores | No data imported yet | Use the import endpoints via Scalar to pull Zacks / TipRanks data |
