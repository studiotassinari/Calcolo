TA-Calcolo 1.12.7 aggiorna il **Cartiglio STA** del convertitore RTF/DOCX.

- Il nuovo campo **Revisione** parte da `00`. Data, revisione e descrizione occupano celle distinte nell’anteprima e nel documento Word. La data mantiene il formato AAAAMMGG.
- **Importa da TaGeco** compila **Redatto da** con le iniziali dell’utente Windows e **Verificato da** e **Approvato da** con quelle del capocommessa indicato in GeCo.
- Se uno dei nomi manca, è ambiguo o la lettura fallisce, tutti e tre i campi riportano `s.t.a.`. Cambiando codice commessa le sigle tornano a `s.t.a.` fino alla nuova importazione.

Le sigle restano modificabili. Controllarle prima di salvare il DOCX.
