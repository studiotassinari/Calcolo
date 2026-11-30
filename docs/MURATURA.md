# Muratura e cerchiatura

Modulo di TA-Calcolo, WPF .NET 10, MVVM con classi separate, richiamabile dalla finestra principale. Porting del sito `http://192.168.5.124:8080/`, acquisito il 7 novembre 2026. La copia dei file pubblicati è in `archive/muratura-web-2026-11-07`. Non richiede il server o una connessione per calcolare.

## Uso

- Pagina unica con riepilogo fisso e sezioni Prima/Dopo: da 1 a 10 maschi, geometria in cm, compressione N in kN oppure q in kN/m. La casella Altezza tutta uguale mantiene gli altri maschi collegati al primo; disattivandola le altezze diventano indipendenti. Le impostazioni vengono salvate nel progetto.
- Materiale per maschio oppure applicazione a tutti: scegliere catalogo e livello: i parametri si aggiornano automaticamente. Per sostituire il materiale in tutti i maschi usare Applica materiale a tutti. I campi numerici restano modificabili; modifiche ai valori tabellari producono un materiale personalizzato. Cambiare il solo campo LC mantiene i parametri inseriti e modifica FC; per ricaricare minimi/medie tabellari scegliere tipologia e livello.
- Resistenze fm/τ prima di FC in N/cm²; E/G in MPa non fessurati; peso specifico in daN/m³. Per pietra tenera il peso va inserito esplicitamente. LC1: minimi resistenti, FC 1,35; LC2: medie, FC 1,20. LC3 è disponibile per dati valutati dal professionista; non deriva una caratterizzazione sperimentale dal catalogo.
- Sette coefficienti nell'ordine indicato. Tutti influenzano le resistenze; ricorsi e connessione trasversale non moltiplicano E/G. Fessurazione dimezza E/G una sola volta.
- Cerchiatura: spuntare Includi il contributo; impostare colonne, profili per colonna, altezza, acciaio e portale. Progetta esamina HEA, HEB, IPE e propone la prima taglia con ΔK entro ±15% e V finale strettamente maggiore del prima. Una proposta vuota significa nessuna soluzione.
- Calcola dettagli popola la tabella Risultati. Il riepilogo in alto si aggiorna durante la modifica. Modificare i dati annulla risultati e proposte precedenti. Relazione Word e Relazione PDF generano documenti A4 con margini di 15 mm, schede dei maschi affiancate, confronti e cerchiatura. Il Word è modificabile; il PDF è prodotto direttamente.
- Apri legge i JSON del sito (versione 1/2); Salva produce versione 2 compatibile con il sito. Le impostazioni delle altezze uguali vengono conservate. L'altezza efficace è sempre quella geometrica; dopo l'importazione viene ricordato di verificare eventuali altezze efficaci del progetto originale.

## Moduli interoperabili

- `STA.Materiali`: catalogo di otto murature e fattori di confidenza, senza dipendenze da interfaccia o calcolo.
- `STA.Profilati.Core`: catalogo separato di 66 profili OPPO, versione `oppo-2026-11-06`, con fonti e unità. Dati indicativi della copia originale, non aggiornati automaticamente.
- `STA.Muratura.Core`: contratti, importazione/migrazione JSON, calcolo maschi, totali, telaio e ricerca profili. Libreria .NET 10 portabile, senza WPF.
- Desktop: View, ViewModel, servizio di relazione e classi di modifica separate. Il code-behind contiene soltanto l'inizializzazione della finestra.

## Campo del confronto

Si riproducono le formule del sito/foglio: somma dei soli Vt per fessurazione diagonale, rigidezza K, interpolazione du del foglio e telaio delle sole colonne sull'asse forte. Non è una verifica strutturale completa: esclusi scorrimento, pressoflessione, traverso, nodi, ancoraggi, instabilità, interazione N-M, taglio e classe della sezione. Il portale aperto cambia K, non V, come nell'originale. W* conserva l'ipotesi di due colonne. Non si aggiungono automaticamente peso proprio o combinazioni di carico.

