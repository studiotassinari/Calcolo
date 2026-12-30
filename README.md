# Calcolo · utility TA

Librerie C# .NET 10 riutilizzabili per calcolo strutturale, con applicazione WPF e interfaccia a riga di comando. Il modulo plinti importa reazioni da CSV, JSON o API MIDAS GEN NX e usa un solo motore di calcolo.

## Installazione Windows

Scaricare il setup dalla [release più recente](https://github.com/studiotassinari/Calcolo/releases/latest). Include il runtime .NET e aggiorna automaticamente i file tramite GitHub, con backup e ripristino, prima di aprire i progetti. [Istruzioni](deployment/INSTALLAZIONE.md).

## Avvio per sviluppatori

La versione **1.12.8** aggiunge alla **Pressoflessione murature** la [definizione assistita dei carichi](docs/MURATURE-CARICHI.md): planimetria dell'area di influenza, L₁/L₂ indipendenti o uguali, combinazioni SLU/SLE e tutti i coefficienti modificabili. **USA NEL CALCOLO** applica la risultante selezionata a N₁ o al solaio scelto.

La versione **1.12.7** aggiorna il [convertitore RTF/DOCX](docs/CONVERTITORE-TABELLE.md) con la revisione separata dalla data e le sigle automatiche nel cartiglio STA.

La versione **1.12.6** introduce **Pressoflessione murature** per la verifica fuori piano in testa, mezzeria e base. Il modulo richiede Microsoft Edge WebView2 Runtime e permette di salvare i progetti in JSON e stampare i risultati in PDF.

La versione **1.12.4** introduce nel modulo [Parapetti](docs/PARAPETTI.md) il modulo plastico, la classificazione della sezione, i sagomari commerciali CHS, SHS e RHS con C.S. e il salvataggio nella cartella di lavoro della commessa.

La versione **1.12.3** aggiunge profili cavi CHS e denominazioni SHS/RHS/CHS, stima dei pesi nel programma, importazione del frontespizio da TaGeco e relazione Word aggiornata con formule native e quote delle campate.

La versione **1.12.2** aggiunge quote complessive e MRd nel disegno, riepiloghi con C.S. colorati, selezione S235/S275/S355/Personalizzato e risultati centrati con separatori.

La versione **1.12.1** ha aggiornato i parapetti con calcolo in tempo reale, piatti pieni, valori iniziali 40×40×4 e piatto 40×10, progetto assistito dei profili, raggi automatici, carico distribuito e anteprima del montante critico. La verifica della deformazione disattivata viene completamente omessa dalla relazione.

La versione **1.12.0** aggiunge **Parapetti in acciaio**: profili indipendenti per montanti e mancorrente, carico selezionabile, trave continua da 2 a 20 appoggi, deformazione facoltativa e relazione Word unica sul template TA con figure e formule native. [Guida](docs/PARAPETTI.md).

La versione **1.11.0** aggiunge **Convertitore tabelle per RTF/DOCX**, utility per allegati alle relazioni di calcolo: tabelle in testo Courier New 5,5, copertina, sommario Word aggiornato, rimozione facoltativa delle figure e piè di pagina uniforme. Una sola schermata per origine, destinazione e opzioni. Il motore è incluso nel setup e lavora senza aprire Word. [Guida](docs/CONVERTITORE-TABELLE.md).

Prerequisiti: SDK .NET 10; Windows per WPF. Node.js 24 serve ai test del prototipo e ai controlli di architettura.

```powershell
dotnet build Calcolo.sln -c Release
dotnet run --project apps/STA.Calcolo.Desktop
dotnet run --project apps/STA.Calcolo.Cli -- plinti examples/plinti-example.json risultati.json
dotnet run --project apps/STA.Calcolo.Cli -- modulo examples/sezione.json sezione-risultati.json
```

Dalla finestra principale scegli un modulo. Materiali, carichi, sezioni e trefolature hanno parametri, calcolo, salvataggio e riapertura; sezioni, trefolature e sisma hanno grafici WPF. Il progetto travi importa i documenti salvati dagli editor di sezioni e trefolature. I plinti storici comprendono basi superficiali e pali rettangolari/triangolari, per singolo nodo o più nodi. Gli **spettri sismici** (dalla 1.8.0) hanno una finestra dedicata con scelta geografica e ricerca per indirizzo, accelerazioni in g e in m/s², cursore sul grafico e restituzione dei valori ad altri moduli come il muro di sostegno ([guida](docs/CLIMA-SISMA-FORMULE.md)).

Nel modulo **Plinti · reazioni e MIDAS**: **Carica esempio**, modifica i parametri, importa le reazioni oppure leggile da MIDAS, quindi **Calcola**. L'esempio contiene dati sintetici, inclusi resistenza e attrito del terreno. Le reazioni importate devono essere in kN e kN·m, con Z globale verso l'alto. I parametri hanno unità esplicite. Salva progetto e risultati in JSON per riutilizzarli da altri programmi.

## Struttura

| Cartella | Contenuto |
| --- | --- |
| `src` | 20 librerie portabili: contratti, materiali, geometria, sezioni, neve, vento, sisma, trefolatura, travi, plinti, I/O, MIDAS e base carichi |
| `apps` | App WPF, CLI e aggiornatore indipendente |
| `tests` | Test C# senza pacchetti esterni e smoke WPF |
| `examples` | Contratto JSON e reazioni CSV dimostrative |
| `legacy` | Tutti i 28 progetti storici, con riferimenti aggiornati alle librerie estratte |
| `archive/midas-plinti-web` | Prototipo recuperato dalla precedente chat, conservato per tracciabilità e confronto |
| `tools` | Controllo dipendenze e confronto numerico C#/JavaScript |

La soluzione principale compila solo i moduli attivi e i due host. `legacy/Calcolo.Legacy.sln` conserva la vecchia soluzione: alcune interfacce storiche richiedono COM, RibbonControlsLibrary, FsTaskButton o dipendenze Prism e non fanno parte della build principale. Le finestre attive sono nuove viste WPF/MVVM: nessun calcolo nel code-behind. La corrispondenza con le interfacce precedenti e i limiti di compatibilità sono in [Migrazione WPF](docs/WPF-MIGRATION.md).

## Verifiche

```powershell
node tools/verify-architecture.mjs
dotnet build Calcolo.sln -c Release
dotnet tests/STA.Calcolo.Tests/bin/Release/net10.0/STA.Calcolo.Tests.dll
node --test archive/midas-plinti-web/tests/api.test.js archive/midas-plinti-web/tests/engine.test.js
node tools/verify-reference.mjs
dotnet tests/STA.Desktop.Smoke/bin/Release/net10.0-windows/STA.Desktop.Smoke.dll
```

GitHub Actions esegue build e test su Windows, testa le librerie su Linux e produce un pacchetto desktop. Per il pacchetto framework-dependent è necessario il runtime .NET Desktop 10 sul PC destinatario.

Il calcolo dei plinti mantiene l'ambito del prototipo: controlli parziali di equilibrio, pressioni, scorrimento, flessione, taglio e punzonamento preliminare. Non costituisce una verifica normativa completa. Il collegamento MIDAS ha test simulati; il collaudo su GEN NX reale è ancora da eseguire. Le formule dei moduli storici non sono state aggiornate né certificate rispetto alla normativa corrente.

Vedi [architettura](docs/ARCHITECTURE.md), [recupero e migrazione](docs/MIGRATION.md), [inventario progetti](docs/PROJECTS.md) e [contratto dati](docs/DATA-CONTRACT.md).

Il modulo **Muratura e cerchiatura** (versione 1.1.0) aggiunge confronto prima/dopo, materiali condivisi, catalogo profili separato e ricerca preliminare. [Guida](docs/MURATURA.md). Verificato su 164 casi rispetto al codice web originale.

Dalla versione **1.2.0** l’applicazione si chiama **TA-Calcolo** e usa logo, icona, caratteri e colori Tassinari Associati. Il modulo cerchiature riprende la pagina originale con maschi affiancati e riepilogo fisso.

La versione **1.3.0** aggiunge relazioni Word/PDF A4 con margini e risultati raggruppati per stato e maschio. [Guida alle relazioni](docs/RELAZIONI.md).

## Taglio · sezioni in c.a.

Il modulo TaglioClsRect è integrato nella schermata iniziale: travi e pareti, quote H/b editabili direttamente sulla sezione vettoriale, input .tgl e JSON, risultati e relazione Word con grafica TA. Motore portabile separato dalla UI MVVM. [Guida, compatibilità e limiti delle formule migrate](docs/TAGLIO-CLS.md).

Il modulo **Muro di sostegno** (introdotto nella 1.5.1, motore rivisto NTC 2018 dalla 1.6.0, relazione di calcolo dalla 1.7.0) verifica ribaltamento e scorrimento, si modifica anche trascinando i grip del disegno e legge i progetti `.mdst` originali. [Guida e limiti del motore](docs/MURO-SOSTEGNO.md).

Il modulo **Vento sulle costruzioni** (introdotto nella **1.9.0**) calcola coefficienti aerodinamici e pressioni su edifici, coperture e tettoie secondo la Circolare 2019 § C3.3.8, con disegno quotato e ricalcolo a ogni modifica; dalla **1.10.0** figura dei risultati, valutazioni, salvataggio dei dati e capitolo Word sul modello aziendale. [Guida](docs/VENTO-COSTRUZIONE.md).
