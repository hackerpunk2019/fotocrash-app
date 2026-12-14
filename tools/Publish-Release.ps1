#Requires -Version 5.1
<#
.SYNOPSIS
  Build Release + portable (ZIP/RAR) + Setup installer (Inno) + opzionale upload GitHub Release.

.EXAMPLE
  .\tools\Publish-Release.ps1
  .\tools\Publish-Release.ps1 -Upload -Tag v1.0.3
#>
param(
    [string]$Tag = "",
    [switch]$Upload,
    [switch]$SkipBuild,
    [string]$IsccPath = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

$proj = Join-Path $root "src\FotoCrash.App\FotoCrash.App.csproj"
$bin = Join-Path $root "src\FotoCrash.App\bin\Release\net10.0-windows"
$releaseDir = Join-Path $root "_release"
$stage = Join-Path $releaseDir "stage"
$builderDir = Join-Path $releaseDir "installer-builder"

function Get-AppVersion([string]$csproj) {
    [xml]$xml = Get-Content $csproj
    $v = $xml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
    if ([string]::IsNullOrWhiteSpace($v)) { return "1.0.0" }
    return $v.Trim()
}

function Find-ISCC([string]$hint) {
    if ($hint -and (Test-Path $hint)) { return (Resolve-Path $hint).Path }
    $candidates = @(
        "$env:LocalAppData\Programs\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LocalAppData\Programs\Inno Setup 7\ISCC.exe"
    )
    foreach ($c in $candidates) {
        if (Test-Path $c) { return $c }
    }
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    return $null
}

$version = Get-AppVersion $proj
if ([string]::IsNullOrWhiteSpace($Tag)) {
    $Tag = "v$version"
}

Write-Host "=== PhotoCrash Publish-Release $Tag (v$version) ==="

if (-not $SkipBuild) {
    Write-Host "Building Release..."
    dotnet build $proj -c Release --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "Build failed" }
}

if (-not (Test-Path (Join-Path $bin "PhotoCrash.exe"))) {
    throw "PhotoCrash.exe non trovato in $bin"
}

# --- Stage portable payload ---
Remove-Item $releaseDir -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Path $stage -Force | Out-Null

$runtime = @(
    "PhotoCrash.exe", "PhotoCrash.dll", "PhotoCrash.pdb",
    "PhotoCrash.deps.json", "PhotoCrash.runtimeconfig.json",
    "CommunityToolkit.Mvvm.dll",
    "DocumentFormat.OpenXml.dll", "DocumentFormat.OpenXml.Framework.dll",
    "Microsoft.Xaml.Behaviors.dll"
)
foreach ($f in $runtime) {
    $from = Join-Path $bin $f
    if (-not (Test-Path $from)) { throw "MISSING $f" }
    Copy-Item $from (Join-Path $stage $f) -Force
}

Copy-Item (Join-Path $bin "Assets") (Join-Path $stage "Assets") -Recurse -Force
$licenseSrc = Join-Path $bin "LICENSE"
if (-not (Test-Path $licenseSrc)) { $licenseSrc = Join-Path $root "LICENSE" }
if (Test-Path $licenseSrc) { Copy-Item $licenseSrc (Join-Path $stage "LICENSE") -Force }

New-Item -ItemType Directory -Path (Join-Path $stage "Projects"), (Join-Path $stage "Data"), (Join-Path $stage "Output") -Force | Out-Null

# --- Portable ZIP ---
$zip = Join-Path $releaseDir "PhotoCrash-win-x64.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip -Force
Write-Host "OK portable ZIP: $zip"

# --- Portable RAR (se WinRAR presente) ---
$rar = Join-Path $releaseDir "PhotoCrash-win-x64.rar"
$rarExe = "C:\Program Files\WinRAR\Rar.exe"
if (Test-Path $rarExe) {
    if (Test-Path $rar) { Remove-Item $rar -Force }
    & $rarExe a -r -ep1 $rar "$stage\*" | Out-Null
    Write-Host "OK portable RAR: $rar"
} else {
    Write-Host "SKIP RAR (WinRAR non trovato)"
    $rar = $null
}

# --- Setup installer (Inno) ---
$iscc = Find-ISCC $IsccPath
$setup = Join-Path $releaseDir "PhotoCrash-Setup-win-x64.exe"
if (-not $iscc) {
    throw "ISCC.exe (Inno Setup) non trovato. Installa Inno Setup 6 oppure passa -IsccPath."
}

