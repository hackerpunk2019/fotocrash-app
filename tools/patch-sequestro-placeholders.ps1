$ErrorActionPreference = "Stop"
$path = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates\FFI_Verbale_Sequestro.docx"

Get-Process WINWORD -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

$word = New-Object -ComObject Word.Application
$word.Visible = $false
$word.DisplayAlerts = 0
try {
    $doc = $word.Documents.Open([string]$path, $false, $false)
    $find = $doc.Content.Find

    function Replace-All([string]$findText, [string]$replaceText) {
        $find.ClearFormatting() | Out-Null
        $find.Replacement.ClearFormatting() | Out-Null
        $find.Text = $findText
        $find.Replacement.Text = $replaceText
        $find.Forward = $true
        $find.Wrap = 1
        $find.Format = $false
        $find.MatchCase = $false
        $find.MatchWholeWord = $false
        $find.MatchWildcards = $false
        $ok = $find.Execute(
            [ref]$findText, $false, $false, $false, $false, $false, $true, 1, $false,
            [ref]$replaceText, 2)
        Write-Host ("Replace '{0}' -> {1}" -f $findText.Substring(0, [Math]::Min(50, $findText.Length)), $ok)
    }

    Replace-All "Legione Carabinieri Campania" "{<tIntestazione1>}"
    Replace-All "Compagnia di Marcianise" "{<tIntestazione2>}"
    Replace-All "Nucleo Operativo e Radiomobile" "{<tIntestazione3>}"
    Replace-All "Aliquota Radiomobile" "{<tIntestazione4>}"
    Replace-All "OGGETTO:Verbale di sequestro penale ex art 354 C.P.P. di  :--------------//" "OGGETTO: Verbale di sequestro penale ex art. 354 c.p.p. di: {<tOggettoSequestro>}"

    # Elenco sample → placeholder (prima riga) + svuota le altre
    Replace-All "Nr 1 pacco di fazzolettini morbidi di pura ovatta di cellulosa confezionati raffigurante marca" "{<tElencoOggettiSequestro>}"
    # leftover after partial match may remain; clean known leftovers via paragraph walk below

    Replace-All "KOVAL Inna, nata in Ucraina il 03/07/1972, residente in Ucraina, ma di fatto domiciliata in Giugliano in Campania (NA) alla via Spazzilli nr 40, tel. 380/2005523-/" "{<tPersonaNome>}, nato/a a {<tPersonaNatoA>} il {<tPersonaDataNascita>}, residente in {<tPersonaResidenza>}, tel. {<tPersonaTel>}"

    Replace-All "L'anno 2013 addi 23 del mese di settembre, negli uffici del Comando in Intestazione, alle ore 13:30; -------------------------//" "L'anno {<tAnno>} addi {<tGiorno>} del mese di {<tMese>}, negli uffici del Comando in Intestazione, alle ore {<tOraSequestro>};"

    $doc.Save()
    $doc.Close($false)
    Write-Host "Word pass done"
}
finally {
    $word.Quit()
    [Runtime.InteropServices.Marshal]::ReleaseComObject($word) | Out-Null
    [GC]::Collect(); [GC]::WaitForPendingFinalizers()
}