La parità numerica verifica la fedeltà al codice acquisito, non certifica le formule. `STA.Muratura.Tests` controlla 164 casi generati dai motori JavaScript originali, tutte le tipologie e tutti i profili nei due portali, ricerca, importazione legacy e dati non validi. `STA.Desktop.Smoke` verifica modifica, salvataggio/apertura, materiali, relazione e visualizzazione. Rigenerazione riferimenti: `node tools/generate-masonry-reference.cjs`.

La struttura delle classi è descritta in [Componenti MVVM](MVVM-CERCHIATURE.md): Model, ViewModel e View distinti per materiali, maschi, profili e cerchiature.

Dettagli di contenuto e impaginazione: [Relazioni Word e PDF](RELAZIONI.md).

## Più cerchiature (1.3.2)

Nel pannello Cerchiature, il pulsante **Aggiungi cerchiatura** crea un nuovo telaio attivo con parametri indipendenti. Selezionare la cerchiatura dall’elenco per modificare profilo, altezza, colonne, acciaio e schema; **Rimuovi cerchiatura selezionata** elimina il telaio scelto, mantenendone almeno uno. La spunta di inclusione permette di escludere un telaio senza cancellarlo.

La ricerca del profilo si applica al telaio selezionato, mantenendo fissi i profili degli altri telai attivi. Ogni candidato è valutato sul confronto complessivo: K finale = K muratura dopo + somma K telai; V finale = V muratura dopo + somma Veff telai. Veff è mobilitato per ogni telaio allo stesso du disponibile della muratura dopo. Non è una ricerca simultanea di combinazioni di profili. Modificando un telaio si invalidano tutte le proposte.

Il formato JSON 3 conserva tutte le cerchiature ed è incompatibile con le versioni precedenti; i vecchi progetti con un solo telaio si aprono normalmente. Le relazioni riportano ogni telaio numerato e il confronto complessivo. Il modello rimane quello semplificato delle colonne, senza verifiche di traversi, collegamenti e ancoraggi.

## Profili affiancati (1.10.2)

La spunta **Profili affiancati**, accanto a **Profili per colonna**, usa lo stesso numero n già impostato (da 1 a 20). I profili uguali sono disposti a contatto lungo la loro altezza h, come una fila di H con anime orizzontali nell'anteprima. Si assume piena collaborazione: i collegamenti necessari devono essere verificati separatamente. Senza spunta rimane la somma delle proprietà dei profili indipendenti e i risultati precedenti restano invariati.

Per n > 1: i centri distano dᵢ = [i − (n−1)/2]·h/10 dal baricentro composto, in cm. L'inerzia è Jcol = n·Jx + A·(h/10)²·n·(n²−1)/12 [cm⁴]. Il modulo resistente è Wcol = Jcol/c [cm³], con c = n·h/20 [cm], distanza alla fibra estrema. A è in cm², h in mm. Rigidezza e resistenza usano rispettivamente Jcol e Wcol, senza moltiplicare nuovamente per n. Per n = 1 si conservano Jx e Wx tabellati, compresi gli arrotondamenti originali.

L'anteprima a destra mostra soltanto la sezione; su schermi stretti passa sotto i campi. La muratura disegnata ha spessore b + 10 mm: 5 mm in più per ciascun lato dell'ala. Questo accorgimento grafico non modifica lo spessore dei maschi nel progetto. Senza affiancamento si mostra la sezione singola, indicando il numero degli elementi indipendenti.

Ricerca automatica, Excel e relazioni Word/PDF utilizzano le medesime proprietà composte. I progetti con l'opzione attiva vengono salvati nel formato JSON 4, leggibile dalla 1.10.2; quelli senza opzione mantengono i formati 2/3. I vecchi progetti si aprono con la spunta disattivata.

Area e dimensioni per il trasporto e il disegno provengono dalle tabelle [OPPO HEA](https://www.oppo.it/tabelle/profilati_hea.htm), [HEB](https://www.oppo.it/tabelle/profilati_heb.htm) e [IPE](https://www.oppo.it/tabelle/profilati_ipe.htm), acquisite il 30/11/2026; Jx e Wx sono stati confrontati con la copia originale e mantenuti invariati. Sono dati indicativi del catalogo. I test verificano anche due HEB 160 (J = 11928 cm⁴, W = 745,5 cm³) e tre HEB 160 (J = 35252 cm⁴, W = 1468,8333 cm³), oltre a tutti i 66 profili e alla persistenza dei progetti.
