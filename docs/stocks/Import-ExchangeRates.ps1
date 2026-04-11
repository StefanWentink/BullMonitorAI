<#
.SYNOPSIS
    Imports ECB daily USD/EUR exchange rates from usd.xml into the ExchangeRateHistory table.

.DESCRIPTION
    The usd.xml file is in SDMX-Compact format published by the European Central Bank.
    Each <Obs> element holds:
        TIME_PERIOD = date (yyyy-MM-dd)
        OBS_VALUE   = USD per 1 EUR  →  stored as EurToUsd
    UsdToEur is derived as 1 / OBS_VALUE.

    The script loads existing dates first and skips them, then inserts new rows in
    batches of 500. Safe to run multiple times (idempotent).

.PARAMETER XmlPath
    Path to the ECB exchange-rate XML file. Defaults to usd.xml in the same folder.

.PARAMETER ConnectionString
    Full ADO.NET connection string. If omitted, uses the Server + Database parameters.

.PARAMETER Server
    SQL Server instance name. Default: . (local default instance)

.PARAMETER Database
    Database name. Default: BullMonitor

.EXAMPLE
    .\Import-ExchangeRates.ps1

.EXAMPLE
    .\Import-ExchangeRates.ps1 -Server "(localdb)\mssqllocaldb" -Database BullMonitor

.EXAMPLE
    .\Import-ExchangeRates.ps1 -ConnectionString "Server=.;Database=BullMonitor;Integrated Security=true;TrustServerCertificate=true;"
#>
param(
    [string] $XmlPath          = "$PSScriptRoot\usd.xml",
    [string] $ConnectionString = "",
    [string] $Server           = ".",
    [string] $Database         = "BullMonitor"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# ── Build connection string ────────────────────────────────────────────────────
if (-not $ConnectionString) {
    $ConnectionString = "Server=$Server;Database=$Database;Integrated Security=true;TrustServerCertificate=true;Encrypt=false;"
}

# ── Parse XML ─────────────────────────────────────────────────────────────────
if (-not (Test-Path $XmlPath)) {
    Write-Error "File not found: $XmlPath"
    exit 1
}

Write-Host "Reading $XmlPath ..."
[xml] $doc = Get-Content $XmlPath -Raw -Encoding UTF8

$nsMap = @{
    msg = 'http://www.SDMX.org/resources/SDMXML/schemas/v2_0/message'
    ecb = 'http://www.ecb.europa.eu/vocabulary/stats/exr/1'
}

# Only keep observations with OBS_STATUS = 'A' (normal/official readings)
$observations = Select-Xml -Xml $doc -Namespace $nsMap -XPath '//ecb:Obs' |
    Select-Object -ExpandProperty Node |
    Where-Object { $_.OBS_STATUS -eq 'A' }

Write-Host "Found $($observations.Count) observations in the file."

# ── Connect ───────────────────────────────────────────────────────────────────
Add-Type -AssemblyName System.Data

$conn = New-Object System.Data.SqlClient.SqlConnection $ConnectionString
$conn.Open()
Write-Host "Connected to: $($conn.DataSource) / $($conn.Database)"

# ── Load existing dates (avoid duplicates) ────────────────────────────────────
$existingDates = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
$cmdRead = $conn.CreateCommand()
$cmdRead.CommandText = "SELECT CONVERT(varchar(10), [Date], 120) FROM ExchangeRateHistory"
$reader = $cmdRead.ExecuteReader()
while ($reader.Read()) { [void] $existingDates.Add($reader.GetString(0)) }
$reader.Close()
Write-Host "Existing rows in database: $($existingDates.Count)"

# ── Batch insert ──────────────────────────────────────────────────────────────
$batchSize = 500
$rows      = [System.Collections.Generic.List[string]]::new()
$inserted  = 0
$skipped   = 0

function Invoke-Flush {
    if ($rows.Count -eq 0) { return }
    $sql = "INSERT INTO ExchangeRateHistory ([Date], UsdToEur, EurToUsd, CreatedAt) VALUES " +
           ($rows -join ",`r`n")
    $cmdInsert = $conn.CreateCommand()
    $cmdInsert.CommandText = $sql
    [void] $cmdInsert.ExecuteNonQuery()
    $rows.Clear()
}

foreach ($o in $observations) {
    $dateStr = $o.TIME_PERIOD                          # already 'yyyy-MM-dd'

    if ($existingDates.Contains($dateStr)) {
        $skipped++
        continue
    }

    $eurToUsd = [decimal] $o.OBS_VALUE
    $usdToEur = [math]::Round(1.0 / $eurToUsd, 6)

    $rows.Add("('$dateStr', $usdToEur, $eurToUsd, GETUTCDATE())")
    $inserted++

    if ($rows.Count -ge $batchSize) { Invoke-Flush }
}

Invoke-Flush

$conn.Close()

Write-Host ""
Write-Host "Done." -ForegroundColor Green
Write-Host "  Inserted : $inserted"
Write-Host "  Skipped  : $skipped (already in database)"
