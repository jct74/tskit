$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $csc)) {
    throw "Built-in .NET 4 csc.exe not found at: $csc"
}

$distDir = Join-Path $root "dist"
if (-not (Test-Path $distDir)) {
    New-Item -ItemType Directory -Path $distDir -Force | Out-Null
}

$refs = @(
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Web.Extensions.dll",
    "/r:System.Management.dll"
)

$sharedFiles = Get-ChildItem (Join-Path $root "src\Shared") -Filter "*.cs" | ForEach-Object { $_.FullName }
if (-not $sharedFiles -or $sharedFiles.Count -eq 0) {
    throw "No shared source files found in src\Shared"
}

function Build-App {
    param(
        [string]$AppName,
        [string]$SourceSubDir,
        [string]$OutputExe,
        [string]$TargetType = "winexe",
        [bool]$IncludeShared = $true
    )

    Write-Host "=== Building $AppName -> $OutputExe ($TargetType) ===" -ForegroundColor Cyan
    $appFiles = Get-ChildItem (Join-Path $root $SourceSubDir) -Filter "*.cs" | ForEach-Object { $_.FullName }
    if (-not $appFiles -or $appFiles.Count -eq 0) {
        throw "No source files found in $SourceSubDir"
    }

    $args = @(
        "/nologo",
        "/target:$TargetType",
        "/optimize+",
        "/platform:anycpu",
        "/out:$OutputExe"
    ) + $refs
    if ($IncludeShared) {
        $args = $args + $sharedFiles
    }
    $args = $args + $appFiles

    & $csc @args
    if ($LASTEXITCODE -ne 0) {
        throw "$AppName compilation failed with exit code $LASTEXITCODE"
    }

    $info = Get-Item $OutputExe
    Write-Host ("OK: {0} ({1:N0} bytes)" -f $info.FullName, $info.Length) -ForegroundColor Green
}

Build-App -AppName "tscoordinator" -SourceSubDir "src\TsCoordinator" -OutputExe (Join-Path $distDir "tscoordinator.exe")
Build-App -AppName "tsbuilder" -SourceSubDir "src\TsBuilder" -OutputExe (Join-Path $distDir "tsbuilder.exe")
Build-App -AppName "tscrypt" -SourceSubDir "src\TsCrypt" -OutputExe (Join-Path $distDir "tscrypt.exe") -TargetType "exe" -IncludeShared $false

Write-Host "Build completed successfully." -ForegroundColor Green
