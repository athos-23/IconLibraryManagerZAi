# Icon Library Manager

Gestore completo di librerie di icone Windows, **portatile**, **in italiano** e **senza dipendenze esterne**.

L'applicazione permette di creare, gestire e aggiornare raccolte personalizzate di icone compatibili
con la finestra di selezione icone di Windows (Proprietà → Personalizza → Cambia icona).
Le librerie vengono generate come veri file `.icl` (librerie di risorse Windows PE con risorse
`RT_ICON` e `RT_GROUP_ICON`), senza usare Resource Hacker né altri strumenti esterni.

## Caratteristiche

- **Librerie multiple**: una libreria principale e quante librerie secondarie vuoi, con creazione,
  rinomina, duplicazione, eliminazione, esportazione (ZIP) e importazione.
- **Importazione** di file `ICO`, `PNG` e `SVG`: singola, multipla, di intere cartelle e tramite
  drag & drop, con rilevamento dei duplicati (hash SHA256) e controllo dei file non validi.
- **Conversione automatica** in ICO multi-risoluzione: 16, 24, 32, 48, 64, 128 e 256 pixel,
  con preservazione di trasparenza e proporzioni. Gli SVG vengono renderizzati in vettoriale.
- **Catalogo** con visualizzazione a griglia, anteprime, ricerca per nome, ordinamento,
  filtri per formato, informazioni dettagliate, anteprime a diverse dimensioni, selezione multipla,
  sostituzione ed eliminazione delle icone.
- **Identificativi stabili**: aggiungere, rimuovere o sostituire un'icona non modifica mai gli
  identificativi delle altre icone; la numerazione interna è indipendente dai nomi originali.
- **Backup automatici** (ZIP con catalogo, file .icl, icone e originali) prima di ogni modifica,
  con ripristino, elenco e numero massimo configurabile.
- **Originali sempre conservati**: l'eliminazione sposta i file nel "Cestino" della libreria.
- **Tema scuro e tema chiaro** commutabili dall'interfaccia.
- **Distribuzione portable**: eseguibile singolo self-contained, nessuna installazione richiesta.

## Requisiti

- Windows 11 (o Windows 10 1809+) x64.
- Nessuna dipendenza: l'eseguibile pubblicato è self-contained e include il runtime .NET.

## Download e avvio

1. Apri la sezione **Actions** del repository su GitHub.
2. Seleziona la workflow **Compilazione** e apri l'ultima esecuzione riuscita.
3. Scarica l'artifact **IconLibraryManager-win-x64**.
4. Estrai `IconLibraryManager.exe` in qualsiasi cartella e avvialo: non serve installare nulla.

## Compilazione da riga di comando (opzionale)

Serve solo per sviluppare: gli utenti finali scaricano direttamente l'artifact di GitHub Actions.

```bash
dotnet restore
dotnet build -c Release
dotnet publish -c Release -o publish
```

Il risultato è `publish/IconLibraryManager.exe`, eseguibile singolo self-contained per Windows x64.

## Struttura dati (modalità portable)

L'applicazione salva i dati nella cartella `Dati` accanto all'eseguibile; se non scrivibile usa
`%LOCALAPPDATA%\IconLibraryManager\Dati`. Il percorso è configurabile tramite il file `config.json`
accanto all'eseguibile (richiede riavvio):

```json
{ "CartellaDati": "D:\\Icone\\Dati" }
```

```
Dati/
├── impostazioni.json
└── Librerie/
    └── <id>_<nome libreria>/
        ├── catalogo.json      # catalogo completo in JSON
        ├── <nome>.icl         # libreria di risorse Windows generata
        ├── Icone/             # ICO multi-risoluzione generati
        ├── Originali/         # file originali importati (mai perduti)
        ├── Backup/            # backup ZIP automatici e manuali
        └── Cestino/           # originali di icone eliminate
```

## Uso tipico

1. **Librerie** → "Nuova libreria": assegna nome e descrizione.
2. **Importazione** → trascina file o cartelle (oppure usa i pulsanti): ogni file viene
   convertito e registrato nel catalogo.
3. **Catalogo** → ricerca, filtri, anteprime; doppio clic su un'icona per i dettagli,
   la rinomina, la sostituzione o l'eliminazione.
4. **Librerie** → "Genera .icl" (avviene comunque automaticamente a ogni modifica).
5. Su Windows: clic destro su una cartella → **Proprietà** → scheda **Personalizza** →
   **Cambia icona** → **Sfoglia** → seleziona il file `.icl` della libreria.

## Note tecniche

- **Motore ICL**: `IconLibraryBuilder` costruisce da zero un file PE a 32 bit con una sezione
  `.rsrc` contenente le risorse `RT_ICON` (singole immagini) e `RT_GROUP_ICON` (gruppi),
  con tabelle delle risorse corrette e identificativi coerenti. Ogni icona del catalogo
  mantiene il proprio ID di gruppo e gli ID delle immagini in modo stabile.
- **Immagini**: `SkiaSharp` per decodifica, ridimensionamento e codifica; `Svg.Skia` per il
  rendering vettoriale degli SVG. Le immagini ICO sono scritte in formato BMP a 32 bit con
  canale alpha (alpha diretta, non premoltiplicata) e maschera AND opaca.
- **Catalogo**: `System.Text.Json`; **backup**: `System.IO.Compression`.
- **Compilazione**: GitHub Actions su runner Windows (`windows-latest`), pubblicazione
  self-contained single-file; su tag `v*` viene creata anche una release automatica.

## Regole del progetto

- Nessuna dipendenza da Resource Hacker o altri strumenti esterni.
- Nessuna installazione richiesta e nessuna modifica a DLL di sistema di Windows.
- Gli originali importati non vengono mai persi.
- Gli identificativi delle icone esistenti non vengono mai modificati.
- Il catalogo è sempre accompagnato da backup prima delle modifiche.
