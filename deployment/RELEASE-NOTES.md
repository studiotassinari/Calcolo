TA-Calcolo 1.12.8 aggiunge la **definizione assistita dei carichi** nel modulo **Pressoflessione murature**.

- I pulsanti **Definisci carico…** aprono una finestra dedicata a N₁, N₂d, N₂s e al solaio superiore.
- La planimetria si aggiorna con Ltot, L₁ e L₂. I due lati possono essere attivati separatamente oppure collegati con **L₁ = L₂**.
- **SLU**, **SLE rara** e **SLE sismica** sono confrontate in tempo reale; una sola combinazione può essere selezionata e SLU è quella iniziale.
- La tabella riporta **G₁, G₂ e Qₖ sulle righe**. Tutti i nove coefficienti sono **modificabili e centrati**, compresi quelli inizialmente pari a 1. Le combinazioni SLE con fattori unitari modificati sono indicate come personalizzate.
- **USA NEL CALCOLO** trasferisce la risultante selezionata e chiude la finestra; **Annulla** conserva il carico precedente. Le definizioni vengono salvate con il progetto, mantenendo la compatibilità con i file precedenti.

L₁ e L₂ sono larghezze di influenza già determinate, senza dimezzamento automatico. La combinazione sismica restituisce la quota gravitazionale, senza calcolare l'azione sismica E. I coefficienti resistenti e gli altri carichi della parete rimangono indipendenti.
