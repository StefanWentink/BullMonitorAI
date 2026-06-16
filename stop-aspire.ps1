# Run this before restarting Aspire in Visual Studio to release all DLL locks.
# Usage: .\stop-aspire.ps1

$processes = Get-Process | Where-Object { $_.Name -match "BullMonitor" }

if ($processes) {
    $processes | ForEach-Object { Write-Host "Stopping $($_.Name) ($($_.Id))" }
    $processes | Stop-Process -Force
    Write-Host "Done. All BullMonitor processes stopped."
} else {
    Write-Host "No BullMonitor processes running."
}
