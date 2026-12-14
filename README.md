# PhotoCrash

<p align="center">
  <img src="Assets/app-brand.png" alt="PhotoCrash" width="280"/>
</p>

<p align="center">
  <strong>Gestione fascicoli fotografici</strong> per Windows<br/>
  Fascicoli Word · verbali · progetti <code>.fotocrash</code>
</p>

<p align="center">
  <a href="https://github.com/hackerpunk2019/fotocrash-app/releases"><strong>Update fix</strong> · Scarica ultima Release (ZIP/RAR)</a>
  ·
  <a href="CREDITS.md">Crediti</a>
  ·
  <a href="docs/GUIDA-UTENTE.md">Guida utente</a>
  ·
  <a href="LICENSE">Licenza</a>
</p>

---

## Crediti

| | |
|---|---|
| **Sviluppatore** | PhD Curzi F.L |
| **Segnalazioni / bug / richiesta chiave di licenza** | serafin654@proton.me |
| **Licenza** | Edizione Base gratuita + modulo Premium a chiave |
| **Repository** | https://github.com/hackerpunk2019/fotocrash-app |
| **Update fix / download** | https://github.com/hackerpunk2019/fotocrash-app/releases |

Dettaglio completo: [CREDITS.md](CREDITS.md) · testo legale: [LICENSE](LICENSE).

---

## Screenshot

### Home

![Home PhotoCrash](docs/screenshots/01-home.png)

### Impostazioni (crediti e aggiornamenti)

![Impostazioni PhotoCrash](docs/screenshots/02-impostazioni.png)

### Editor fascicolo

![Editor PhotoCrash](docs/screenshots/03-editor.png)

---

## Funzionalità

- Fascicolo **descrittivo** (sinistri): 1/2/4 foto per pagina, didascalie e firme
- Fascicolo **identificativo** (reati): legenda, effigi e **verbali** (Premium)
- Verbali: acquisizione dispositivo, relazione danneggiamento, sequestro
- Progetti salvabili/riapribili (`.fotocrash`)
- Impostazioni: logo/stemma, militari operanti, attivazione chiave
- Generazione documenti **Word** (.docx)

---

## Avvio

### Da Release (consigliato)

1. Apri [Releases](https://github.com/hackerpunk2019/fotocrash-app/releases) (**Update fix**)
2. **Portable (caserme):** scarica `PhotoCrash-win-x64.rar` o `.zip` → estrai → `PhotoCrash.exe`
3. **Installer (opzionale):** `PhotoCrash-Setup-win-x64.exe` (default senza admin)
4. **Builder:** `PhotoCrash-InstallerBuilder.zip` per ricostruire portable + Setup (`.\tools\Publish-Release.ps1`)

### Da sorgente

```powershell
dotnet run --project src/FotoCrash.App -c Release
```

Smoke test:

```powershell
.\src\FotoCrash.App\bin\Release\net10.0-windows\PhotoCrash.exe --smoke-test
```

---

## Documentazione

| Documento | Contenuto |
|-----------|-----------|
| [docs/GUIDA-UTENTE.md](docs/GUIDA-UTENTE.md) | Installazione, Home, Editor, Impostazioni, verbali |
| [CREDITS.md](CREDITS.md) | Autore, supporto, licenza |
| [LICENSE](LICENSE) | Termini freeware |

---

## Struttura repository

```
Assets/Templates/          layout fascicolo
Assets/Templates/Verbali/  template verbali (+ Campioni/)
docs/screenshots/          screenshot UI
docs/GUIDA-UTENTE.md       guida
src/FotoCrash.App/         codice WPF (.NET 10)
tools/                     script manutenzione template
CREDITS.md                 crediti
LICENSE                    licenza
README.md                  questo file
```

Dati runtime utente: `%LocalAppData%\PhotoCrash\` (Projects, Data, Output).

---

## Stack

- WPF · .NET 10
- CommunityToolkit.Mvvm
- DocumentFormat.OpenXml (generazione .docx)

---

## Contatti

**PhD Curzi F.L** — serafin654@proton.me  
Aggiornamenti: https://github.com/hackerpunk2019/fotocrash-app/releases
