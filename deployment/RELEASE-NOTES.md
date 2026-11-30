TA-Calcolo 1.10.2: profili affiancati nelle cerchiature dei maschi murari.

- Nuova spunta **Profili affiancati** accanto al numero già presente di **Profili per colonna**, senza un secondo moltiplicatore.
- Per profili uguali a contatto lungo h, l'inerzia comprende il trasporto ΣA·d² e la resistenza usa il modulo elastico della sezione composta W = J/c. La ricerca automatica del profilo usa lo stesso calcolo.
- Anteprima della sola sezione a destra, con profili proporzionati e muratura grafica 0,5 cm più larga per lato. Su schermi stretti il disegno passa sotto i campi.
- Excel, relazioni Word/PDF e salvataggio includono disposizione e proprietà composte. I vecchi progetti conservano il comportamento precedente; quelli con affiancamento usano il formato JSON 4, che richiede almeno la 1.10.2.

## Verifiche
Confronti numerici per profili doppi e tripli, tutti i 66 profili con gruppi pari e dispari, rigidezza e resistenza, portali aperti/chiusi, ricerca automatica, importazione e salvataggio. Regressioni sui 164 casi murari storici, esportazioni e interfaccia WPF a larghezze diverse.

## Ipotesi di calcolo
L'affiancamento presuppone piena collaborazione dei profili: i collegamenti necessari richiedono verifica separata. Rimane il modello semplificato delle sole colonne sull'asse forte; non costituisce una verifica completa del telaio. Lo spessore murario nell'anteprima è solo grafico e non modifica i maschi del progetto.

## Installazione e aggiornamento
Installer Windows x64 con runtime incluso, pacchetto per l'aggiornamento automatico e file SHA256SUMS.
