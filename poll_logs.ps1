$start = Get-Date
$timeout = 180
$done = $false
while (-not $done) {
    $elapsed = (Get-Date) - $start
    if ($elapsed.TotalSeconds -ge $timeout) {
        Write-Host "Timeout after $timeout seconds"
        break
    }
    if (Test-Path "C:\Games\Grand Theft Auto V\scripts\ModDebug.log") {
        $content = Get-Content "C:\Games\Grand Theft Auto V\scripts\ModDebug.log" -ErrorAction SilentlyContinue
        if ($content -match "SELF_TEST_COMPLETE|ERROR|CASINO_TEST.*ALL PHASES COMPLETE") {
            $content | Select-Object -Last 80
            $done = $true
            break
        }
    }
    Start-Sleep -Seconds 5
    Write-Host "Waiting for ModDebug.log... ($([math]::Round($elapsed.TotalSeconds))s)"
}
if (-not (Test-Path "C:\Games\Grand Theft Auto V\scripts\ModDebug.log")) {
    Write-Host "ModDebug.log not found after $timeout seconds"
}