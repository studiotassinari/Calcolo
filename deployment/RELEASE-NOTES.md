TA-Calcolo 1.12.1 aggiorna il modulo **Parapetti in acciaio**.

- Carico Hk rappresentato come carico lineare distribuito, con frecce uniformi e vista in pianta che chiarisce la direzione orizzontale.
- Anteprima del montante più sollecitato: posizione evidenziata, altezza, forza in sommità in kN e diagramma del momento in kNm, anche nella relazione.
- Risultati con altezza di ciascun montante e forza in testa caratteristica Fk e di progetto FEd, anche nella relazione.
- Calcolo in tempo reale dopo ogni modifica; risultati e stampa vengono disabilitati durante l'inserimento di dati non validi.
- Aggiunta la sezione **piatto rettangolare pieno**. Valori iniziali: montante **40×40×4** e mancorrente **piatto 40×10 in piano**, con sezione e asse di flessione modificabili.
- **Progetta profilo** per entrambi i componenti: fino a sei alternative verificate, ordinate per massa, ricerca in tutte le famiglie o nella sola famiglia scelta e applicazione esplicita della riga selezionata. Se la ricerca trova meno di tre alternative, lo dichiara senza mostrare profili non verificati.
- Raggio degli scatolari automatico secondo EN 10219-2:2019 A.3, senza campo modificabile. Anche i vecchi progetti vengono ricalcolati col raggio nominale.
- Quando la verifica della deformazione è disattivata, la relazione non la cita e non ne mostra formule, righe o risultati.

Restano la relazione Word unica sul template TA, le formule native modificabili, la scelta degli appoggi e delle campate e il salvataggio JSON.

Le proposte verificano il componente selezionato entro le ipotesi del modulo, non il parapetto completo. Per H, proprietà manuali e piatti sull'asse forte occorre dichiarare un ritegno efficace; ancoraggi, connessioni e stabilità globale restano verifiche separate. Le dimensioni iniziali non implicano un esito favorevole; la disponibilità commerciale delle alternative nominali va riscontrata.

Validazione: proprietà dei piatti e raggi automatici, alternative ricontrollate dopo l'applicazione con e senza deformazione, calcolo in tempo reale, invalidazione delle proposte, disegni del carico e del montante critico, assenza completa della verifica disattivata nel DOCX e controlli del template.
