$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$srcDir = Join-Path $PSScriptRoot "..\src\FotoCrash.App\Assets\Templates" | Resolve-Path
$goodDir = Join-Path $PSScriptRoot "..\src\FotoCrash.App\bin\Release\net8.0-windows\Assets\Templates" | Resolve-Path

$fascicoli = @(
    "FFD_Fascicolo1IMGPag.docx",
    "FFD_Fascicolo2IMGPag.docx",
    "FFD_Fascicolo4IMGPag.docx",
    "FFI_Fascicolo1IMGPag.docx"
)
$fronti = @("FFD_Frontespizio.docx", "FFI_Frontespizio.docx")
$all = @(
    "FFD_Fascicolo1IMGPag.docx",
    "FFD_Fascicolo2IMGPag.docx",
    "FFD_Fascicolo4IMGPag.docx",
    "FFD_Frontespizio.docx",
    "FFI_Fascicolo1IMGPag.docx",
    "FFI_Frontespizio.docx",
    "FFI_Legenda.docx",
    "FFI_Verbale.docx"
)

Write-Host "Restoring templates from net8.0-windows..."
foreach ($f in $all) {
    Copy-Item (Join-Path $goodDir $f) (Join-Path $srcDir $f) -Force
    Write-Host "  restored $f"
}

function Update-DocxEntryText([string]$path, [string]$entryName, [scriptblock]$mutator) {
    $tmp = Join-Path $env:TEMP ("fc_docx_" + [guid]::NewGuid().ToString("N") + ".docx")
    Copy-Item $path $tmp -Force
    $stream = [System.IO.File]::Open($tmp, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
    try {
        $zip = New-Object System.IO.Compression.ZipArchive($stream, [System.IO.Compression.ZipArchiveMode]::Update)
        try {
            $entry = $zip.GetEntry($entryName)
            if ($null -eq $entry) { throw "Entry missing: $entryName in $path" }
            $reader = New-Object System.IO.StreamReader($entry.Open())
            $xml = $reader.ReadToEnd()
            $reader.Dispose()
            $newXml = & $mutator $xml
            if ($newXml -eq $xml) {
                Write-Host "NO CHANGE: $(Split-Path $path -Leaf)"
                return
            }
            $entry.Delete()
            $created = $zip.CreateEntry($entryName, [System.IO.Compression.CompressionLevel]::Optimal)
            $writer = New-Object System.IO.StreamWriter($created.Open(), (New-Object System.Text.UTF8Encoding $false))
            $writer.Write($newXml)
            $writer.Dispose()
            Write-Host "PATCHED: $(Split-Path $path -Leaf)"
        }
        finally {
            $zip.Dispose()
        }
    }
    finally {
        $stream.Dispose()
    }
    Copy-Item $tmp $path -Force
    Remove-Item $tmp -Force
}

$agenteFancy = "L" + [char]0x2019 + "Agente / Ufficiale di PG"
$agentePlain = "L'Agente / Ufficiale di PG"
$cte = "{&lt;CTE&gt;}"

foreach ($f in $fronti) {
    Update-DocxEntryText (Join-Path $srcDir $f) "word/document.xml" {
        param($xml)
        $xml.Replace("<w:t>Autore</w:t>", "<w:t>Militari operanti</w:t>")
    }
}

foreach ($f in $fascicoli) {
    Update-DocxEntryText (Join-Path $srcDir $f) "word/document.xml" {
        param($xml)
        $x = $xml.Replace($agenteFancy, $cte)
        $x = $x.Replace($agentePlain, $cte)
        $x = $x.Replace(">tMilitare</w:t>", ">NOMINATIVO</w:t>")
        $x
    }
}

Write-Host ""
Write-Host "--- verification ---"
$td = Join-Path $env:TEMP "fc_tpl_verify"
if (Test-Path $td) { Remove-Item $td -Recurse -Force }
New-Item -ItemType Directory $td | Out-Null
Set-Content (Join-Path $td "t.csproj") @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
  <ItemGroup><PackageReference Include="DocumentFormat.OpenXml" Version="3.2.0" /></ItemGroup>
</Project>
"@

$checkFiles = ($fronti + $fascicoli) | ForEach-Object { (Join-Path $srcDir $_).Replace('\', '\\') }
$prog = @"
using DocumentFormat.OpenXml.Packaging;
string[] files = new[] {
$(($fronti + $fascicoli) | ForEach-Object { '  @"' + (Join-Path $srcDir $_) + '",' } | Out-String)
};
foreach (var f in files)
{
    using var d = WordprocessingDocument.Open(f, false);
    var ok = d.MainDocumentPart?.Document?.Body != null;
    Console.WriteLine(System.IO.Path.GetFileName(f) + ": Main=" + ok);
}
"@
Set-Content (Join-Path $td "Program.cs") $prog
dotnet run --project (Join-Path $td "t.csproj") -v q

foreach ($f in ($fronti + $fascicoli)) {
    $work = Join-Path $env:TEMP ("fc_v_" + [guid]::NewGuid().ToString("N").Substring(0, 6))
    New-Item -ItemType Directory $work | Out-Null
    try {
        [System.IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $srcDir $f), (Join-Path $work "out"))
        $xml = [System.IO.File]::ReadAllText((Join-Path $work "out\word\document.xml"))
        $plain = [System.Net.WebUtility]::HtmlDecode(($xml -replace "</w:p>", "`n" -replace "<[^>]+>", ""))
        Write-Host ""
        Write-Host "==== $f ===="
        $plain -split "`n" | Where-Object {
            $_.Trim() -match "Militar|Autor|Agente|CTE|NOMINATIVO|operant"
        } | ForEach-Object { Write-Host ("  " + $_.Trim()) }
    }
    finally {
        Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
    }
}
