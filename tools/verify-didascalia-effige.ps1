$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$dir = Join-Path $PSScriptRoot "..\src\FotoCrash.App\Assets\Templates" | Resolve-Path
Get-ChildItem $dir -Filter "*Fascicolo*IMGPag.docx" | ForEach-Object {
    $z = [IO.Compression.ZipFile]::OpenRead($_.FullName)
    $xml = (New-Object IO.StreamReader($z.GetEntry("word/document.xml").Open())).ReadToEnd()
    $z.Dispose()
    $eff = $xml.Contains("Effige {&lt;")
    $foto = $xml.Contains("FOTO NR.")
    $sp = $xml.Contains('w:before="400"') -or ($xml -match 'tDidascalia' -and $xml -match 'w:spacing')
    Write-Host "$($_.Name) Effige=$eff FotoNr=$foto didascaliaSpacing=$sp"
}