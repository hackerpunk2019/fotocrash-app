$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$srcDir = "c:\Users\ultim\Documents\Progetti\FotoCrashApp"
$outDir = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates"

function Convert-DocToDocx([string]$inPath, [string]$outPath) {
    if (Test-Path $outPath) { Remove-Item $outPath -Force }
    $word = New-Object -ComObject Word.Application
    $word.Visible = $false
    $word.DisplayAlerts = 0
    try {
        $doc = $word.Documents.Open($inPath)
        $doc.SaveAs2($outPath, 16)
        $doc.Close($false)
        Write-Host "Converted $(Split-Path $outPath -Leaf)"
    }
    finally {
        $word.Quit()
        [Runtime.InteropServices.Marshal]::ReleaseComObject($word) | Out-Null
        [GC]::Collect(); [GC]::WaitForPendingFinalizers()
    }
}

function Update-DocxXml([string]$path, [scriptblock]$mutator) {
    $tmp = Join-Path $env:TEMP ("fc_vb_" + [guid]::NewGuid().ToString("N") + ".docx")
    Copy-Item $path $tmp -Force
    $stream = [IO.File]::Open($tmp, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
    try {
        $zip = New-Object IO.Compression.ZipArchive($stream, [IO.Compression.ZipArchiveMode]::Update)
        try {
            $entry = $zip.GetEntry("word/document.xml")
            $reader = New-Object IO.StreamReader($entry.Open())
            $xml = $reader.ReadToEnd()
            $reader.Dispose()
            $newXml = & $mutator $xml
            if ($newXml -eq $xml) { Write-Host "NO CHANGE $(Split-Path $path -Leaf)"; return }
            $entry.Delete()
            $created = $zip.CreateEntry("word/document.xml", [IO.Compression.CompressionLevel]::Optimal)
            $writer = New-Object IO.StreamWriter($created.Open(), (New-Object Text.UTF8Encoding $false))
            $writer.Write($newXml)
            $writer.Dispose()
            Write-Host "PATCHED $(Split-Path $path -Leaf)"
        }
        finally { $zip.Dispose() }
    }
    finally { $stream.Dispose() }
    Copy-Item $tmp $path -Force
    Remove-Item $tmp -Force
}

# Replace plain text inside <w:t>...</w:t> runs, keeping formatting/run structure.
# Also handles text split across adjacent runs by operating on decoded paragraph text
# when simple run replace is not enough — for short unique phrases we replace in XML entity form.
function Replace-InXml([string]$xml, [string]$find, [string]$replace) {
    $findXml = ($find -replace '&', '&amp;' -replace '<', '&lt;' -replace '>', '&gt;')
    $replaceXml = ($replace -replace '&', '&amp;' -replace '<', '&lt;' -replace '>', '&gt;')
    if ($xml.Contains($findXml)) {
        return $xml.Replace($findXml, $replaceXml)
    }
    return $xml
}

Get-Process WINWORD -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

$dispOut = Join-Path $outDir "FFI_Verbale_DispositivoConsegnato.docx"
$dannOut = Join-Path $outDir "FFI_Verbale_ServizioDanneggiamento.docx"

Convert-DocToDocx (Join-Path $srcDir "verbale_acquisizione_immagini_dispositivo_consegnato.doc") $dispOut
Start-Sleep -Seconds 1
Convert-DocToDocx (Join-Path $srcDir "Relazione_servizio_danneggiamento.doc") $dannOut
Start-Sleep -Seconds 1

# Dump plaintext for verification helpers
function Dump-Plain([string]$path, [string]$label) {
    $z = [IO.Compression.ZipFile]::OpenRead($path)
    $xml = (New-Object IO.StreamReader($z.GetEntry("word/document.xml").Open())).ReadToEnd()
    $z.Dispose()
    $plain = ([regex]::Replace($xml, "</w:p>", "`n") -replace "<[^>]+>", "") -replace "&lt;", "<" -replace "&gt;", ">" -replace "&amp;", "&"
    $txt = Join-Path $outDir ($label + "_plain.txt")
    [IO.File]::WriteAllText($txt, $plain)
    Write-Host "Dumped $txt"
}

Dump-Plain $dispOut "dispositivo"
Dump-Plain $dannOut "danneggiamento"
