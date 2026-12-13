$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$proj = Join-Path $root "src\FotoCrash.App\FotoCrash.App.csproj"
$src = Join-Path $root "src\FotoCrash.App\bin\Release\net10.0-windows"
$dest = Join-Path (Split-Path $root -Parent) "FotoCrashApp"

Write-Host "Building Release..."
dotnet build $proj -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Build failed" }

foreach ($name in @("PhotoCrash", "FotoCrash")) {
    Get-Process $name -ErrorAction SilentlyContinue | ForEach-Object {
        Write-Host "Closing $($_.ProcessName)..."
        $_ | Stop-Process -Force
    }
}
Start-Sleep -Seconds 1

New-Item -ItemType Directory -Force -Path $dest | Out-Null

# Remove old exe name if present
Remove-Item (Join-Path $dest "FotoCrash.exe") -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $dest "FotoCrash.dll") -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $dest "FotoCrash.pdb") -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $dest "FotoCrash.deps.json") -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $dest "FotoCrash.runtimeconfig.json") -Force -ErrorAction SilentlyContinue

$files = @(
    "PhotoCrash.exe", "PhotoCrash.dll", "PhotoCrash.pdb",
    "PhotoCrash.deps.json", "PhotoCrash.runtimeconfig.json",
    "CommunityToolkit.Mvvm.dll",
    "DocumentFormat.OpenXml.dll", "DocumentFormat.OpenXml.Framework.dll",
    "Microsoft.Xaml.Behaviors.dll"
)
foreach ($f in $files) {
    $from = Join-Path $src $f
    if (Test-Path $from) {
        Copy-Item $from (Join-Path $dest $f) -Force
        Write-Host "OK $f"
    } else {
        Write-Host "MISSING $f"
    }
}

New-Item -ItemType Directory -Force -Path (Join-Path $dest "Assets\Templates") | Out-Null
Copy-Item (Join-Path $src "Assets\*") (Join-Path $dest "Assets") -Force -Exclude "Templates"
Copy-Item (Join-Path $src "Assets\Templates\*") (Join-Path $dest "Assets\Templates") -Force
# Same icon next to exe helps Explorer pick it up after cache quirks
Copy-Item (Join-Path $dest "Assets\app.ico") (Join-Path $dest "PhotoCrash.ico") -Force

$licenseSrc = Join-Path $src "LICENSE"
if (-not (Test-Path $licenseSrc)) { $licenseSrc = Join-Path $root "LICENSE" }
if (Test-Path $licenseSrc) {
    Copy-Item $licenseSrc (Join-Path $dest "LICENSE") -Force
    Write-Host "OK LICENSE"
}

Write-Host "Deployed to $dest"
Write-Host "Exe:   $(Test-Path (Join-Path $dest 'PhotoCrash.exe'))"
Write-Host "Icon:  $(Test-Path (Join-Path $dest 'Assets\app.ico'))"
Write-Host "Brand: $(Test-Path (Join-Path $dest 'Assets\app-brand.png'))"
