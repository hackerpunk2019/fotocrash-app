$ErrorActionPreference = "Stop"
$srcDir = "c:\Users\ultim\Documents\Progetti\FotoCrashApp"
$outDir = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates"
$rsq = [char]0x2019

function Convert-Doc([string]$inName, [string]$outName) {
    $inPath = Join-Path $srcDir $inName
    $outPath = Join-Path $outDir $outName
    if (Test-Path $outPath) { Remove-Item $outPath -Force }
    $word = New-Object -ComObject Word.Application
    $word.Visible = $false
    $word.DisplayAlerts = 0
    try {
        $doc = $word.Documents.Open($inPath)
        $doc.SaveAs2($outPath, 16)
        $doc.Close($false)
    }
    finally {
        $word.Quit()
        [Runtime.InteropServices.Marshal]::ReleaseComObject($word) | Out-Null
        [GC]::Collect(); [GC]::WaitForPendingFinalizers()
    }
    return $outPath
}

function Replace-All([object]$doc, [string]$findText, [string]$replaceText) {
    $find = $doc.Content.Find
    $find.ClearFormatting()
    $find.Replacement.ClearFormatting()
    $find.Text = $findText
    $find.Replacement.Text = $replaceText
    $find.Forward = $true
    $find.Wrap = 1
    $find.Format = $false
    $find.MatchCase = $false
    $find.MatchWholeWord = $false
    $find.MatchWildcards = $false
    # Replace All = 2
    $null = $find.Execute(
        $findText, $false, $false, $false, $false, $false, $true, 1, $false, $replaceText, 2)
}

function Patch-WithWord([string]$path, [object[]]$pairs) {
    $word = New-Object -ComObject Word.Application
    $word.Visible = $false
    $word.DisplayAlerts = 0
    try {
        $doc = $word.Documents.Open($path)
        # Remove headers/footers so fascicolo header is the only concern we handle in code;
        # verbale keeps its own body letterhead only.
        foreach ($section in $doc.Sections) {
            foreach ($hdr in @($section.Headers.Item(1), $section.Headers.Item(2), $section.Headers.Item(3))) {
                try { $hdr.Range.Delete() } catch {}
            }
            foreach ($ftr in @($section.Footers.Item(1), $section.Footers.Item(2), $section.Footers.Item(3))) {
                try { $ftr.Range.Delete() } catch {}
            }
        }
        foreach ($pair in $pairs) {
            Replace-All $doc ([string]$pair[0]) ([string]$pair[1])
        }
        $doc.Save()
        $doc.Close($false)
        Write-Host "WORD-PATCHED $(Split-Path $path -Leaf)"
    }
    finally {
        $word.Quit()
        [Runtime.InteropServices.Marshal]::ReleaseComObject($word) | Out-Null
        [GC]::Collect(); [GC]::WaitForPendingFinalizers()
    }
}

Get-Process WINWORD -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

$disp = Convert-Doc "verbale_acquisizione_immagini_dispositivo_consegnato.doc" "FFI_Verbale_DispositivoConsegnato.docx"
Start-Sleep -Seconds 1
$dann = Convert-Doc "Relazione_servizio_danneggiamento.doc" "FFI_Verbale_ServizioDanneggiamento.docx"
Start-Sleep -Seconds 1

$dispPairs = @(
    @("LEGIONE CARABINIERI PUGLIA", "{<tIntestazione1>}"),
    @("- Stazione di Sammichele di Bari-", "{<tIntestazione2>}"),
    @("Piazza A. Moro nr. 17– tel. /fax 080/8910738", "{<tIntestazione3>}"),
    @("e-mail: stba331a60@carabinieri.it pec: tba26529@pec.carabinieri.it", "{<tIntestazione4>}"),
    @("dispositivo periferica USB", "dispositivo {<tDispositivo>}"),
    @("truffa/frode informatica", "{<tReato>}"),
    @("GASPARRO Andrea Salvatore", "{<tPersonaNome>}"),
    @("San Miniato (PI)", "{<tPersonaNatoA>}"),
    @("02/01/1999", "{<tPersonaDataNascita>}"),
    @("Sammichele di Bari alla via Leon battista nr 2", "{<tPersonaResidenza>}"),
    @("3276759545", "{<tPersonaTel>}"),
    @("28 Novembre 2026", "{<tDataVerbale>}"),
    @("14:34", "{<tOraVerbale>}"),
    @("Comando Stazione Carabinieri di Sammichele di Bari (BA)", "{<tLuogoUfficio>}"),
    @("App.sc.q.s Curzi Fernando L.", "{<tVerbalizzante>}"),
    @(("carta d" + $rsq + "identità elettronica nr CA93637VP ril. Il 13/05/2025"), "{<tDocumentoTipo>} nr {<tDocumentoNr>} ril. il {<tDocumentoRilascio>}"),
    @("pennetta USB", "{<tDispositivo>}"),
    @("frode informatica", "{<tReato>}"),
    @("Nr 1 file video formato mp4 in merito allo stato fisico di consegna del plico preliminarmente alla sua apertura;", "{<tElencoFile>}"),
    @("Nr 1 file testo formato pdf contenente 57 pagine dello scambio chat con WathsApp avvenuta con il venditore;", ""),
    @("Nr 24 file audio formato OGG in merito ai vocali scambiati con il venditore su WathsApp;", ""),
    @("Nr 1 file immagine formato .jpg raffigurante la transazione di pagamento avvenuta su paypal;", ""),
    @(("Nr 1 copia dell" + $rsq + "estratto conto di postepay;"), ""),
    @("Nr 1 copia della lista movimenti di paypal.", "")
)