$iss = Join-Path $PSScriptRoot "PhotoCrash-Setup.iss"
& $iscc `
    "/DMyAppVersion=$version" `
    "/DMyAppSource=$stage" `
    "/DMyAppOutputDir=$releaseDir" `
    "/DMyAppOutputBase=PhotoCrash-Setup-win-x64" `
    $iss
if ($LASTEXITCODE -ne 0) { throw "Inno Setup compile failed" }
if (-not (Test-Path $setup)) { throw "Setup exe non generato: $setup" }
Write-Host "OK Setup: $setup"

# --- Builder pack (script + .iss per ricostruire l'installer) ---
New-Item -ItemType Directory -Path $builderDir -Force | Out-Null
Copy-Item $iss (Join-Path $builderDir "PhotoCrash-Setup.iss") -Force
Copy-Item (Join-Path $PSScriptRoot "Publish-Release.ps1") (Join-Path $builderDir "Publish-Release.ps1") -Force
@"
# PhotoCrash Installer Builder

1. Installa [.NET 10 SDK](https://dotnet.microsoft.com/download) e [Inno Setup 6](https://jrsoftware.org/isinfo.php).
2. Dalla root del repo:

``````powershell
.\tools\Publish-Release.ps1
``````

Output in ``_release\``:
- ``PhotoCrash-win-x64.zip`` / ``.rar`` — portable (estrai e avvia)
- ``PhotoCrash-Setup-win-x64.exe`` — installer (opzionale; default senza admin)
- ``PhotoCrash-InstallerBuilder.zip`` — questo builder

Versione corrente CSProj: $version
"@ | Set-Content -Path (Join-Path $builderDir "README-BUILDER.md") -Encoding UTF8

$builderZip = Join-Path $releaseDir "PhotoCrash-InstallerBuilder.zip"
if (Test-Path $builderZip) { Remove-Item $builderZip -Force }
Compress-Archive -Path (Join-Path $builderDir "*") -DestinationPath $builderZip -Force
Write-Host "OK InstallerBuilder ZIP: $builderZip"

Write-Host ""
Write-Host "Artifacts:"
Get-ChildItem $releaseDir -File | ForEach-Object { Write-Host ("  {0}  ({1:N0} bytes)" -f $_.Name, $_.Length) }

if (-not $Upload) {
    Write-Host ""
    Write-Host "Fatto (locale). Per caricare su GitHub: .\tools\Publish-Release.ps1 -Upload -Tag $Tag"
    return
}

# --- GitHub Release upload ---
$gh = Get-Command gh -ErrorAction SilentlyContinue
if (-not $gh) { throw "gh CLI non trovato: impossibile -Upload" }

$assets = @($zip, $setup, $builderZip)
if ($rar -and (Test-Path $rar)) { $assets += $rar }

$notes = @"
## Update fix · PhotoCrash $version

### Portable (consigliato per caserme)
- ``PhotoCrash-win-x64.rar`` / ``PhotoCrash-win-x64.zip`` — estrai e avvia ``PhotoCrash.exe``

### Installer (opzionale)
- ``PhotoCrash-Setup-win-x64.exe`` — setup Windows (default in LocalAppData, senza admin)

### Builder
- ``PhotoCrash-InstallerBuilder.zip`` — script Inno + ``Publish-Release.ps1`` per ricostruire portable e Setup

Aggiornamenti: https://github.com/hackerpunk2019/fotocrash-app/releases
"@

$releaseExists = $false
try {
    gh release view $Tag -R hackerpunk2019/fotocrash-app 2>$null | Out-Null
    if ($LASTEXITCODE -eq 0) { $releaseExists = $true }
} catch {
    $releaseExists = $false
}

if ($releaseExists) {
    Write-Host "Updating existing release $Tag ..."
    gh release upload $Tag @assets -R hackerpunk2019/fotocrash-app --clobber
    if ($LASTEXITCODE -ne 0) { throw "gh release upload failed" }
    gh release edit $Tag -R hackerpunk2019/fotocrash-app --title "Update fix · PhotoCrash $version" --notes $notes
    if ($LASTEXITCODE -ne 0) { throw "gh release edit failed" }
} else {
    Write-Host "Creating release $Tag ..."
    gh release create $Tag @assets -R hackerpunk2019/fotocrash-app --title "Update fix · PhotoCrash $version" --notes $notes
    if ($LASTEXITCODE -ne 0) { throw "gh release create failed" }
}

Write-Host "Release URL: https://github.com/hackerpunk2019/fotocrash-app/releases/tag/$Tag"
