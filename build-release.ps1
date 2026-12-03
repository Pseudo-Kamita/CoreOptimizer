param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$OutputDir = "$PSScriptRoot\dist",
    [switch]$NoRestore
)

$ErrorActionPreference = "Stop"

$candidates = @()
$cmd = Get-Command dotnet -ErrorAction SilentlyContinue
if ($cmd) { $candidates += $cmd.Source }
$localDotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe"
if (Test-Path $localDotnet) { $candidates += $localDotnet }

$dotnetExe = $null
foreach ($cand in ($candidates | Select-Object -Unique)) {
    try {
        $sdks = & $cand --list-sdks 2>$null
        if ($sdks -match '(?m)^8\.') {
            $dotnetExe = $cand
            break
        }
    } catch {
        # Try next candidate
    }
}

if (-not $dotnetExe) {
    throw ".NET 8 SDK was not found. Please install .NET 8 SDK first."
}

Write-Host "Using .NET 8 SDK via: $dotnetExe" -ForegroundColor DarkGray

Write-Host "Running unit and integration tests..." -ForegroundColor Cyan
$testArgs = @("test", "$PSScriptRoot\tests\CoreOptimizer.Tests\CoreOptimizer.Tests.csproj", "-c", $Configuration)
if ($NoRestore) { $testArgs += "--no-restore" }
& $dotnetExe @testArgs
if ($LASTEXITCODE -ne 0) {
    throw "dotnet test failed with exit code $LASTEXITCODE"
}

$publishStage = Join-Path $PSScriptRoot "artifacts\publish"
if (Test-Path $publishStage) {
    Remove-Item $publishStage -Recurse -Force
}

Write-Host "Publishing single-file self-contained CoreOptimizer.exe ($Runtime)..." -ForegroundColor Cyan
$pubArgs = @(
    "publish", "$PSScriptRoot\src\CoreOptimizer.App\CoreOptimizer.App.csproj",
    "-c", $Configuration,
    "-r", $Runtime,
    "--self-contained", "true",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-p:EnableCompressionInSingleFile=true",
    "-p:DebugType=none",
    "-p:DebugSymbols=false",
    "-o", $publishStage
)
if ($NoRestore) { $pubArgs += "--no-restore" }

& $dotnetExe @pubArgs
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$publishedExe = Join-Path $publishStage "CoreOptimizer.exe"
$destExe = Join-Path $OutputDir "CoreOptimizer.exe"
try {
    Copy-Item $publishedExe $destExe -Force -ErrorAction Stop
} catch [System.IO.IOException] {
    throw "Cannot overwrite '$destExe' because CoreOptimizer.exe is currently running (check the Windows system tray icon and click Exit, then rerun build-release.ps1). / 실행 중인 CoreOptimizer.exe를 종료(시스템 트레이 우클릭 -> 종료)한 뒤 다시 시도하세요."
}

$hash = (Get-FileHash $destExe -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path "$destExe.sha256" -Value "$hash  CoreOptimizer.exe" -NoNewline

$sizeMb = [Math]::Round((Get-Item $destExe).Length / 1MB, 2)
Write-Host "Release build complete: $destExe ($sizeMb MB)" -ForegroundColor Green
Write-Host "SHA256: $hash" -ForegroundColor Green
