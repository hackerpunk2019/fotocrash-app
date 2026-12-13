$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$outDir = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates"
$rsq = [char]0x2019

function Add-Pair($list, [string]$find, [string]$replace) {
    $list.Add([pscustomobject]@{ Find = $find; Replace = $replace }) | Out-Null
}

function Patch-DocxParagraphs([string]$path, $pairs) {
    $tmp = Join-Path $env:TEMP ("fc_vb2_" + [guid]::NewGuid().ToString("N") + ".docx")
    Copy-Item $path $tmp -Force
    $stream = [IO.File]::Open($tmp, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
    try {
        $zip = New-Object IO.Compression.ZipArchive($stream, [IO.Compression.ZipArchiveMode]::Update)
        try {
            $entry = $zip.GetEntry("word/document.xml")
            $reader = New-Object IO.StreamReader($entry.Open())
            $xmlText = $reader.ReadToEnd()
            $reader.Dispose()

            $doc = New-Object Xml.XmlDocument
            $doc.PreserveWhitespace = $true
            $doc.LoadXml($xmlText)
            $nsm = New-Object Xml.XmlNamespaceManager($doc.NameTable)
            $nsm.AddNamespace("w", "http://schemas.openxmlformats.org/wordprocessingml/2006/main")

            $changed = 0
            $paras = @($doc.SelectNodes("//w:p", $nsm))
            foreach ($p in $paras) {
                $texts = @($p.SelectNodes(".//w:t", $nsm))
                if ($texts.Count -eq 0) { continue }

                # 1) Prefer replace inside a single w:t (keeps run formatting)
                $localChange = $false
                foreach ($t in $texts) {
                    $val = $t.InnerText
                    $newVal = $val
                    foreach ($pair in $pairs) {
                        if ($newVal.Contains([string]$pair.Find)) {
                            $newVal = $newVal.Replace([string]$pair.Find, [string]$pair.Replace)
                        }
                    }
                    if ($newVal -ne $val) {
                        $t.InnerText = $newVal
                        $localChange = $true
                    }
                }
                if ($localChange) { $changed++; continue }

                # 2) Fallback: text split across runs — concatenate, replace, keep first run props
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

            # Drop paragraphs that became empty after clearing damage lines
            foreach ($p in @($doc.SelectNodes("//w:p", $nsm))) {
                $texts = @($p.SelectNodes(".//w:t", $nsm))
                $full = ""
                foreach ($t in $texts) { $full += $t.InnerText }
                if ($texts.Count -gt 0 -and [string]::IsNullOrWhiteSpace($full) -and $null -eq $p.SelectSingleNode(".//w:drawing|w:pict", $nsm)) {
                    # keep structural empty paras that have only pPr spacing? remove pure empties from damage cleanup
                    if ($full -eq "" -and $texts.Count -ge 1 -and ($texts | ForEach-Object { $_.InnerText }).Count -eq $texts.Count) {
                        # only remove if all w:t empty AND no useful pPr jc? safer: skip
                    }
                }
            }

            $entry.Delete()
            $created = $zip.CreateEntry("word/document.xml", [IO.Compression.CompressionLevel]::Optimal)
            $settings = New-Object Xml.XmlWriterSettings
            $settings.Encoding = New-Object Text.UTF8Encoding $false
            $settings.OmitXmlDeclaration = $false
            $writer = [Xml.XmlWriter]::Create($created.Open(), $settings)
            $doc.Save($writer)
            $writer.Dispose()
            Write-Host "PATCHED $(Split-Path $path -Leaf) paragraphs=$changed"
        }
        finally { $zip.Dispose() }
    }
    finally { $stream.Dispose() }
    Copy-Item $tmp $path -Force
    Remove-Item $tmp -Force
}

$disp = New-Object 'System.Collections.Generic.List[object]'
Add-Pair $disp "LEGIONE CARABINIERI PUGLIA" "{<tIntestazione1>}"
Add-Pair $disp "- Stazione di Sammichele di Bari-" "{<tIntestazione2>}"
Add-Pair $disp "Piazza A. Moro nr. 17– tel. /fax 080/8910738" "{<tIntestazione3>}"
Add-Pair $disp "e-mail: stba331a60@carabinieri.it pec: tba26529@pec.carabinieri.it" "{<tIntestazione4>}"
Add-Pair $disp "dispositivo periferica USB" "dispositivo {<tDispositivo>}"
Add-Pair $disp "truffa/frode informatica" "{<tReato>}"
Add-Pair $disp "GASPARRO Andrea Salvatore" "{<tPersonaNome>}"
Add-Pair $disp "San Miniato (PI)" "{<tPersonaNatoA>}"
Add-Pair $disp "02/01/1999" "{<tPersonaDataNascita>}"
Add-Pair $disp "Sammichele di Bari alla via Leon battista nr 2" "{<tPersonaResidenza>}"
Add-Pair $disp "3276759545" "{<tPersonaTel>}"
Add-Pair $disp "28 Novembre 2026" "{<tDataVerbale>}"
Add-Pair $disp "14:34" "{<tOraVerbale>}"
Add-Pair $disp "Comando Stazione Carabinieri di Sammichele di Bari (BA)" "{<tLuogoUfficio>}"
Add-Pair $disp "App.sc.q.s Curzi Fernando L." "{<tVerbalizzante>}"
Add-Pair $disp ("carta d" + $rsq + "identità elettronica nr CA93637VP ril. Il 13/05/2025") "{<tDocumentoTipo>} nr {<tDocumentoNr>} ril. il {<tDocumentoRilascio>}"
Add-Pair $disp "pennetta USB" "{<tDispositivo>}"
Add-Pair $disp "frode informatica" "{<tReato>}"
Add-Pair $disp "Nr 1 file video formato mp4 in merito allo stato fisico di consegna del plico preliminarmente alla sua apertura;" "{<tElencoFile>}"
Add-Pair $disp "Nr 1 file testo formato pdf contenente 57 pagine dello scambio chat con WathsApp avvenuta con il venditore;" ""
Add-Pair $disp "Nr 24 file audio formato OGG in merito ai vocali scambiati con il venditore su WathsApp;" ""
Add-Pair $disp "Nr 1 file immagine formato .jpg raffigurante la transazione di pagamento avvenuta su paypal;" ""
Add-Pair $disp ("Nr 1 copia dell" + $rsq + "estratto conto di postepay;") ""
Add-Pair $disp "Nr 1 copia della lista movimenti di paypal." ""

$dann = New-Object 'System.Collections.Generic.List[object]'
Add-Pair $dann ("avevano danneggiato la propria autovettura  marca Toyota modello Yaris Cross in oggetto meglio indicata, la quale era stata parcata in Sammichele di Bari via Buonarroti presso il parcheggio condominiale dell" + $rsq + "abitazione, successivamente in via R. Nitti nr 21 e infine in Casamassima (BA) via G. Boccaccio all" + $rsq + "altezza dell" + $rsq + "intersezione con via Quasimodo.") "avevano danneggiato {<tOggettoDanno>} {<tDescrizioneOggetto>} in oggetto meglio indicato/a, sito/collocato in {<tLuogoOggetto>}."
Add-Pair $dann "dalle ore 17:30 del 27/11/2026 alle ore 09:30 del 28.11.2026" "dalle ore {<tOraInizioDanno>} del {<tDataInizioDanno>} alle ore {<tOraFineDanno>} del {<tDataFineDanno>}"
Add-Pair $dann "eseguito alle ore 11:30 circa del 28.11.2026" "eseguita alle ore {<tOraIspezione>} circa del {<tDataIspezione>}"
Add-Pair $dann "In data odierna alle ore 11:30" "In data odierna alle ore {<tOraIspezione>}"
Add-Pair $dann ("L" + $rsq + "anno 2026 addì 28 del mese di Novembre in Sammichele di Bari") ("L" + $rsq + "anno {<tAnno>} addì {<tGiorno>} del mese di {<tMese>} in {<tLuogoRelazione>}")
Add-Pair $dann ("dell" + $rsq + "autovettura Toyota Yaris-Cross di colore verde targata HB105DK") "di {<tOggettoDanno>} {<tDescrizioneOggetto>}"
Add-Pair $dann "Comando Legione Carabinieri Puglia" "{<tIntestazione1>}"
Add-Pair $dann "Stazione di Sammichele di Bari" "{<tIntestazione2>}"
Add-Pair $dann "Indirizzo di Posta Elettronica -stba331a60@carabinieri.it-" "{<tIntestazione4>}"
Add-Pair $dann "Relazione di servizio relativa all" "{<tTipoAtto>} relativa all"
Add-Pair $dann "del veicolo eseguita" "di {<tOggettoDanno>} eseguita"
Add-Pair $dann "del veicolo eseguito" "di {<tOggettoDanno>} eseguita"
Add-Pair $dann "LIOTINO Paola" "{<tPersonaNome>}"
Add-Pair $dann "Liotino Paola" "{<tPersonaNome>}"
Add-Pair $dann "Gioia del Colle" "{<tPersonaNatoA>}"
Add-Pair $dann "02/08/1975" "{<tPersonaDataNascita>}"
Add-Pair $dann "Sammichele di Bari in via M.Buonarroti nr 34" "{<tPersonaResidenza>}"
Add-Pair $dann "coniugata, infermiere" "{<tPersonaStatoCivile>}, {<tPersonaProfessione>}"
Add-Pair $dann "alle ore 11:50" "alle ore {<tOraRelazione>}"
Add-Pair $dann "App.sc Q.S Curzi Fernando Lucio" "{<tVerbalizzante>}"
Add-Pair $dann "09:00/17:00" "{<tTurno>}"
Add-Pair $dann "mi portavo fuori la caserma ove era parcheggiato il veicolo e constatavo i seguenti danni alle parti di carrozzeria di seguito meglio descritti:" "mi portavo sul posto e constatavo i seguenti danni di seguito meglio descritti:"
Add-Pair $dann "graffi e lievi ammaccature sportelli lato sinistro e destro , " "{<tElencoDanni>}"
Add-Pair $dann "graffi carrozzeria altezza ruota sinistra e destra;" ""
Add-Pair $dann "graffi cofano anteriore;" ""
Add-Pair $dann "graffi parafango sinistro e destro;" ""
Add-Pair $dann "graffi sportellone posteriore." ""
Add-Pair $dann "alle parti di carrozzeria danneggiate" "alle parti danneggiate"
Add-Pair $dann ("Dall" + $rsq + "ispezione effettuata non sono emerse tracce utili per addivenire all" + $rsq + "identificazione degli autori del gesto delittuoso.") "{<tNoteIspezione>}"
Add-Pair $dann "Piazza A. Moro 17" "{<tIntestazione3>}"
Add-Pair $dann "080/8917210" ""

Patch-DocxParagraphs (Join-Path $outDir "FFI_Verbale_DispositivoConsegnato.docx") $disp
Patch-DocxParagraphs (Join-Path $outDir "FFI_Verbale_ServizioDanneggiamento.docx") $dann

# Ensure legenda still says Effige
$leg = New-Object 'System.Collections.Generic.List[object]'
Add-Pair $leg "Allegato" "Effige"
$legPath = Join-Path $outDir "FFI_Legenda.docx"
# only if still Allegato
$z = [IO.Compression.ZipFile]::OpenRead($legPath)
$lx = (New-Object IO.StreamReader($z.GetEntry("word/document.xml").Open())).ReadToEnd()
$z.Dispose()
if ($lx.Contains("Allegato")) { Patch-DocxParagraphs $legPath $leg } else { Write-Host "Legenda already Effige" }

Write-Host "Done."
