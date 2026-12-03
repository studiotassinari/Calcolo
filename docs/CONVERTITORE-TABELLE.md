# Convertitore tabelle per RTF/DOCX

Utility per allegati alle relazioni di calcolo, disponibile dalla home di TA-Calcolo.

1. Selezionare il file originale RTF, DOCX o DOC nella prima riga.
2. Controllare subito sotto il percorso del risultato: viene proposto un DOCX nella stessa cartella, con suffisso `- convertito`.
3. La copertina è attiva inizialmente: compilare il titolo dell'opera e modificare il sottotitolo. L'anteprima mostra il testo centrato nella prima pagina. I documenti normalmente iniziano dal capitolo 1. Se è riconosciuta una copertina esistente, viene proposta la conservazione; togliere la spunta dedicata per sostituirla.
4. Il sommario è attivo inizialmente, dopo la copertina e prima del primo capitolo, con livelli 1–3 modificabili. Un sommario Word esistente viene sostituito quando si sceglie di rigenerarlo. Numeri di pagina e campi sono aggiornati durante la conversione. Dopo successive modifiche in Word, aggiornare il sommario normalmente.
5. La rimozione delle figure è attiva inizialmente. Comprende immagini, separatori grafici e descrizioni con stile Didascalia/Caption o le righe esatte `Geometria`, `Sezioni lorde` e i diagrammi di verifica SLU flessione/taglio e SLE quasi permanente freccia. Vengono eliminate anche le descrizioni note rimaste senza figura. Titoli tecnici come `Geometria delle campate` e contenuto delle celle sono conservati. Descrizioni libere senza stile e senza un'etichetta riconoscibile vanno controllate nel risultato.
6. Modificare le tre caselle del piè di pagina. Sono disponibili `{pagina}`, `{pagine}` e `{file}`; l'anteprima usa numeri di esempio. Lo stesso piè di pagina è applicato a pagine pari, dispari e prima pagina. Le caselle possono rimanere vuote.
7. Premere **Converti e salva DOCX**. Il risultato riporta il numero di tabelle, figure e descrizioni elaborate. Si può annullare l'operazione.

Le tabelle diventano paragrafi di testo Courier New 5,5, senza bordi o riempimenti, con separatore `|`. Una riga di trattini precede l'intestazione, una la segue e una chiude la tabella. Se l'intestazione occupa più righe, il separatore segue l'intero blocco; se non è contrassegnata, si usa la prima riga della tabella. Le colonne sono allineate tramite spazi a larghezza fissa, disattivando le opzioni del documento che li comprimono. I testi lunghi vanno a capo mantenendo la larghezza della colonna. Celle unite e tabelle annidate sono appiattite; il contenuto viene mantenuto. Il testo esterno alle tabelle conserva la propria formattazione. I paragrafi già riconosciuti di livello 1 iniziano su una pagina nuova, senza righe vuote artificiali.

L'originale non viene modificato. Se la destinazione esiste, viene richiesta conferma; non può coincidere con l'originale. Se l'originale cambia dopo la lettura, premere **Rileggi**.

## Motore locale

Microsoft Word non viene avviato. Il setup e l'aggiornamento includono un runtime privato LibreOffice 26.8.3, con relativo Python, licenze e avvisi originali. Alla prima lettura viene verificato e decompresso nella cache dell'utente; occorre circa 1,5 GB di spazio per questa copia. I documenti vengono trattati localmente, anche senza Internet. Macro e aggiornamento di collegamenti esterni sono disabilitati. Il profilo di elaborazione è temporaneo e separato dalle sessioni interattive di Office.

LibreOffice può impaginare alcuni elementi diversamente da Microsoft Word. Controllare il DOCX definitivo soprattutto per documenti con sezioni, oggetti ancorati o formattazioni insolite. Il sommario rimane un campo nativo Word aggiornabile.

## Sviluppo e verifica

Viste e ViewModel WPF sono separati dai servizi di dialogo e processo. Gli script in `tools/document-converter` contengono il motore documentale, privo di dipendenze dalla UI. `deployment/Build-DocumentEngine.py` scarica il pacchetto ufficiale con SHA-256 fissato, ne estrae i file senza installarlo e crea il runtime compresso. I binari di terzi non sono conservati nel repository.

Test della struttura: `python -m unittest discover -s tests/document-converter -v`. Il collaudo WPF verifica opzioni, anteprime, annullamento e salvataggio tramite servizi simulati. Per eseguire il motore da una build di sviluppo si può impostare `STA_DOCUMENT_ENGINE` sulla cartella LibreOffice privata contenente `program/python.exe` e `program/soffice.exe`.
