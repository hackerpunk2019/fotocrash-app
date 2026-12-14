# Guida utente — PhotoCrash

## Requisiti

- Windows 10/11 (x64)
- .NET 10 Desktop Runtime (se non usi il pacchetto self-contained dalla Release)

## Installazione rapida

1. Apri [Releases](https://github.com/hackerpunk2019/fotocrash-app/releases) (**Update fix**).
2. **Portable (consigliato in caserma):** `PhotoCrash-win-x64.rar`/`.zip` → estrai → `PhotoCrash.exe`.
3. **Installer (opzionale):** `PhotoCrash-Setup-win-x64.exe` (LocalAppData, senza admin).
4. **Builder:** `PhotoCrash-InstallerBuilder.zip` + `.\tools\Publish-Release.ps1` per ricostruire portable e Setup.

In alternativa, dal sorgente:

```powershell
dotnet run --project src/FotoCrash.App -c Release
```

## Schermata Home

- **Crea nuovo** (sinistri): fascicolo fotografico descrittivo.
- **Crea nuovo** (reati vari): fascicolo identificativo + verbali (modulo Premium se bloccato).
- **Progetti salvati:** doppio clic per aprire; Apri / Rinomina / Elimina.
- **Impostazioni:** logo, militari operanti, crediti, aggiornamenti, attivazione chiave.
- Link **Update fix · Scarica su GitHub (Releases)** → pagina download ZIP/RAR portable (non il codice sorgente; niente installer).
- Se c’è una versione più recente, in Home compare un banner **Update fix**.

## Editor fascicolo

1. Imposta nome progetto, oggetto, descrizione, luogo, data.
2. **Aggiungi** foto; ordina con Su/Giù, ruota, rimuovi.
3. Scegli foto per pagina (1/2/4) e firme se necessario.
4. Per fascicolo reati: seleziona tipo verbale e compila i campi.
5. **Salva** (file `.fotocrash`) e **Genera Word**.

I documenti Word finiscono in `%LocalAppData%\PhotoCrash\Output\` (o cartella Output della distribuzione).

## Impostazioni

- **Logo / stemma** intestazione documenti.
- **Militari operanti** (precompilati sulla prima pagina).
- **Crediti** e link aggiornamenti.
- **Attiva chiave…** per sbloccare Premium; **Richiedi via e-mail** apre il client mail verso il supporto.

## Tipi di fascicolo

| Tipo | Contenuto tipico |
|------|------------------|
| Descrittivo (sinistri) | Foto con didascalie e firme |
| Identificativo (reati) | Effigi, legenda, verbali |

### Verbali (Premium)

Template in `Assets/Templates/Verbali/`:

- acquisizione dispositivo
- relazione danneggiamento
- sequestro

## Progetti

I progetti `.fotocrash` restano in `%LocalAppData%\PhotoCrash\Projects\` (migrazione automatica dalle cartelle legacy accanto all’exe, se presenti).

## Supporto

- E-mail: **serafin654@proton.me**
- Aggiornamenti: https://github.com/hackerpunk2019/fotocrash-app/releases
