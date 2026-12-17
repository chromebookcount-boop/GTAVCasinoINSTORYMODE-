# Force close GTA5 by Process ID - more reliable than Alt+F4
Write-Host "=== Force Closing GTA5 ==="

# Get all GTA5 processes
$processes = Get-Process -Name "GTA5" -ErrorAction SilentlyContinue

if ($processes) {
    foreach ($proc in $processes) {
        $procId = $proc.Id
        Write-Host "Found GTA5 process PID: $procId"

        # Try graceful close first via CloseMainWindow
        if ($proc.MainWindowHandle -ne 0) {
            Write-Host "Attempting graceful close via CloseMainWindow..."
            $proc.CloseMainWindow()
            Start-Sleep -Seconds 3
        }

        # Check if still running
        $stillRunning = Get-Process -Id $procId -ErrorAction SilentlyContinue
        if ($stillRunning) {
            Write-Host "Graceful close failed, force killing PID $procId..."
            Stop-Process -Id $procId -Force -ErrorAction SilentlyContinue
            Start-Sleep -Seconds 2

            # Double-check
            $check = Get-Process -Id $procId -ErrorAction SilentlyContinue
            if ($check) {
                Write-Host "WARNING: Process $procId still alive after force kill!"
                # Try taskkill as last resort
                & "C:\Windows\System32\cmd.exe" /c "taskkill /F /PID $procId" 2>$null
                Start-Sleep -Seconds 1
            } else {
                Write-Host "Process $procId successfully terminated"
            }
        } else {
            Write-Host "Process $procId closed gracefully"
        }
    }
} else {
    Write-Host "No GTA5 processes found"
}

# Also clean up any child processes that might be hanging
$childProcs = Get-WmiObject Win32_Process | Where-Object { $_.ParentProcessId -in $processes.Id } 2>$null
if ($childProcs) {
    foreach ($child in $childProcs) {
        Write-Host "Cleaning up child process PID: $($child.ProcessId)"
        Stop-Process -Id $child.ProcessId -Force -ErrorAction SilentlyContinue
    }
}

Write-Host "=== GTA5 close complete ==="