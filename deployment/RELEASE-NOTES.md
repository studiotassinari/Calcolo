TA-Calcolo 1.12.3 aggiorna il modulo **Parapetti in acciaio** con profili circolari cavi, importazione del frontespizio e stima dei pesi.

- Profili **SHS** quadrati, **RHS** rettangolari e **CHS** circolari cavi, selezionabili indipendentemente per montante e mancorrente. I CHS sono disponibili anche nel progetto automatico dei profili.
- Stima in tempo reale del peso del mancorrente, del singolo montante, di tutti i montanti, del totale e del peso al metro di parapetto. Il divisore è la somma delle campate fra gli assi. I pesi compaiono **solo nel programma**.
- **Importa da TaGeco**: codice commessa con esempio *C26XXX* e pulsante **Importa**. Compila codice, progetto (luogo e oggetto) e ragione sociale del committente; usa la configurazione GeCa e l’account Windows sulla rete autorizzata. Gestisce codici non trovati, errori di accesso e risposte arrivate dopo una modifica dei campi.
- Indicazione dello spessore più vicina alla sezione e completa di unità, per esempio **t = 4 mm**.
- Quote **Somma campate** e indici **L₁, L₂, …** in pedice. Nella prima figura della relazione è riportata la sola somma delle campate; l’ingombro complessivo rimane disponibile nel programma.
- Formule geometriche e limite locale dei CHS come **equazioni Word modificabili**, senza ripetizioni testuali. Relazione aggiornata con le omissioni richieste e senza il capitolo dei pesi.

La stima considera i soli profili in acciaio, con densità 7.850 kg/m³; il mancorrente ha lunghezza pari all’ingombro fuori tutto e ogni montante ha lunghezza pari all’altezza del parapetto. Piastre, fissaggi, saldature e tamponamenti non sono inclusi. Per sezioni personalizzate senza larghezza, la lunghezza del mancorrente è stimata sulla somma delle campate; con il solo montante non vengono inventati numero degli elementi e pesi complessivi.

Validazione: proprietà CHS confrontate con valori tabellati indipendenti, limiti geometrici, assi e salvataggi; stima dei pesi e progetto dei profili; collaudo WPF di campi, quote e importazione; controlli Word con equazioni native, contenuti condizionali e impaginazione. Importazione TaGeco verificata anche sul servizio reale in sola lettura.
