TA-Calcolo 1.12.2 aggiorna la lettura delle verifiche nel modulo **Parapetti in acciaio**.

- Finestra iniziale più ampia, fino a **1800 × 1100**, adattata all’area di lavoro disponibile.
- Riepilogo sotto i dati di ciascun profilo con domanda, capacità e **solo C.S.**, in grassetto su sfondo verde chiaro se verificato o rosso chiaro se non verificato o da completare.
- Tabella dei risultati con intestazioni e valori centrati, separatori verticali grigio scuro fra i gruppi di colonne e C.S. in grassetto verde scuro o rosso scuro.
- Menu acciaio **S235, S275, S355, Personalizzato**: fy viene preimpostato rispettivamente a 235, 275 e 355 MPa ed è modificabile soltanto in modalità personalizzata. La scelta è salvata nel progetto; i valori dei progetti precedenti vengono conservati.
- Prospetto con **somma delle luci fra gli assi** e **ingombro complessivo**, includendo metà larghezza del montante a ciascuna estremità. Per esempio: 4,000 m fra gli assi e 4,040 m fuori tutto con montanti larghi 40 mm.
- **Momento resistente MRd** del montante più sollecitato rappresentato con linea verticale gialla e valore in grassetto, sulla stessa scala di MEd. Le nuove quote e il riferimento MRd compaiono anche nella relazione Word.

Restano il calcolo in tempo reale, i profili indipendenti, il progetto guidato dei profili e la relazione unica sul template TA con formule Word modificabili.

Per le sezioni definite mediante sole proprietà manuali, la larghezza geometrica non è deducibile: l’ingombro esterno viene indicato come da definire. Un C.S. numericamente favorevole non riceve il colore verde se restano condizioni di applicabilità da completare. I valori fy preimpostati non sostituiscono il riscontro del prodotto e dello spessore; un valore differente si inserisce con Personalizzato.

Validazione: compilazione della soluzione, suite di calcolo e relazioni, collaudo WPF di selezione acciaio e ricalcolo, abilitazione di fy, conservazione dei file precedenti e dei valori personalizzati, annullamento dei risultati incompleti, anteprime delle quote e dei C.S. e controllo visivo della relazione Word generata.
