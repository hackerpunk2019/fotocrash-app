Add-Type -AssemblyName System.IO.Compression.FileSystem
$dir = Join-Path $PSScriptRoot "..\src\FotoCrash.App\Assets\Templates" | Resolve-Path
$f = Join-Path $dir "FFD_Fascicolo1IMGPag.docx"
$z = [IO.Compression.ZipFile]::OpenRead($f)
$xml = (New-Object IO.StreamReader($z.GetEntry("word/document.xml").Open())).ReadToEnd()
$z.Dispose()
$i = $xml.IndexOf("tDidascalia")
Write-Host $xml.Substring([Math]::Max(0, $i - 350), 900)