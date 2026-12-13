$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$rsq = [char]0x2019
$path = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates\FFI_Verbale_ServizioDanneggiamento.docx"

function Patch-Paragraphs([string]$path, $pairs) {
    $tmp = Join-Path $env:TEMP ("fc_fix_" + [guid]::NewGuid().ToString("N") + ".docx")
    Copy-Item $path $tmp -Force
    $stream = [IO.File]::Open($tmp, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
    try {
        $zip = New-Object IO.Compression.ZipArchive($stream, [IO.Compression.ZipArchiveMode]::Update)
        try {
            $entry = $zip.GetEntry("word/document.xml")
            $reader = New-Object IO.StreamReader($entry.Open())
            $xmlText = $reader.ReadToEnd(); $reader.Dispose()
            $doc = New-Object Xml.XmlDocument
            $doc.PreserveWhitespace = $true
            $doc.LoadXml($xmlText)
            $nsm = New-Object Xml.XmlNamespaceManager($doc.NameTable)
            $nsm.AddNamespace("w", "http://schemas.openxmlformats.org/wordprocessingml/2006/main")
            $changed = 0
            foreach ($p in $doc.SelectNodes("//w:p", $nsm)) {
                $texts = @($p.SelectNodes(".//w:t", $nsm))
                if ($texts.Count -eq 0) { continue }
                $full = ""
                foreach ($t in $texts) { $full += $t.InnerText }
                if ([string]::IsNullOrEmpty($full)) { continue }
                $new = $full
                foreach ($pair in $pairs) {
                    if ($new.Contains([string]$pair.Find)) {
                        $new = $new.Replace([string]$pair.Find, [string]$pair.Replace)
                    }
                }
                if ($new -eq $full) { continue }
                $texts[0].InnerText = $new
                for ($i = 1; $i -lt $texts.Count; $i++) { $texts[$i].InnerText = "" }
                $changed++
            }
            $entry.Delete()
            $created = $zip.CreateEntry("word/document.xml", [IO.Compression.CompressionLevel]::Optimal)
            $settings = New-Object Xml.XmlWriterSettings
            $settings.Encoding = New-Object Text.UTF8Encoding $false
            $settings.OmitXmlDeclaration = $false
            $writer = [Xml.XmlWriter]::Create($created.Open(), $settings)
            $doc.Save($writer); $writer.Dispose()
            Write-Host "Changed paragraphs: $changed"
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }
    Copy-Item $tmp $path -Force
    Remove-Item $tmp -Force
}

function Add-Pair($list, $find, $replace) {
    $list.Add([pscustomobject]@{ Find = $find; Replace = $replace }) | Out-Null
}

$pairs = New-Object 'System.Collections.Generic.List[object]'

# Blocco intero rimasto hardcoded (testo campione originale)
Add-Pair $pairs `
    ("si presentava presso questi Uffici la signora Liotino Paola, sopra meglio generalizzata, la quale denunciava che ignoti malfattori durante l" + $rsq + "arco di tempo che intercorreva dalle ore 17:30 del 27/11/2026 alle ore 09:30 del 28.11.2026 avevano danneggiato la propria autovettura  marca Toyota modello Yaris Cross in oggetto meglio indicata, la quale era stata parcata in Sammichele di Bari via Buonarroti presso il parcheggio condominiale dell" + $rsq + "abitazione, successivamente in via R. Nitti nr 21 e infine in Casamassima (BA) via G. Boccaccio all" + $rsq + "altezza dell" + $rsq + "intersezione con via Quasimodo.") `
    ("si presentava presso questi Uffici il/la Sig./Sig.ra {<tPersonaNome>}, sopra meglio generalizzato/a, il/la quale denunciava che ignoti malfattori durante l" + $rsq + "arco di tempo che intercorreva dalle ore {<tOraInizioDanno>} del {<tDataInizioDanno>} alle ore {<tOraFineDanno>} del {<tDataFineDanno>} avevano danneggiato {<tOggettoDanno>} {<tDescrizioneOggetto>} in oggetto meglio indicato/a, sito/collocato in {<tLuogoOggetto>}.")

# Residenza / stato civile ancora fissi nella riga anagrafica
Add-Pair $pairs "residente in Sammichele di Bari in via M.Buonarroti nr 34, coniugata, infermiere." "residente in {<tPersonaResidenza>}, {<tPersonaStatoCivile>}, {<tPersonaProfessione>}."
Add-Pair $pairs "residente in Sammichele di Bari in via M.Buonarroti nr 34" "residente in {<tPersonaResidenza>}"
Add-Pair $pairs "coniugata, infermiere" "{<tPersonaStatoCivile>}, {<tPersonaProfessione>}"

# Fallback pezzi singoli se il blocco lungo non matcha (spazi diversi)
Add-Pair $pairs "la signora Liotino Paola" "il/la Sig./Sig.ra {<tPersonaNome>}"
Add-Pair $pairs "Liotino Paola" "{<tPersonaNome>}"
Add-Pair $pairs "dalle ore 17:30 del 27/11/2026 alle ore 09:30 del 28.11.2026" "dalle ore {<tOraInizioDanno>} del {<tDataInizioDanno>} alle ore {<tOraFineDanno>} del {<tDataFineDanno>}"
Add-Pair $pairs "la propria autovettura  marca Toyota modello Yaris Cross in oggetto meglio indicata, la quale era stata parcata in Sammichele di Bari via Buonarroti presso il parcheggio condominiale dell'abitazione, successivamente in via R. Nitti nr 21 e infine in Casamassima (BA) via G. Boccaccio all'altezza dell'intersezione con via Quasimodo." "{<tOggettoDanno>} {<tDescrizioneOggetto>} in oggetto meglio indicato/a, sito/collocato in {<tLuogoOggetto>}."
Add-Pair $pairs ("la propria autovettura  marca Toyota modello Yaris Cross in oggetto meglio indicata, la quale era stata parcata in Sammichele di Bari via Buonarroti presso il parcheggio condominiale dell" + $rsq + "abitazione, successivamente in via R. Nitti nr 21 e infine in Casamassima (BA) via G. Boccaccio all" + $rsq + "altezza dell" + $rsq + "intersezione con via Quasimodo.") "{<tOggettoDanno>} {<tDescrizioneOggetto>} in oggetto meglio indicato/a, sito/collocato in {<tLuogoOggetto>}."

Patch-Paragraphs $path $pairs

# verify
$z = [IO.Compression.ZipFile]::OpenRead($path)
$xml = (New-Object IO.StreamReader($z.GetEntry("word/document.xml").Open())).ReadToEnd()
$z.Dispose()
$plain = ([regex]::Replace($xml, "</w:p>", "`n") -replace "<[^>]+>", "") -replace "&lt;","<" -replace "&gt;",">"
foreach ($needle in @("Toyota", "Liotino", "Buonarroti", "Casamassima", "tLuogoOggetto", "tPersonaNome")) {
    Write-Host "$needle => $(($plain.Split([string[]]@($needle),[StringSplitOptions]::None).Length - 1))"
}
