# Genera chiavi PhotoCrash monouso intestate all'utente (e-mail / nominativo).
# Uso (dalla cartella FotoCrash):
#   $env:PHOTOCRASH_LICENSE_ADMIN = "1"
#   .\tools\Generate-LicenseKeys.ps1 -UserId "mario.rossi@email.it"

param(
    [Parameter(Mandatory = $true)]
    [string]$UserId,
    [int]$Count = 1,
    [string]$OutFile = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$exeCandidates = @(
    (Join-Path $root "src\FotoCrash.App\bin\Release\net10.0-windows\PhotoCrash.exe"),
    (Join-Path (Split-Path $root -Parent) "FotoCrashApp\PhotoCrash.exe")
)

$exe = $exeCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $exe) {
    Write-Host "Building Release..."
    dotnet build (Join-Path $root "src\FotoCrash.App\FotoCrash.App.csproj") -c Release --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "Build fallita" }
    $exe = $exeCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $exe) { throw "PhotoCrash.exe non trovato. Compila prima in Release." }

$env:PHOTOCRASH_LICENSE_ADMIN = "1"
$outDir = Split-Path $exe -Parent
$genFile = Join-Path $outDir "license-gen.txt"
Remove-Item $genFile -Force -ErrorAction SilentlyContinue

Write-Host "Exe: $exe"
Write-Host "User: $UserId"
Write-Host "Admin env: $($env:PHOTOCRASH_LICENSE_ADMIN)"

# ArgumentList evita problemi con @ nell'email; -Wait aspetta la fine del WinExe.
$argsList = @("--gen-license", "$UserId", "$Count")
$proc = Start-Process -FilePath $exe -ArgumentList $argsList -WorkingDirectory $outDir -Wait -PassThru -WindowStyle Hidden

# A volte il file arriva un attimo dopo Shutdown
$deadline = (Get-Date).AddSeconds(8)
while (-not (Test-Path $genFile) -and (Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 200
}

if (-not (Test-Path $genFile)) {
    throw @"
license-gen.txt non creato.
Exe: $exe
ExitCode: $($proc.ExitCode)
WorkingDirectory: $outDir

Verifica:
1) `$env:PHOTOCRASH_LICENSE_ADMIN` = '1' (gia' impostato dallo script)
2) L'exe e' aggiornato (Release / FotoCrashApp)
3) Antivirus non blocca la scrittura in: $outDir
"@
}

$content = Get-Content $genFile -Raw
if ($content -match '^(Negato|FAIL|Uso:)') {
    throw "Generazione rifiutata o fallita:`n$content"
}

if ([string]::IsNullOrWhiteSpace($OutFile)) {
    $safe = ($UserId -replace '[^A-Za-z0-9@._-]', '_')
    $OutFile = Join-Path $PSScriptRoot "license-$safe.txt"
}

Copy-Item $genFile $OutFile -Force
Write-Host ""
Write-Host "Chiavi scritte in: $OutFile"
Write-Host "------------------------------"
Get-Content $OutFile
