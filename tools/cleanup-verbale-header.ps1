$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression
$path = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates\FFI_Verbale_ServizioDanneggiamento.docx"
$tmp = Join-Path $env:TEMP ("fc_vb4_" + [guid]::NewGuid().ToString("N") + ".docx")
Copy-Item $path $tmp -Force
$stream = [IO.File]::Open($tmp, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
try {
    $zip = New-Object IO.Compression.ZipArchive($stream, [IO.Compression.ZipArchiveMode]::Update)
    try {
        $entry = $zip.GetEntry("word/document.xml")
        $reader = New-Object IO.StreamReader($entry.Open())
        $xml = $reader.ReadToEnd(); $reader.Dispose()
        $doc = New-Object Xml.XmlDocument
        $doc.PreserveWhitespace = $true
        $doc.LoadXml($xml)
        $nsm = New-Object Xml.XmlNamespaceManager($doc.NameTable)
        $nsm.AddNamespace("w", "http://schemas.openxmlformats.org/wordprocessingml/2006/main")
        foreach ($p in $doc.SelectNodes("//w:p", $nsm)) {
            $texts = $p.SelectNodes(".//w:t", $nsm)
            if ($texts.Count -eq 0) { continue }
            $full = ""; foreach ($t in $texts) { $full += $t.InnerText }
            if ($full -match 'tIntestazione3' -and ($full.Contains([char]0xF02B) -or $full.Contains('–') -or $full.Contains([char]0xF028))) {
                $texts[0].InnerText = "{<tIntestazione3>}"
                for ($i=1; $i -lt $texts.Count; $i++) { $texts[$i].InnerText = "" }
            }
        }
        $entry.Delete()
        $created = $zip.CreateEntry("word/document.xml", [IO.Compression.CompressionLevel]::Optimal)
        $settings = New-Object Xml.XmlWriterSettings
        $settings.Encoding = New-Object Text.UTF8Encoding $false
        $writer = [Xml.XmlWriter]::Create($created.Open(), $settings)
        $doc.Save($writer); $writer.Dispose()
    } finally { $zip.Dispose() }
} finally { $stream.Dispose() }
Copy-Item $tmp $path -Force
Remove-Item $tmp -Force
Write-Host "header cleaned"
