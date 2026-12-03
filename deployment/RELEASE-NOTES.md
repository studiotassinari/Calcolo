TA-Calcolo 1.11.0 aggiunge **Convertitore tabelle per RTF/DOCX**, utility per allegati alle relazioni di calcolo.

- Nuova scheda nella home e schermata unica: file originale in alto, destinazione DOCX subito sotto, inizialmente nella stessa cartella.
- Tabelle trasformate in testo allineato con separatore `|`, Courier New 6, senza bordi o riempimenti. Controllo della conservazione del testo delle celle.
- Copertina attiva per impostazione iniziale, con titolo richiesto, sottotitolo modificabile e anteprima. I documenti normalmente iniziano dal capitolo 1. Eventuali copertine esistenti possono essere conservate o sostituite.
- Sommario Word dopo la copertina: livelli selezionabili, aggiornamento dei numeri di pagina durante la conversione e rigenerazione del sommario esistente senza duplicati.
- Rimozione delle figure e descrizioni attiva inizialmente, comprese le etichette note rimaste senza figura. Conservazione dei titoli tecnici come “Geometria delle campate”.
- Piè di pagina con tre caselle editabili e anteprima; campi pagina, totale pagine e nome file; stesso contenuto su pagine pari, dispari e prima pagina.
- Titoli di livello 1 su nuova pagina. Avanzamento, annullamento, conferma di sostituzione del risultato e protezione dell'originale.

## Motore incluso

Il setup e il pacchetto di aggiornamento contengono il motore LibreOffice privato: Microsoft Word non viene avviato e non servono download durante la conversione. Alla prima lettura viene preparata una cache locale di circa 1,5 GB. Il motore usa un profilo separato e disabilita macro e aggiornamento di collegamenti esterni. Il pacchetto resta compatibile con l'aggiornatore delle versioni precedenti.

## Verifiche

Test della struttura OOXML, conservazione delle celle, didascalie residue, stili di livello 1, copertine esistenti e sommari annidati. Collaudo WPF di opzioni, anteprime, percorsi e annullamento. Conversioni reali RTF e DOCX, mantenimento/rimozione delle figure e conversione ripetuta senza pagine vuote aggiunte. Verifiche degli altri moduli e del setup eseguite dal processo di release.

Il sommario rimane aggiornabile in Word dopo successive modifiche. Documenti con oggetti ancorati o impaginazioni particolari possono presentare differenze di resa tra LibreOffice e Word: controllare il risultato finale. Descrizioni libere senza stile Didascalia/Caption e senza etichetta riconoscibile possono richiedere revisione manuale.
