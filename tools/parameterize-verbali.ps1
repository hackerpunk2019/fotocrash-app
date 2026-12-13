$ErrorActionPreference = "Stop"
$dir = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates"

function Set-DocText([string]$path, [string]$text) {
    $word = New-Object -ComObject Word.Application
    $word.Visible = $false
    $word.DisplayAlerts = 0
    try {
        $doc = $word.Documents.Open($path)
        $doc.Content.Text = $text
        $doc.Content.Font.Name = "Times New Roman"
        $doc.Content.Font.Size = 11
        $doc.Save()
        $doc.Close($false)
        Write-Host "Wrote $path"
    }
    finally {
        $word.Quit()
        [Runtime.InteropServices.Marshal]::ReleaseComObject($word) | Out-Null
        [GC]::Collect(); [GC]::WaitForPendingFinalizers()
    }
}

$dispositivo = @"
{<tIntestazione1>}
{<tIntestazione2>}
{<tIntestazione3>}
{<tIntestazione4>}

OGGETTO: Verbale di acquisizione file media contenuti nel dispositivo {<tDispositivo>} in merito alla querela per {<tReato>} sporta da: {<tPersonaNome>} nato/a a {<tPersonaNatoA>} il {<tPersonaDataNascita>}, residente in {<tPersonaResidenza>}, tel: {<tPersonaTel>}.
===============================================================================
Il {<tDataVerbale>}, alle ore {<tOraVerbale>}, negli uffici del {<tLuogoUfficio>}, dinanzi al sottoscritto Agente di P.G. {<tVerbalizzante>} in servizio al reparto di cui all'intestazione, è presente il/la Sig./Sig.ra {<tPersonaNome>} nato/a a {<tPersonaNatoA>} il {<tPersonaDataNascita>}, residente in {<tPersonaResidenza>}, identificato/a mediante esibizione di {<tDocumentoTipo>} nr {<tDocumentoNr>} ril. il {<tDocumentoRilascio>}, il/la quale consegnava spontaneamente un dispositivo {<tDispositivo>} a seguito della querela sporta presso questi uffici per {<tReato>} contenente i seguenti file media:

{<tElencoFile>}

------------------------------------------------------------------------------------------------------------------------------------
Il presente verbale, riletto, confermato e sottoscritto, è redatto in triplice, di cui una trasmessa all'A.G. inquirente, una rimessa nelle mani del/della Sig./Sig.ra {<tPersonaNome>}, l'altra conservata agli atti di questo Ufficio.
-----------------------------------------------------------------------------------------------------------------

Firma della persona                                                                                                                      I verbalizzanti
dalla quale sono stati acquisiti i file

_________________________                                                                                  _________________________
"@

$danneggiamento = @"
{<tIntestazione1>}
{<tIntestazione2>}
{<tIntestazione3>}
{<tIntestazione4>}

{<tTipoAtto>} relativa all'ispezione e constatazione di {<tOggettoDanno>} eseguita alle ore {<tOraIspezione>} circa del {<tDataIspezione>} a seguito della denuncia/querela di danneggiamento contro ignoti di {<tOggettoDanno>} {<tDescrizioneOggetto>}, sporta da:

{<tPersonaNome>}, nato/a in {<tPersonaNatoA>} il {<tPersonaDataNascita>} e residente in {<tPersonaResidenza>}, {<tPersonaStatoCivile>}, {<tPersonaProfessione>}.

L'anno {<tAnno>} addì {<tGiorno>} del mese di {<tMese>} in {<tLuogoRelazione>} nell'Ufficio del Comando Stazione Carabinieri alle ore {<tOraRelazione>}, il sottoscritto Agente di P.G. {<tVerbalizzante>} effettivo alla suddetta Stazione con turno {<tTurno>} riferisce a chi di dovere quanto segue:
In data odierna alle ore {<tOraIspezione>}, si presentava presso questi Uffici il/la Sig./Sig.ra {<tPersonaNome>}, sopra meglio generalizzato/a, il/la quale denunciava che ignoti malfattori durante l'arco di tempo che intercorreva dalle ore {<tOraInizioDanno>} del {<tDataInizioDanno>} alle ore {<tOraFineDanno>} del {<tDataFineDanno>} avevano danneggiato {<tOggettoDanno>} {<tDescrizioneOggetto>} in oggetto meglio indicato/a, sito/collocato in {<tLuogoOggetto>}.
Per gli accertamenti del caso mi portavo sul posto e constatavo i seguenti danni di seguito meglio descritti:

{<tElencoDanni>}

Si effettuavano fotografie alle parti danneggiate appena menzionate acquisendole agli atti mediante fascicolo fotografico. {<tNoteIspezione>}
Di quanto sopra è verbale.
Fatto, letto, confermato e sottoscritto in data e luogo di cui sopra.




                                                                                             IL VERBALIZZANTE

								_________________________
"@

Get-Process WINWORD -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 1

Set-DocText (Join-Path $dir "FFI_Verbale_DispositivoConsegnato.docx") $dispositivo
Start-Sleep -Seconds 1
Set-DocText (Join-Path $dir "FFI_Verbale_ServizioDanneggiamento.docx") $danneggiamento

# Remove .txt helpers from templates folder (not needed at runtime)
Remove-Item (Join-Path $dir "FFI_Verbale_DispositivoConsegnato.txt") -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $dir "FFI_Verbale_ServizioDanneggiamento.txt") -Force -ErrorAction SilentlyContinue
Write-Host "Done."
