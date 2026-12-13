# SmartSidebar

Barra laterale per Windows, in C# + WPF su .NET 10.

## Avvio

```powershell
dotnet run --project src\SmartSidebar
```

Controllo del riconoscimento delle cose da fare (codice d'uscita 0 = ok):

```powershell
dotnet run --project src\SmartSidebar -- --selftest
```

## Uso

- Si aggancia al bordo sinistro dello schermo principale: le finestre massimizzate non la coprono.
- `Ctrl+Alt+S` nasconde / mostra la barra. `Ctrl+Alt+J` apre i comandi veloci.
- Tasto destro sulla barra: comandi veloci, aggiorna, personalizza, nascondi, esci.
- Ingranaggio in alto: Personalizza (nome, card da mostrare e ordine, meteo, acqua, cartelle di sviluppo).

## Card

| Card | Cosa fa |
|------|---------|
| Calendario | mese corrente, oggi evidenziato |
| Da fare | testo libero: `! domani alle 15 chiamare Mario ogni lunedì`; promemoria all'orario |
| Meteo | Open-Meteo per la città scelta |
| Acqua | bottiglia del giorno, promemoria ogni N minuti nella fascia scelta |
| Schermo e audio | volume, luminosità (DDC/CI e portatile), luce calda |
| Musica | brano di qualsiasi lettore nei controlli multimediali di Windows |
| Posta | ultime notifiche del nuovo Outlook; tasto destro → Da fare |
| Focus | pomodoro 25 + 5 minuti |
| Il tuo PC | CPU, RAM, disco |
| Rete | velocità download / upload |
| Servizi | porte o named pipe da `services` in config.json |
| Porte in ascolto | dev server locali, clic per aprirli |
| Git radar | repository con modifiche in `projectsRoot` |
| Appunti | note salvate da sole |
| Azioni rapide | da `actions` in config.json (`process`, `folder`, `file`, `url`) |

## Dati

Tutto in `%APPDATA%\SmartSidebar`: `config.json`, `dafare.json`, `oggi.json`, `appunti.txt`, `posta.json`,
errori in `smartsidebar.log`.

## Struttura

- `src/SmartSidebar/Core/` - configurazione, dati, chiamate a Windows
- `src/SmartSidebar/Cards/` - una card per file
- `MainWindow` - barra, scorciatoie, animazione; `SettingsWindow`, `PaletteWindow`, `Toast`
