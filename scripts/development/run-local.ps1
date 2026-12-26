$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$worker = Join-Path $root 'ai-services/restaurant-ai-agents'
$frontend = Join-Path $root 'frontend'
$api = Join-Path $root 'backend/src/RestaurantAI.API'
$python = Join-Path $worker '.venv/Scripts/python.exe'
foreach ($file in @($python, "$root/.env", "$frontend/.env")) {
    if (-not (Test-Path -LiteralPath $file)) { throw "Missing $file. Follow docs/development/local-messaging.md." }
}
$children = @()
try {
    $children += Start-Process -FilePath $python -WorkingDirectory $worker -ArgumentList '-m uvicorn main:app --host 127.0.0.1 --port 8000 --no-access-log' -WindowStyle Hidden -PassThru
    $children += Start-Process -FilePath 'dotnet' -WorkingDirectory $api -ArgumentList 'run --launch-profile http --urls http://localhost:5000' -WindowStyle Hidden -PassThru
    $children += Start-Process -FilePath 'npm.cmd' -WorkingDirectory $frontend -ArgumentList 'run dev -- --strictPort --port 5173' -WindowStyle Hidden -PassThru
    Write-Host 'Starting frontend 5173, API 5000, AI 8000. Press Ctrl+C to stop.'
    while ($true) {
        Start-Sleep -Seconds 2
        foreach ($child in $children) {
            if ($child.HasExited) { throw 'A service stopped. Check local configuration, dependencies and ports.' }
        }
    }
} finally {
    foreach ($child in $children) {
        if (-not $child.HasExited) { & taskkill.exe /PID $child.Id /T /F *> $null }
    }
}