# XML paragraph-level cleanup / precise replacements
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$tmp = Join-Path $env:TEMP ("fc_seq_" + [guid]::NewGuid().ToString("N") + ".docx")
Copy-Item $path $tmp -Force
$stream = [IO.File]::Open($tmp, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
try {
    $zip = New-Object IO.Compression.ZipArchive($stream, [IO.Compression.ZipArchiveMode]::Update)
    try {
        $entry = $zip.GetEntry("word/document.xml")
        $reader = New-Object IO.StreamReader($entry.Open())
        $xmlText = $reader.ReadToEnd()
        $reader.Dispose()

        $docXml = New-Object Xml.XmlDocument
        $docXml.PreserveWhitespace = $true
        $docXml.LoadXml($xmlText)
        $nsm = New-Object Xml.XmlNamespaceManager($docXml.NameTable)
        $nsm.AddNamespace("w", "http://schemas.openxmlformats.org/wordprocessingml/2006/main")

        function Set-ParaText($p, [string]$text) {
            $texts = @($p.SelectNodes(".//w:t", $nsm))
            if ($texts.Count -eq 0) { return }
            $texts[0].InnerText = $text
            for ($i = 1; $i -lt $texts.Count; $i++) { $texts[$i].InnerText = "" }
        }

        function Get-ParaText($p) {
            $full = ""
            foreach ($t in $p.SelectNodes(".//w:t", $nsm)) { $full += $t.InnerText }
            return $full
        }

        foreach ($p in @($docXml.SelectNodes("//w:p", $nsm))) {
            $full = Get-ParaText $p
            if ([string]::IsNullOrWhiteSpace($full)) { continue }

            if ($full -match "ElencoOggettiSequestro" -or $full -match "fazzolettini|SCALA") {
                Set-ParaText $p "{<tElencoOggettiSequestro>}"
                continue
            }
            if ($full -match "salviette|SOFFICE|profilattici|SERENA") {
                Set-ParaText $p ""
                continue
            }
            if ($full -match "add[iì].*mese di settembre" -or ($full -match "L.anno 2013" -or $full -match "L'anno 2013")) {
                Set-ParaText $p "L'anno {<tAnno>} addì {<tGiorno>} del mese di {<tMese>}, negli uffici del Comando in Intestazione, alle ore {<tOraSequestro>};"
                continue
            }
            if ($full -match "Noi sottoscritti Ufficiali" -or $full -match "procedevano al sequestro") {
                Set-ParaText $p "{<tNarrativaSequestro>}"
                continue
            }
            if ($full -match "KOVAL|Ucraina|Spazzilli" -and $full -notmatch "PersonaNome") {
                Set-ParaText $p "{<tPersonaNome>}, nato/a a {<tPersonaNatoA>} il {<tPersonaDataNascita>}, residente in {<tPersonaResidenza>}, tel. {<tPersonaTel>}"
                continue
            }
            if ($full -match "OGGETTO:.*sequestro" -and $full -notmatch "OggettoSequestro") {
                Set-ParaText $p "OGGETTO: Verbale di sequestro penale ex art. 354 c.p.p. di: {<tOggettoSequestro>}"
                continue
            }
        }

        $entry.Delete()
        $created = $zip.CreateEntry("word/document.xml", [IO.Compression.CompressionLevel]::Optimal)
        $settings = New-Object Xml.XmlWriterSettings
        $settings.Encoding = New-Object Text.UTF8Encoding $false
        $settings.OmitXmlDeclaration = $false
        $writer = [Xml.XmlWriter]::Create($created.Open(), $settings)
        $docXml.Save($writer)
        $writer.Dispose()
        Write-Host "XML patched"
    }
    finally { $zip.Dispose() }
}
finally { $stream.Dispose() }

Copy-Item $tmp $path -Force
Remove-Item $tmp -Force

# verify
$zip2 = [IO.Compression.ZipFile]::OpenRead($path)
$e2 = $zip2.GetEntry("word/document.xml")
$sr2 = New-Object IO.StreamReader($e2.Open()); $xml2 = $sr2.ReadToEnd(); $sr2.Close(); $zip2.Dispose()
$v = New-Object Xml.XmlDocument; $v.PreserveWhitespace = $true; $v.LoadXml($xml2)
$nsm2 = New-Object Xml.XmlNamespaceManager($v.NameTable)
$nsm2.AddNamespace("w", "http://schemas.openxmlformats.org/wordprocessingml/2006/main")
$i = 0
foreach ($p in $v.SelectNodes("//w:p", $nsm2)) {
    $full = ""
    foreach ($t in $p.SelectNodes(".//w:t", $nsm2)) { $full += $t.InnerText }
    if ($full.Trim().Length -gt 0) {
        $i++
        Write-Host ("P{0}: {1}" -f $i, $full)
    }
}
