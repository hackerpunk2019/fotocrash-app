$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$dir = Join-Path $PSScriptRoot "..\src\FotoCrash.App\Assets\Templates" | Resolve-Path
foreach ($f in @("FFD_Frontespizio.docx", "FFI_Frontespizio.docx")) {
    $z = [IO.Compression.ZipFile]::OpenRead((Join-Path $dir $f))
    $e = $z.GetEntry("word/document.xml")
    $r = New-Object IO.StreamReader($e.Open())
    $xml = $r.ReadToEnd()
    $r.Close()
    $z.Dispose()
    $has3600 = $xml.Contains('w:before="3600"')
    $has900 = $xml.Contains('w:before="900"')
    $has480 = $xml.Contains('w:line="480"')
    Write-Host "$f before900=$has900 before3600=$has3600 spacer480=$has480"
}
