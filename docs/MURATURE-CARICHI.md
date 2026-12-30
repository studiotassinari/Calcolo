# Definizione dei carichi della pressoflessione murature

I pulsanti **Definisci carico…** aprono una finestra locale per N₁, N₂d,
N₂s e, nella configurazione assemblata a due piani, per il solaio superiore.
Le modifiche diventano effettive soltanto premendo **USA NEL CALCOLO**.
Annulla, chiusura ed Escape conservano il carico precedente.

La planimetria rappresenta `A = Ltot × (L1 attiva + L2 attiva)` in m².
L1 e L2 sono larghezze di influenza **già determinate**, ad esempio metà luce
di un solaio semplicemente appoggiato. Non sono dimezzate dal programma.
I due lati possono essere attivati separatamente oppure collegati con L1 = L2.
Ltot è indipendente dalla lunghezza netta resistente del maschio.
L'area non comprende lo spessore grafico della parete.

Si considera una sola azione variabile Qk, comune alle porzioni attive.
Con G1, G2, Qk in kPa (kN/m²), la risultante in kN è:

- SLU, selezione iniziale: `A × (γG1 G1 + γG2 G2 + γQ Qk)`.
- SLE rara: `A × (G1 + G2 + Qk)`.
- SLE sismica, sola quota gravitazionale: `A × (G1 + G2 + ψ2 Qk)`.

I γ iniziali riprendono quelli della schermata principale (normalmente 1,3 / 1,5 / 1,5).
Le nuove definizioni dirette partono da G1 = 2,5, G2 = 2, Qk = 2 kPa e ψ2 = 0,3.
Tutti i nove fattori della matrice sono modificabili e centrati nei campi.
I fattori SLE inizialmente unitari sono indipendenti: variandoli la risultante
usa i valori inseriti ed è indicata come combinazione personalizzata.
I progetti precedenti privi di questi campi mantengono automaticamente i valori 1.
Aprendo un solaio già definito mediante area vengono invece conservati i suoi valori.
La categoria di Qk imposta ψ2 secondo la Tab. 2.5.I; una modifica manuale
di ψ2 seleziona la categoria personalizzata. L'azione sismica E non è calcolata qui.

Riferimento verificato: [NTC 2018, §2.5.3, Tab. 2.5.I e Tab. 2.6.I](https://www.gazzettaufficiale.it/do/gazzetta/downloadPdf?dataPubblicazioneGazzetta=20180220&edizione=0&estensione=pdf&numeroGazzetta=42&numeroSupplemento=8&progressivo=0&tipoSerie=SG&tipoSupplemento=SO#page=42).

Il carico selezionato sostituisce la risultante diretta, senza una seconda
moltiplicazione per γ. Applicare N1 attiva il relativo carico dall'alto.
Gli altri carichi, i pesi propri e i coefficienti resistenti della parete
restano indipendenti: la selezione SLE non trasforma il modulo in una verifica
SLE o sismica completa. La combinazione applicata è indicata accanto al campo
e nel riepilogo, anche in stampa. Un ritocco manuale di N è segnalato;
la definizione dell'area resta disponibile per riaprirla.

Le definizioni indipendenti sono salvate nella proprietà opzionale
`input.loadDefinitions` del JSON versione 1 e nella sessione WebView2.
I progetti precedenti mantengono gli stessi carichi e risultati.

Validazione: `node --test tests/Murature/*.test.cjs`.
I test includono i due esempi delle scansioni, il foglio a mano,
le quattro combinazioni di lati attivi, le tre combinazioni di carico,
il trasferimento a N1/N2 e al solaio superiore, la mancata duplicazione
dei coefficienti, la persistenza e l'importazione dei progetti precedenti.
