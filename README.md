# FotoCrash

Applicazione Windows (WPF, .NET 10) per creare fascicoli fotografici Word, con **salvataggio e riapertura progetti** (`.fotocrash`).

Replica funzionale di PGFotoDoc Free, con gestione progetti: puoi interrompere il lavoro e riprenderlo senza dover generare subito i documenti.

**Aggiornamenti:** https://github.com/hackerpunk2019/fotocrash-app

## Avvio

```powershell
dotnet run --project src/FotoCrash.App -c Release
```

Oppure esegui:

`src\FotoCrash.App\bin\Release\net10.0-windows\FotoCrash.exe`

## Funzionalità

- Gestione progetti **interna** nella cartella `Projects` accanto all’eseguibile (apri / salva / rinomina / elimina dalla UI)
- Fascicolo **descrittivo** (1/2/4 foto per pagina) e **identificativo** (legenda + verbale opzionale con select del tipo)
- Template verbali in `Assets\Templates\Verbali\` (campioni `.doc` in `Verbali\Campioni\`)
- Due **operanti** + **nome Comandante/Vice** separati (Impostazioni)
- Logo di default incorporato e inserito nell’intestazione Word
- Generazione documenti in `Output\`
- Impostazioni in `Data\settings.json`

## Cartelle runtime (accanto a FotoCrash.exe)

- `Projects\` — progetti `.fotocrash`
- `Data\` — settings + logo utente
- `Output\` — Word generati
- `Assets\logo.jpg` — logo di default
- `Assets\Templates\` — layout fascicolo
- `Assets\Templates\Verbali\` — template verbali usati dalla generazione

## Smoke test

```powershell
.\src\FotoCrash.App\bin\Release\net10.0-windows\FotoCrash.exe --smoke-test
```