$dannPairs = @(
    @(("avevano danneggiato la propria autovettura  marca Toyota modello Yaris Cross in oggetto meglio indicata, la quale era stata parcata in Sammichele di Bari via Buonarroti presso il parcheggio condominiale dell" + $rsq + "abitazione, successivamente in via R. Nitti nr 21 e infine in Casamassima (BA) via G. Boccaccio all" + $rsq + "altezza dell" + $rsq + "intersezione con via Quasimodo."),
      "avevano danneggiato {<tOggettoDanno>} {<tDescrizioneOggetto>} in oggetto meglio indicato/a, sito/collocato in {<tLuogoOggetto>}."),
    @("dalle ore 17:30 del 27/11/2026 alle ore 09:30 del 28.11.2026", "dalle ore {<tOraInizioDanno>} del {<tDataInizioDanno>} alle ore {<tOraFineDanno>} del {<tDataFineDanno>}"),
    @("eseguito alle ore 11:30 circa del 28.11.2026", "eseguita alle ore {<tOraIspezione>} circa del {<tDataIspezione>}"),
    @("In data odierna alle ore 11:30", "In data odierna alle ore {<tOraIspezione>}"),
    @(("L" + $rsq + "anno 2026 addì 28 del mese di Novembre in Sammichele di Bari"), ("L" + $rsq + "anno {<tAnno>} addì {<tGiorno>} del mese di {<tMese>} in {<tLuogoRelazione>}")),
    @(("dell" + $rsq + "autovettura Toyota Yaris-Cross di colore verde targata HB105DK"), "di {<tOggettoDanno>} {<tDescrizioneOggetto>}"),
    @("Comando Legione Carabinieri Puglia", "{<tIntestazione1>}"),
    @("Stazione di Sammichele di Bari", "{<tIntestazione2>}"),
    @("Indirizzo di Posta Elettronica -stba331a60@carabinieri.it-", "{<tIntestazione4>}"),
    @("Relazione di servizio relativa all", "{<tTipoAtto>} relativa all"),
    @("del veicolo eseguita", "di {<tOggettoDanno>} eseguita"),
    @("del veicolo eseguito", "di {<tOggettoDanno>} eseguita"),
    @("LIOTINO Paola", "{<tPersonaNome>}"),
    @("Liotino Paola", "{<tPersonaNome>}"),
    @("Gioia del Colle", "{<tPersonaNatoA>}"),
    @("02/08/1975", "{<tPersonaDataNascita>}"),
    @("Sammichele di Bari in via M.Buonarroti nr 34", "{<tPersonaResidenza>}"),
    @("coniugata, infermiere", "{<tPersonaStatoCivile>}, {<tPersonaProfessione>}"),
    @("alle ore 11:50", "alle ore {<tOraRelazione>}"),
    @("App.sc Q.S Curzi Fernando Lucio", "{<tVerbalizzante>}"),
    @("09:00/17:00", "{<tTurno>}"),
    @("mi portavo fuori la caserma ove era parcheggiato il veicolo e constatavo i seguenti danni alle parti di carrozzeria di seguito meglio descritti:", "mi portavo sul posto e constatavo i seguenti danni di seguito meglio descritti:"),
    @("graffi e lievi ammaccature sportelli lato sinistro e destro , ", "{<tElencoDanni>}"),
    @("graffi carrozzeria altezza ruota sinistra e destra;", ""),
    @("graffi cofano anteriore;", ""),
    @("graffi parafango sinistro e destro;", ""),
    @("graffi sportellone posteriore.", ""),
    @("alle parti di carrozzeria danneggiate", "alle parti danneggiate"),
    @(("Dall" + $rsq + "ispezione effettuata non sono emerse tracce utili per addivenire all" + $rsq + "identificazione degli autori del gesto delittuoso."), "{<tNoteIspezione>}"),
    @("Piazza A. Moro 17", "{<tIntestazione3>}"),
    @("080/8917210", "")
)

Patch-WithWord $disp $dispPairs
Start-Sleep -Seconds 1
Patch-WithWord $dann $dannPairs
Write-Host "Done."
