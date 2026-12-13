TA-Calcolo 1.12.0 aggiunge il modulo **Parapetti in acciaio**.

- Scelta di Hk (1, 2, 3 kN/m o personalizzato), coefficienti parziali e materiale.
- Montanti e mancorrente con sezioni indipendenti: scatolari quadrati/rettangolari con raggio esterno, HEA/HEB/HEM e proprietà personalizzate; scelta dell'asse di flessione.
- Mancorrente attivabile, da 2 a 20 appoggi e campate anche diseguali. Calcolo della trave continua, inviluppo delle disposizioni di carico e reazioni sui singoli montanti.
- Verifiche elastiche di flessione e taglio, con interazione cautelativa. Controllo dell'applicabilità locale e segnalazione della stabilità da completare per H/sezioni manuali senza ritegno dichiarato.
- Verifica della deformazione in sommità facoltativa e **disattivata di default**; limite impostabile dal progettista.
- **Relazione Word unica per parapetto e mancorrente attivo**, sul template TA v-20261112 fornito: frontespizio, sommario Word aggiornabile, stili, intestazione e piè di pagina, schemi e sezioni, formule native modificabili, dati e risultati. I controlli disattivati non producono esiti.
- Salvataggio/apertura del progetto JSON e invalidazione dei risultati dopo la modifica dei dati.

Il modello assume appoggi ideali indeformabili del mancorrente, senza accoppiamento deformativo con i montanti. Gli esiti riguardano le verifiche di sezione elencate; ancoraggi, piastre, saldature, tamponamenti e torsione richiedono verifiche separate. Le sezioni automatiche di classe 4 richiedono proprietà efficaci in modalità manuale.

Verifiche: casi analitici, equilibrio, continuità, confronto degli inviluppi con enumerazione delle disposizioni su campate diseguali, JSON, collaudo WPF e formule OMML. Le relazioni di prova sono state rese e controllate visivamente.

Il setup e il pacchetto di aggiornamento mantengono il motore documentale privato introdotto nella versione precedente.
