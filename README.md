# SmartSidebar

Barra laterale per Windows, in C# + WPF su .NET 10. Open source con [licenza MIT](LICENSE) ·
[Firma e privacy](CODE_SIGNING_POLICY.md)

Da un'idea di [@agostinocolamussi](https://github.com/agostinocolamussi).

## Avvio

```powershell
dotnet run --project src\SmartSidebar
```

Test (non toccano i dati veri):

```powershell
dotnet test
```

## Installazione

Il modo più semplice: scarica `SmartSidebar-Setup.exe` dall'ultima
[release](https://github.com/Vito-Dem/SmartSidebar/releases/latest) e aprilo. Installa solo per il tuo utente, senza
permessi di amministratore, mette il collegamento nel menu Start e si disinstalla da Impostazioni di Windows > App (i dati in
`%APPDATA%\SmartSidebar` restano). Serve il runtime desktop di .NET 10: se manca, l'installer apre la pagina per scaricarlo.

L'installer non ha ancora una firma digitale, quindi Windows può mostrare «PC protetto da Windows»: clicca «Ulteriori
informazioni» e poi «Esegui comunque». Se è attivo Controllo intelligente delle app, Windows può bloccarlo del tutto. Per
controllare che il file sia quello della release, confronta la sua impronta con quella scritta accanto al file nella pagina
della release:

```powershell
Get-FileHash .\SmartSidebar-Setup.exe -Algorithm SHA256
```

Dal codice sorgente:

```powershell
powershell -ExecutionPolicy Bypass -File installa.ps1
```

Compila e copia tutto in `%LOCALAPPDATA%\Programs\SmartSidebar`, con un collegamento nel menu Start. Serve il runtime
desktop di .NET 10. Rilancialo per aggiornare. L'avvio con Windows si attiva da Impostazioni > Generale.

### Aggiornamenti

Ogni 6 ore la barra guarda le [release su GitHub](https://github.com/Vito-Dem/SmartSidebar/releases): se ce n'è una più
nuova compare un pallino verde in alto. Cliccandolo arriva un avviso con «Aggiorna»: la barra scarica
`SmartSidebar-win-x64.zip`, ne controlla l'impronta SHA-256 pubblicata da GitHub, si chiude, copia i file nuovi e riparte.
Senza quel clic non si installa niente; il controllo si spegne da Impostazioni > Generale, dove «Cerca aggiornamenti»
controlla subito. Avviata con `dotnet run` non si
aggiorna.

Per pubblicare una versione: alza `<Version>` in `src/SmartSidebar/SmartSidebar.csproj` e manda il tag corrispondente.
GitHub Actions (`.github/workflows/release.yml`) esegue i test, compila e crea la release con l'installer
(`installer/SmartSidebar.iss`, Inno Setup) e lo zip. Avviato a mano da Actions compila e basta, senza pubblicare.

```powershell
git tag v0.4.0
```

```powershell
git push origin v0.4.0
```

## Uso

- Si aggancia a un bordo dello schermo e le finestre massimizzate non la coprono. Di partenza sta a sinistra sullo schermo
  principale; da Impostazioni > Generale si sceglie il bordo (sinistro o destro) e, con più schermi, su quale. Se quello
  scelto viene scollegato torna sul principale.
- `Ctrl+Alt+S` nasconde / mostra la barra. `Ctrl+Alt+J` apre i comandi veloci. Si cambiano da Impostazioni > Generale.
- Tasto destro sulla barra: comandi veloci, aggiorna, impostazioni, nascondi, esci.
- Ingranaggio in alto: Impostazioni, una voce per ogni funzione (cosa mostra, dove sta nella barra, le sue opzioni).
  Passando col mouse su una card compare un ingranaggio che apre direttamente le sue. «Feedback», in basso, apre la
  [pagina delle segnalazioni](https://github.com/Vito-Dem/SmartSidebar/issues) su GitHub.
- Con un video o un gioco a schermo intero la barra si fa da parte.
- Gli avvisi spariscono da soli dopo 6 secondi, ma non mentre ci stai sopra col mouse. La durata si cambia da
  Impostazioni > Generale (0 = restano finché non li chiudi).

## Card

| Card | Cosa fa |
|------|---------|
| Calendario | mese intero o solo la settimana in corso, oggi evidenziato |
| Da fare | testo libero: `! domani alle 15 chiamare Mario ogni lunedì`, `venerdì riunione`, `il 20 dicembre dentista`; promemoria all'orario |
| Meteo | Open-Meteo per la città scelta |
| Acqua | bottiglia del giorno, promemoria ogni N minuti nella fascia scelta |
| Schermo e audio | volume, luminosità (DDC/CI e portatile), luce calda |
| Musica | brano di qualsiasi lettore nei controlli multimediali di Windows |
| Posta | ultime mail di quanti account IMAP vuoi, in sola lettura; tasto destro → Da fare |
| Claude | sessioni di Claude Code aperte su questo PC; avviso quando Claude ti aspetta o ha finito, clic per aprirle |
| Focus | timer di lavoro e pausa (25 + 5 minuti, modificabili) |
| Il tuo PC | CPU, RAM, disco |
| Rete | velocità download / upload |
| Servizi | porte o named pipe scelte nelle impostazioni |
| Porte in ascolto | dev server locali, clic per aprirli |
| Git radar | repository con modifiche nella cartella dei progetti; clic per aprirli in VS Code o nel tuo client Git (Fork, GitKraken, Sublime Merge, SourceTree, TortoiseGit, Git Extensions o un altro), tasto destro per scegliere |
| Appunti | note salvate da sole |
| Azioni rapide | programmi, cartelle, file e siti scelti nelle impostazioni |

### Solo quando servono

Queste card compaiono da sole quando hanno qualcosa da dire e poi spariscono; gli avvisi arrivano comunque. Per averne una
sempre a schermo: le sue impostazioni > Quando mostrarla. Per vederle tutte un momento: tasto destro sulla barra > Mostra
tutte le card. Le regole stanno in `Core/Smart.cs`.

| Card | Compare se |
|------|------------|
| Claude | lavora, ti aspetta o ha finito da meno di un'ora (la durata si cambia nelle sue impostazioni, da 0 a 1440 minuti) |
| Posta | c'è posta da leggere o un account non si collega |
| Musica | suona qualcosa, o è in pausa da meno di 10 minuti |
| Acqua | siamo nella fascia dei promemoria e la bottiglia non è finita |
| Il tuo PC | processore oltre l'85%, memoria oltre il 90% o disco quasi pieno |
| Git radar, Porte in ascolto | c'è qualcosa da elencare |
| Meteo | la città è scelta e c'è la connessione |
| Focus | il timer va (di partenza però resta sempre a schermo) |

## Posta

Impostazioni > Posta > Aggiungi un account: indirizzo e password; il server si riconosce da solo per Gmail, Libero, Virgilio,
Tiscali, Aruba, Yahoo e iCloud, negli altri casi si scrive a mano. «Prova il collegamento» dice subito se funziona.

- Gmail, Yahoo e iCloud vogliono una **password per le app**, non quella dell'account.
- Outlook, Hotmail e Microsoft 365 non funzionano: Microsoft non accetta più l'accesso IMAP con password.
- Connessione sempre cifrata (TLS o STARTTLS). La password in `config.json` è cifrata da Windows (DPAPI): copiata su un altro
  PC non si legge e va riscritta. Le mail restano in memoria, non vengono salvate su disco.
- Se un server rifiuta la password, la barra smette di provarci finché non salvi le impostazioni.

## Claude

La card legge, senza modificarli, i file che Claude Code tiene in `~/.claude/sessions` (uno per sessione, con lo stato) e
quelli in cui l'app desktop segna le domande rimaste senza risposta (`%LOCALAPPDATA%\Claude-Data`, il pallino arancione nel suo
elenco): compaiono anche se la sessione è chiusa, per una settimana. Non serve collegare niente. Sono formati interni: se un aggiornamento lo cambia, la card resta vuota e va adeguata
(`Core/Claude.cs`). Finché Claude aspetta una risposta o un permesso la card si anima, al massimo per un'ora (si spegne dalle sue
impostazioni). Non vede le chat normali né le sessioni nel cloud.

## Dati

Tutto in `%APPDATA%\SmartSidebar`: `config.json`, `dafare.json`, `oggi.json`, `appunti.txt`; errori in
`smartsidebar.log`. Accanto a ogni file c'è la versione precedente (`.bak`), usata se quello principale si rovina.
La variabile d'ambiente `SMARTSIDEBAR_DATA` sposta tutto in un'altra cartella (comoda per le prove).

## Struttura

- `src/SmartSidebar/Core/` - configurazione, dati, chiamate a Windows
- `src/SmartSidebar/Cards/` - una card per file
- `src/SmartSidebar/Settings/` - la finestra delle impostazioni e le sue pagine
- `MainWindow` - barra, scorciatoie, animazione; `PaletteWindow`, `Toast`
- `tests/` - test automatici

## Licenza e firma

[MIT](LICENSE). Le release non sono ancora firmate: come vengono compilate, come controllarle e quali connessioni fa il
programma sono in [Firma e privacy](CODE_SIGNING_POLICY.md) (in inglese).
