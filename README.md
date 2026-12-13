# PhotoCrash / FotoCrash

Applicazione Windows (WPF, .NET 10) per fascicoli fotografici Word, verbali e progetti `.fotocrash`.

**Repository / aggiornamenti:** https://github.com/hackerpunk2019/fotocrash-app

## Avvio

```powershell
dotnet run --project src/FotoCrash.App -c Release
```

Oppure esegui `PhotoCrash.exe` dalla cartella di deploy.

## Funzionalità

- Fascicolo **descrittivo** (1/2/4 foto per pagina) e **identificativo** (legenda + verbali)
- Verbali: acquisizione dispositivo, relazione danneggiamento, sequestro
- Progetti salvabili/riapribili (`.fotocrash`)
- Impostazioni operanti, timbro, logo
- Edizione Base + modulo Premium a chiave

## Struttura

- `src/FotoCrash.App/` — codice sorgente
- `Assets/Templates/` — layout fascicolo
- `Assets/Templates/Verbali/` — template verbali (+ `Campioni/`)
- `tools/` — script di manutenzione template

## Cartelle runtime

Dati utente in `%LocalAppData%\PhotoCrash\` (Projects, Data, Output).  
Template e logo bundled accanto all’eseguibile in `Assets\`.

## Smoke / regressione

```powershell
.\src\FotoCrash.App\bin\Release\net10.0-windows\PhotoCrash.exe --smoke-test
```
