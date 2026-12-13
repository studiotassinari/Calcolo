# Parapetti in acciaio

Il modulo verifica le sezioni dei montanti e, se attivato, del mancorrente sotto la spinta orizzontale al bordo superiore (NTC 2018 §3.1.4.3). Il pulsante **Relazione Word unica** esporta dati, figure, equazioni native modificabili e risultati in un solo DOCX sul template aziendale.

## Impostazione

- Altezza del parapetto, Hk caratteristico (scelte 1, 2, 3 kN/m o valore libero), γQ, γM0, E e fy effettivo del prodotto/spessore.
- Montanti incastrati alla base. Senza mancorrente, Fk = Hk·i con interasse tributario i.
- Mancorrente opzionale: da 2 a 20 appoggi, da 1 a 19 campate anche diseguali. Due appoggi danno una trave appoggiata; da tre appoggi il mancorrente è continuo, senza cerniere interne o sbalzi.
- Sezioni indipendenti: SHS, RHS parametrizzati (raggio esterno incluso), HEA/HEB/HEM da sagomario, oppure proprietà manuali. Asse y: inerzia b·h³/12; asse z: h·b³/12. Proprietà manuali in cm², cm³ e cm⁴.
- **Verifica deformazione in sommità** non selezionata inizialmente. Se attivata, confronta lo spostamento dei montanti sotto Hk con il limite in mm scelto dal progettista. Non verifica la freccia relativa del mancorrente.

Ogni modifica invalida i risultati e disabilita la relazione fino al nuovo calcolo. Apri e Salva conservano il progetto JSON, comprese le scelte dei componenti.

## Modello e limiti

Trave prismatica di Eulero-Bernoulli su appoggi ideali indeformabili; le rotazioni sono libere. La deformabilità dei montanti non viene accoppiata al mancorrente. Il modello non rappresenta una trave su molle né un telaio spaziale. I profili sono uniformi lungo ciascun componente e il carico attraversa il centro di taglio nel piano principale selezionato.

L'inviluppo delle campate caricate è attivo inizialmente. Si calcola una risposta unitaria per ogni campata e si sommano separatamente i contributi positivi e negativi. I massimi del momento sono ricercati analiticamente fra gli zeri delle funzioni d'influenza e negli estremi stazionari delle parabole risultanti. Non si stimano mediante un passo di campionamento. I diagrammi mostrano il caso uniforme, chiaramente distinto dagli inviluppi tabellati.

Le reazioni caratteristiche massime in valore assoluto diventano le forze sui singoli montanti; le azioni SLU sono moltiplicate per γQ. Il calcolo elastico impiega Wel e fy/γM0; la resistenza a taglio usa Av·fy/(√3·γM0). Oltre VEd/VRd = 0,5 si riduce cautelativamente l'intera resistenza flessionale con il fattore 1−ρ. Si combinano cautelativamente i massimi di flessione e taglio anche se non concomitanti.

Per gli scatolari si usano raccordi concentrici e aree di taglio delle sole parti rettilinee delle anime. Le dimensioni ideali, il raggio e lo spessore vanno riscontrati con il prodotto. Si controllano i limiti di classe 3 (NTC Tab. 4.2.III, 4.2.IV): piatti interni compressi 42ε e in flessione 124ε; ali sporgenti degli H 14ε. Per l'asse debole degli H l'anima viene trattata cautelativamente come compressa uniformemente. Le proprietà deboli degli H trascurano i raccordi; quelle forti provengono dal catalogo OPPO.

Le sezioni automatiche di classe 4 non ricevono un esito favorevole: occorre usare la modalità manuale con proprietà efficaci e classe dichiarata. Per H e proprietà manuali il progettista deve dichiarare un ritegno efficace contro l'instabilità flesso-torsionale; altrimenti l'esito resta «Da completare». Le verifiche mostrate sono di sezione, non una verifica globale della membratura o del parapetto completo. Ancoraggi, piastre, saldature, tamponamenti, torsione e altri carichi richiedono verifiche separate.

## Relazione

Il template incorporato è identico al file fornito «TA - TEMPLATE WORD v-20261112 (2).dotx», SHA-256 8d1626195baa88503e555a25216a8b48a42f697ce6233b3921de11cf478e94cb. La relazione conserva le tre sezioni: frontespizio, sommario e corpo, con stili, numerazione, intestazione e piè di pagina. I dati di commessa, progetto, committente e codice documento si inseriscono nell'interfaccia. Il sommario è un campo Word con collegamenti già attivi; i numeri di pagina vengono aggiornati da Word all'apertura (oppure con Ctrl+A e F9).

Le formule sono OMML, con frazioni, radici, apici e pedici, non immagini. Le figure provengono dai controlli vettoriali del programma. Quando il mancorrente è disattivato non viene emesso il suo capitolo; quando la deformazione è disattivata si riporta «Non richiesta» senza un esito SLE. Aggiornare in Word i campi di intestazione/paginazione dopo eventuali modifiche del documento.

## Verifiche del software

Casi analitici a due e tre appoggi, equilibrio di forze e momenti, continuità agli appoggi; confronto dell'inviluppo con enumerazione di tutte le disposizioni per 1–7 campate diseguali; prova di 20 appoggi; sezioni, rotazione, classe 4, validazione e JSON. Collaudo WPF di comandi, binding, dati modificati e componenti facoltativi. Controllo strutturale OOXML della relazione unica e delle formule native.

Non deriva da un motore storico: si tratta di un nuovo modulo. Le ipotesi e le differenze dai fogli di calcolo delle singole commesse devono essere confrontate dal progettista.

Fonte normativa: [D.M. 17 gennaio 2018, NTC 2018](https://www.ediltecnico.it/wp-content/uploads/2023/03/NTC-2018-dm-17-gennaio-2018.pdf).
