#!/usr/bin/env pwsh
<#
.SYNOPSIS
Re-train all enabled ML models with class weighting and disabled-model gating.

.DESCRIPTION
Runs POST /api/ml/models/train-all to retrain the ML models with the fixes applied:
- Class weighting (7x for <5% positives)
- 13 broken models disabled (gated via MlOptions.DisabledScenarios)
- 4 new feature columns in schema

.PARAMETER MlWorkerUrl
URL to the MlWorker service (default: http://localhost:5172)

.PARAMETER Timeout
Timeout in seconds for the training request (default: 3600 = 1 hour)

.EXAMPLE
.\Invoke-MlRetraining.ps1
# Uses default http://localhost:5172 and 1-hour timeout

.EXAMPLE
.\Invoke-MlRetraining.ps1 -MlWorkerUrl "http://ml.example.com:5172" -Timeout 7200
#>

param(
    [string]$MlWorkerUrl = "http://localhost:5172",
    [int]$Timeout = 3600
)

$ErrorActionPreference = "Stop"

Write-Host "╔════════════════════════════════════════════════════════════════════════╗"
Write-Host "║                 ML Model Retraining with Fixes Applied                 ║"
Write-Host "╚════════════════════════════════════════════════════════════════════════╝"
Write-Host ""
Write-Host "Configuration:"
Write-Host "  MlWorker URL:  $MlWorkerUrl"
Write-Host "  Timeout:       $Timeout seconds"
Write-Host "  Fixes Applied:"
Write-Host "    ✓ Class weighting for imbalanced datasets (7x for <5%% positives)"
Write-Host "    ✓ 13 broken models disabled (breakout, penny, risk, consensus)"
Write-Host "    ✓ 4 new feature columns added (volatility, sector, insider 30d)"
Write-Host ""

Write-Host "Starting training run..."
Write-Host ""

try {
    $uri = "$MlWorkerUrl/api/ml/models/train-all"

    Write-Host "POST $uri"

    $response = Invoke-WebRequest -Uri $uri `
        -Method Post `
        -TimeoutSec $Timeout `
        -ContentType "application/json" `
        -ErrorAction Stop

    Write-Host ""
    Write-Host "✓ Training started successfully"
    Write-Host ""
    Write-Host "Response:"
    Write-Host ($response.Content | ConvertFrom-Json | ConvertTo-Json -Depth 10)
    Write-Host ""
    Write-Host "╔════════════════════════════════════════════════════════════════════════╗"
    Write-Host "║                      Training in progress...                          ║"
    Write-Host "╚════════════════════════════════════════════════════════════════════════╝"
    Write-Host ""
    Write-Host "To monitor progress:"
    Write-Host "  • Logs:   dotnet logs | grep RisePredictionTrainer"
    Write-Host "  • Status: GET $MlWorkerUrl/api/ml/models/train-status"
    Write-Host "  • Admin:  http://localhost:5173 → ML Models"
    Write-Host ""
    Write-Host "Expected to complete in 20–40 minutes for ~1M+ rows per model."

}
catch {
    Write-Host ""
    Write-Host "✗ Training request failed"
    Write-Host ""
    Write-Host "Error: $_"
    Write-Host ""

    if ($_.Exception.Response.StatusCode) {
        Write-Host "Status Code: $($_.Exception.Response.StatusCode)"
    }

    Write-Host ""
    Write-Host "Troubleshooting:"
    Write-Host "  • Is MlWorker running? Check: http://localhost:5172/health"
    Write-Host "  • Is database connected? Check logs for connection errors"
    Write-Host "  • Are model directories writable? Check: src/BullMonitor.MlWorker/models/"
    Write-Host ""

    exit 1
}
