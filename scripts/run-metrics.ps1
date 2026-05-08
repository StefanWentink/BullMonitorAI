#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Generates code metrics for the BullMonitor solution and produces a summary report.

.DESCRIPTION
    Uses Microsoft.CodeAnalysis.Metrics (msbuild /t:Metrics) to generate XML metrics,
    then parses and summarizes complexity hotspots, method lengths, and class coupling.

.PARAMETER OutputPath
    Directory for the metrics XML and summary report. Defaults to docs/architecture.

.PARAMETER ThresholdCC
    Cyclomatic complexity warning threshold. Defaults to 15.

.PARAMETER ThresholdMethodLines
    Method line count warning threshold. Defaults to 80.

.EXAMPLE
    .\scripts\run-metrics.ps1
    .\scripts\run-metrics.ps1 -ThresholdCC 10
#>
param(
    [string]$OutputPath = "docs/architecture",
    [int]$ThresholdCC = 15,
    [int]$ThresholdMethodLines = 80
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path $PSScriptRoot -Parent

# Ensure output directory exists
$outputDir = Join-Path $repoRoot $OutputPath
New-Item -ItemType Directory -Path $outputDir -Force | Out-Null

$metricsFile = Join-Path $outputDir "metrics.xml"
$reportFile = Join-Path $outputDir "metrics-report.md"

Write-Host "=== Generating Code Metrics ===" -ForegroundColor Cyan
Write-Host "Output: $metricsFile"

# Run MSBuild metrics target (skip test projects for cleaner signal)
$solutionFile = Get-ChildItem $repoRoot -Filter "*.sln" | Select-Object -First 1
if (-not $solutionFile) {
    Write-Error "No .sln file found in $repoRoot"
    exit 1
}

dotnet build $solutionFile.FullName /t:Metrics /p:MetricsOutputFile=$metricsFile 2>&1 | Out-Null

if (-not (Test-Path $metricsFile)) {
    Write-Error "Metrics file was not generated. Check build output."
    exit 1
}

Write-Host "=== Parsing Metrics ===" -ForegroundColor Cyan

[xml]$xml = Get-Content $metricsFile
$methods = @()

# Parse each assembly → namespace → type → method
foreach ($target in $xml.CodeMetricsReport.Targets.Target) {
    foreach ($assembly in $target.Assembly) {
        $assemblyName = $assembly.Name
        # Skip test assemblies
        if ($assemblyName -match "\.Tests$") { continue }

        foreach ($ns in $assembly.Metrics.Metric) {
            # Walk recursively to find Method-level metrics
        }

        # Use XPath-like traversal for nested NamedTypes
        $allMembers = $assembly.SelectNodes(".//Method")
        foreach ($method in $allMembers) {
            $methodName = $method.Name
            $parentType = $method.ParentNode.Name
            $metrics = @{}
            foreach ($metric in $method.Metrics.Metric) {
                $metrics[$metric.Name] = [int]$metric.Value
            }

            $cc = $metrics["CyclomaticComplexity"]
            $loc = $metrics["SourceLines"]
            $mi = $metrics["MaintainabilityIndex"]
            $coupling = $metrics["ClassCoupling"]

            $methods += [PSCustomObject]@{
                Assembly   = $assemblyName
                Type       = $parentType
                Method     = $methodName
                CC         = $cc
                LOC        = $loc
                MI         = $mi
                Coupling   = $coupling
            }
        }
    }
}

# Generate report
$sb = [System.Text.StringBuilder]::new()
$null = $sb.AppendLine("# Code Metrics Report")
$null = $sb.AppendLine("")
$null = $sb.AppendLine("Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm')")
$null = $sb.AppendLine("")

# High Complexity Methods
$highCC = $methods | Where-Object { $_.CC -gt $ThresholdCC } | Sort-Object CC -Descending
$null = $sb.AppendLine("## High Cyclomatic Complexity (> $ThresholdCC)")
$null = $sb.AppendLine("")
if ($highCC.Count -eq 0) {
    $null = $sb.AppendLine("No methods exceed CC threshold of $ThresholdCC. :white_check_mark:")
} else {
    $null = $sb.AppendLine("| CC | Method | Assembly |")
    $null = $sb.AppendLine("|---|---|---|")
    foreach ($m in $highCC) {
        $null = $sb.AppendLine("| $($m.CC) | ``$($m.Method)`` | $($m.Assembly) |")
    }
}
$null = $sb.AppendLine("")

# Long Methods
$longMethods = $methods | Where-Object { $_.LOC -gt $ThresholdMethodLines } | Sort-Object LOC -Descending
$null = $sb.AppendLine("## Long Methods (> $ThresholdMethodLines lines)")
$null = $sb.AppendLine("")
if ($longMethods.Count -eq 0) {
    $null = $sb.AppendLine("No methods exceed LOC threshold of $ThresholdMethodLines. :white_check_mark:")
} else {
    $null = $sb.AppendLine("| LOC | Method | Assembly |")
    $null = $sb.AppendLine("|---|---|---|")
    foreach ($m in $longMethods) {
        $null = $sb.AppendLine("| $($m.LOC) | ``$($m.Method)`` | $($m.Assembly) |")
    }
}
$null = $sb.AppendLine("")

# Low Maintainability
$lowMI = $methods | Where-Object { $_.MI -lt 40 -and $_.MI -gt 0 } | Sort-Object MI
$null = $sb.AppendLine("## Low Maintainability Index (< 40)")
$null = $sb.AppendLine("")
if ($lowMI.Count -eq 0) {
    $null = $sb.AppendLine("No methods below MI threshold of 40. :white_check_mark:")
} else {
    $null = $sb.AppendLine("| MI | Method | Assembly |")
    $null = $sb.AppendLine("|---|---|---|")
    foreach ($m in $lowMI | Select-Object -First 30) {
        $null = $sb.AppendLine("| $($m.MI) | ``$($m.Method)`` | $($m.Assembly) |")
    }
}
$null = $sb.AppendLine("")

# Summary stats
$null = $sb.AppendLine("## Summary")
$null = $sb.AppendLine("")
$null = $sb.AppendLine("- **Total methods analyzed**: $($methods.Count)")
$null = $sb.AppendLine("- **Methods with CC > $ThresholdCC**: $($highCC.Count)")
$null = $sb.AppendLine("- **Methods with LOC > $ThresholdMethodLines**: $($longMethods.Count)")
$null = $sb.AppendLine("- **Methods with MI < 40**: $($lowMI.Count)")

$report = $sb.ToString()
$report | Out-File -FilePath $reportFile -Encoding utf8
Write-Host ""
Write-Host "=== Report saved to $reportFile ===" -ForegroundColor Green
Write-Host ""
Write-Host $report
