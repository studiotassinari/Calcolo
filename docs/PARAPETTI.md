# Parapetti in acciaio

Il modulo verifica le sezioni dei montanti e, se attivato, del mancorrente sotto la spinta orizzontale al bordo superiore (NTC 2018 §3.1.4.3). Il pulsante **Relazione Word unica** esporta dati, figure, equazioni native modificabili e risultati in un solo DOCX sul template aziendale.

## Impostazione

- Altezza del parapetto, Hk caratteristico (scelte 1, 2, 3 kN/m o valore libero), γQ, γM0, E e fy effettivo del prodotto/spessore.
- Materiale: **S235, S275, S355 o Personalizzato**. Le tre scelte preimpostano fy a 235, 275 e 355 MPa, rendendo il campo non modificabile; Personalizzato abilita il valore libero. Il fy effettivo va riscontrato sul prodotto e sullo spessore. La scelta si conserva nel JSON anche se un valore personalizzato coincide con un valore preimpostato. I file precedenti conservano il fy originale.
- Montanti incastrati alla base. Senza mancorrente, Fk = Hk·i con interasse tributario i.
- **Luci tutte uguali** attivo inizialmente: solo L1 è modificabile; le altre luci, in grigio, si aggiornano insieme. Disattivando la spunta si modificano le singole campate. I file precedenti con luci diseguali restano indipendenti, preservando la geometria.
- Mancorrente opzionale: da 2 a 20 appoggi, da 1 a 19 campate anche diseguali. Due appoggi danno una trave appoggiata; da tre appoggi il mancorrente è continuo, senza cerniere interne o sbalzi.
- Sezioni indipendenti: SHS (quadrati cavi), RHS (rettangolari cavi) con raggio automatico, CHS (circolari cavi), piatti rettangolari pieni, HEA/HEB/HEM da sagomario, oppure proprietà manuali. I valori iniziali sono montante SHS 40×40×4 e mancorrente PIATTO 40×10 in piano (b=40, h=10 mm), flessione attorno a z per la spinta orizzontale. Sono dati iniziali, non un dimensionamento automaticamente verificato. Asse y: inerzia b·h³/12; asse z: h·b³/12. Proprietà manuali in cm², cm³ e cm⁴.
- **Verifica deformazione in sommità** non selezionata inizialmente. Se attivata, confronta lo spostamento dei montanti sotto Hk con il limite in mm scelto dal progettista. Non verifica la freccia relativa del mancorrente.

Il calcolo avviene in tempo reale a ogni modifica. Un dato incompleto o non valido cancella subito i risultati e disabilita la relazione. Le alternative di progetto vengono cancellate dopo ogni modifica, per impedirne l’applicazione su dati diversi da quelli verificati. Apri e Salva conservano il progetto JSON, comprese le scelte dei componenti.

## Modello e limiti

Trave prismatica di Eulero-Bernoulli su appoggi ideali indeformabili; le rotazioni sono libere. La deformabilità dei montanti non viene accoppiata al mancorrente. Il modello non rappresenta una trave su molle né un telaio spaziale. I profili sono uniformi lungo ciascun componente e il carico attraversa il centro di taglio nel piano principale selezionato.

L'inviluppo delle campate caricate è attivo inizialmente. Si calcola una risposta unitaria per ogni campata e si sommano separatamente i contributi positivi e negativi. I massimi del momento sono ricercati analiticamente fra gli zeri delle funzioni d'influenza e negli estremi stazionari delle parabole risultanti. Non si stimano mediante un passo di campionamento. I diagrammi mostrano il caso uniforme, chiaramente distinto dagli inviluppi tabellati.

Le reazioni caratteristiche massime in valore assoluto diventano le forze sui singoli montanti; le azioni SLU sono moltiplicate per γQ. La resistenza iniziale a flessione vale W·fy/γM0, con W scelto in base alla classe e alla preferenza indicata. La resistenza a taglio usa Av·fy/(√3·γM0). Oltre VEd/VRd = 0,5 si riduce cautelativamente l'intera resistenza flessionale con il fattore 1−ρ. Si combinano cautelativamente i massimi di flessione e taglio anche se non concomitanti.

Per gli scatolari si usano raccordi concentrici e aree di taglio delle sole parti rettilinee delle anime. Il raggio nominale esterno è calcolato secondo EN 10219-2:2019 A.3: 2t per t≤6 mm, 2,5t per 6<t≤10 mm, 3t per t>10 mm; il raggio interno è r−t. Il campo non è modificabile. Anche caricando un progetto 1.12.0, l’eventuale raggio salvato viene sostituito nel calcolo dal valore nominale automatico. Dimensioni e proprietà vanno riscontrate con il prodotto.

## Analisi della sezione

**Modulo plastico** è attivo nei nuovi progetti, indipendentemente per montante e mancorrente. Nei JSON precedenti la scelta mancante viene inizializzata su elastico. La scelta vale anche in **Progetta profilo** e nella relazione. Il modello della trave rimane elastico, senza ridistribuzione dei momenti. Spostamenti e azioni non cambiano al variare della spunta.

In flessione semplice governa la classe più alta delle singole parti per l’asse selezionato. Il confronto include l’uguaglianza e usa valori non arrotondati. Con ε = √(235/fy) e fy in MPa si applicano le tabelle 4.2.III–V delle NTC 2018.

| Parte | Rapporto | Classe 1 | Classe 2 | Classe 3 |
| --- | --- | --- | --- | --- |
| Parete interna compressa | c/t | 33ε | 38ε | 42ε |
| Parete interna inflessa | c/t | 72ε | 83ε | 124ε |
| Ala sporgente compressa di un profilo H | c/t | 9ε | 10ε | 14ε |
| Tubo circolare | D/t | 50ε² | 70ε² | 90ε² |

Per gli scatolari c è la larghezza rettilinea fra i raccordi, pari al lato esterno meno 2r. Per i profili H si sottraggono i raccordi dalle parti piane. Sull’asse debole si assume cautelativamente compressione uniforme per ali e anima. Iy e Wel,y provengono dal catalogo OPPO, mentre Iz e Wel,z trascurano i raccordi come nelle versioni precedenti.

- Per le classi 1 e 2 il modulo adottato è Wpl se disponibile e selezionato. Togliendo la spunta si usa Wel.
- In classe 3 si usa sempre Wel. Il rapporto Wpl/Wel resta una proprietà geometrica.
- Oltre la classe 3 la verifica resta da completare. La sezione lorda è mostrata solo come confronto. Per i CHS oltre 90ε² occorre la verifica specifica secondo EN 1993-1-6. In modalità manuale la classe 4 richiede le proprietà efficaci e la conferma del progettista. In quel caso si usa Weff e si omette il rapporto con il modulo lordo non disponibile.

Per un rettangolo raccordato pieno sull’asse y il modulo plastico vale b·h²/4 − (4−π)·r²·(h/2−r) − 2r³/3. Per SHS e RHS si sottrae il vuoto interno con le proprie dimensioni e raggio. Per l’asse z si scambiano b e h. Per gli H si integrano ali, anima e quattro raccordi. Per i CHS vale (D³−d³)/6. Per i piatti si pone r=0, con Wpl/Wel=1,5.

Per il piatto pieno il limite geometrico cautelativo non determina la classe. Per usare Wpl il progettista deve dichiarare classe 1 o 2. La dichiarazione si azzera cambiando dimensioni, asse o fy e non si trasferisce alle proposte. Per le sezioni personalizzate il progettista fornisce la classe e i moduli. Se Wpl manca per l’asse scelto si mantiene Wel con avviso.

La resistenza a flessione segue le espressioni 4.2.12–14 delle NTC 2018. Il confronto fra momento elastico e plastico considera il medesimo taglio massimo del componente e la stessa eventuale riduzione. I coefficienti di sicurezza di ciascun montante usano le azioni di quel montante.

Per H, proprietà manuali e piatti in flessione sull’asse forte il progettista deve dichiarare un ritegno efficace contro l'instabilità flesso-torsionale; altrimenti l'esito resta «Da completare». Le verifiche mostrate sono di sezione, non una verifica globale della membratura o del parapetto completo. Ancoraggi, piastre, saldature, tamponamenti, torsione e altri carichi richiedono verifiche separate.

Per i CHS si immettono diametro esterno D e spessore t, in mm, con 0 < 2t < D. Il diametro interno è d=D−2t; A=π(D²−d²)/4, Iy=Iz=π(D⁴−d⁴)/64, Wel,y=Wel,z=2I/D e Av=2A/π (NTC 2018 [4.2.23]). Si applica il limite di classe 3 D/t≤90ε² della Tab. 4.2.V; sezioni oltre limite non sono dichiarate verificate. Gli assi baricentrici sono equivalenti. Anche i CHS sono disponibili in **Progetta profilo**, tramite una griglia di diametri e spessori nominali da riscontrare commercialmente.

Per i piatti pieni si usano A=b·h, Iy=b·h³/12, Iz=h·b³/12 e i moduli elastici corrispondenti. L’area resistente a taglio è 2A/3, coerente con la tensione tangenziale massima elastica del rettangolo. Si adotta il limite geometrico cautelativo lato maggiore/spessore ≤14ε; fuori limite occorre una valutazione specifica. La flessione sull’asse debole non richiede la dichiarazione di ritegno; per l’asse forte rimane necessaria. Non si introduce una verifica globale di instabilità.

I risultati riportano prima i momenti e poi i tagli. I coefficienti mostrati sono **C.S.ₘ=MRd/MEd** e **C.S.ᵥ=VRd/VEd**, con verifica soddisfatta per C.S.≥1, oltre alle condizioni di applicabilità. Per il controllo in sommità attivo, C.S.=δamm/δ. Il motore conserva internamente i rapporti azione/resistenza per i confronti, senza cambiare gli esiti delle verifiche. La notazione non è una semplice sostituzione del simbolo η: i valori visualizzati sono reciproci.

## Progetta profilo e anteprime

La finestra si apre a 1800 × 1100, entro l’area di lavoro disponibile. Sotto i dati del profilo si leggono domanda, capacità e C.S. del componente selezionato. Il coefficiente è in grassetto su sfondo verde chiaro se soddisfatto, rosso chiaro se non soddisfatto o da completare. Non sono mostrate barre o colonne di utilizzo. Le verifiche in sommità compaiono nel riepilogo solo quando attive.

La tabella dei risultati centra intestazioni e valori e separa con linee grigio scuro i dati geometrici, la flessione, il taglio e lo spostamento. I coefficienti sono in grassetto verde scuro o rosso scuro; un controllo inattivo resta un trattino neutro.

Il prospetto quota la somma delle campate fra gli assi e, sotto, l’ingombro esterno: somma campate + b/2 + b/2, con b larghezza del montante. Le quote sono in m e le aggiunte terminali in mm. Per proprietà di sezione manuali, prive di larghezza geometrica, l’ingombro è indicato come da definire. Il diagramma del montante critico aggiunge la verticale gialla di MRd e il valore in grassetto: la scala comune include sia MEd sia MRd. Nella prima figura della relazione compare solo la quota «Somma campate»; l’ingombro totale e la scomposizione delle aggiunte terminali restano nel programma. Gli indici delle luci sono in pedice: L₁, L₂, …, L₁₉.

Il pulsante è presente nell’editor di ciascun componente e propone fino a sei alternative verificate, ordinate per massa. La ricerca riguarda tutte le famiglie oppure soltanto quella selezionata; per proprietà manuali si cercano le altre famiglie. Si applica la riga scelta con **Usa profilo selezionato**. Vengono verificate le azioni correnti e, per il montante, anche il limite in sommità quando attivo. Un profilo verificato per il mancorrente non implica che i montanti siano verificati, e viceversa. I profili senza le condizioni di applicabilità richieste non vengono proposti.

Per ciascuna proposta la tabella indica la classe, i moduli ammessi, il modulo in uso per i C.S. e Wpl/Wel sull’asse scelto. Togliendo la spunta, i C.S. delle nuove alternative sono elastici anche per le classi 1 e 2. La possibilità di usare entrambi i moduli non garantisce che una sezione verificata in campo plastico superi anche la verifica elastica. La descrizione della riga segnala quando il solo modulo elastico è insufficiente.

La ricerca usa una griglia di dimensioni nominali per scatolari e piatti e il sagomario per gli H: la disponibilità commerciale delle dimensioni va confermata. Quando esistono almeno tre alternative nella ricerca ne vengono mostrate almeno tre; in caso contrario si dichiara il numero realmente trovato, senza proporre sezioni non verificate.

Sotto la figura di ciascun profilo si leggono Wel e Wpl in cm³, il rapporto Wpl/Wel e I in cm⁴ per y e z. Il modulo e il momento elastici restano in carattere normale. Il riquadro **Resistenza a flessione** riporta anche Wpl/Wel per l’asse scelto e, quando entrambi i momenti sono disponibili e il denominatore è positivo, Mpl,Rd/Mel,Rd. I rapporti si calcolano prima di arrotondare i valori mostrati. I disegni di sezioni parametriche e H sono quotati in mm; per le proprietà personalizzate il disegno rimane indicativo.

Il carico lineare è rappresentato con frecce uniformi lungo una linea continua, in vista in pianta, per chiarire la direzione orizzontale normale al parapetto. Il prospetto evidenzia il montante col massimo |MEd|. Accanto è mostrata la sua mensola, con altezza, Fk e FEd in kN e diagramma triangolare MEd in kNm; gli stessi elementi compaiono nella relazione. Il diagramma del mancorrente riporta i momenti agli appoggi e agli estremi in campata; per più di sei campate si quotano gli estremi globali per evitare sovrapposizioni. Nelle tabelle dei risultati sono riportate anche altezza, Fk e FEd in testa per ciascun montante; queste colonne non sono attribuite alla riga del mancorrente.

## Sagomari commerciali

Dopo **Progetta profilo**, i pulsanti CHS, SHS e RHS aprono la matrice del componente sopra le proposte ordinate per massa. Un secondo clic richiude la famiglia. La prima colonna riporta diametro, lato o coppia di dimensioni esterne. Gli spessori sono in mm. Per RHS si può disporre il lato maggiore su b o h mantenendo l’asse di flessione selezionato.

I dati dimensionali e i colori derivano dai sagomari commerciali della Fondazione Promozione Acciaio forniti dallo studio. Sono incorporati in ParapetCatalog.json. La reperibilità è indicativa e va riscontrata con il fornitore. Si usano le misure nominali delle intestazioni. Le alternative indicate da asterischi non sono state convertite in ulteriori misure.

| Famiglia | Sagomario | Righe con almeno una disponibilità immediata | Combinazioni | Immediate |
| --- | --- | ---: | ---: | ---: |
| CHS | Circolari EN 10210, pp. 3–5 | 39 | 935 | 347 |
| SHS | Quadri EN 10219, p. 3 | 28 | 374 | 145 |
| RHS | Rettangolari EN 10219, pp. 3–7 | 60 | 651 | 234 |

All’apertura **Solo immediata** è selezionato e **Mostra disponibilità** è disattivato. Lo sfondo è verde chiaro per un profilo verificato, rosso chiaro per uno non verificato e grigio per una verifica da completare. Le celle vuote indicano combinazioni assenti o filtrate.

**Mostra disponibilità** colora gli sfondi secondo il sagomario commerciale, mantenendo l’esito nel colore del C.S. e la selezione corrente. Per confrontare disponibilità immediata, tempi brevi, tempi medi e materiale su ordinazione, togliere la spunta a **Solo immediata**. I due comandi sono indipendenti.

Il numero mostra il minimo tra C.S.ₘ, C.S.ᵥ ed eventuale C.S. SLE per tutti gli elementi del componente. Il calcolo usa lo stesso inviluppo, la stessa classe e la stessa preferenza di modulo della verifica ordinaria. Un trattino indica una verifica da completare, per esempio per classe 4 o per raggi fuori dal campo geometrico.

Selezionando una cella si leggono disponibilità, esito e dettagli, compresa la motivazione dei casi sospesi. **Usa questa sezione** applica il profilo verificato al solo componente attivo. Una variazione dei dati cancella la precedente ricerca, così da impedire di applicare un profilo valutato per altre azioni.

## Stima dei pesi

Solo nei risultati del programma vengono stimati peso del mancorrente, peso di un singolo montante, somma dei montanti, peso complessivo e peso al metro di parapetto. Le quantità espresse in kg sono masse nominali: si usa densità 7.850 kg/m³ e area geometrica della sezione (oppure area A dichiarata per proprietà manuali).

Ogni montante ha lunghezza h; il numero è pari alle campate + 1. Il mancorrente ha lunghezza pari all’ingombro fuori tutto, cioè somma campate + larghezza montante (D per CHS). Il totale è la somma di mancorrente e montanti; **kg/m = totale / somma delle campate fra gli assi**. Piastre, fissaggi, saldature e tamponamenti non sono inclusi. La stima non aggiunge carichi alle verifiche strutturali.

Per proprietà manuali senza larghezza, la lunghezza del mancorrente è stimata sulla somma delle campate ed è dichiarata tale. Se il mancorrente è disattivato manca lo schema completo: si mostra il peso del singolo montante senza inventare numero dei montanti e totali.

## Importazione da TaGeco e salvataggio

**Salva** propone la sottocartella esistente **00_LAVORO** della commessa importata. Per un codice digitato o riaperto dal JSON cerca la corrispondenza univoca in Z:\lavori\20AA, con AA ricavato dal codice. Se la cartella manca, la rete non risponde o ci sono più corrispondenze si riparte da Documenti. Il percorso della commessa non viene salvato nel file. Senza codice si mantiene la normale cartella della sessione. L’utente conferma sempre nome e percorso prima della scrittura.

Nel frontespizio, «Importa da TaGeco» contiene il codice con segnaposto *C26XXX* e il pulsante «Importa». La ricerca usa il codice completo e la corrispondenza esatta, anche fra commesse chiuse. Compila commessa, progetto (luogo e oggetto) e ragione sociale del committente; titolo della relazione e codice documento restano quelli del calcolo perché non provengono dall’anagrafica della commessa. In caso di errore o modifica dei campi durante l’attesa non applica una risposta superata.

Il servizio legge la configurazione GeCa già presente sul PC (impostazione personale, registro della macchina, vecchio geca.json) e usa l’account Windows. Richiede l’accesso dalla rete autorizzata da TaGeco; un accesso esclusivamente interattivo con Microsoft viene segnalato. Esegue soltanto GET su stato, ricerca e scheda: non modifica il gestionale e non importa dati economici. Le credenziali non seguono reindirizzamenti automatici. L’eventuale passaggio a HTTPS deve essere annunciato dal servizio sullo stesso server.

## Relazione

La stima dei pesi non viene esportata. La tabella dei dati generali omette lo stato attivo/disattivo del mancorrente; il suo capitolo compare solo quando richiesto. Sono omesse le note generali escluse nel documento annotato, mentre restano le formule, le ipotesi e gli esiti delle verifiche. Le espressioni CHS sono equazioni Word native, senza ripetizioni nelle note testuali.

Dopo il salvataggio il DOCX viene aperto tramite l’app predefinita di Windows. Se manca un’associazione o l’apertura fallisce, il documento rimane salvato e il percorso è indicato nel messaggio. Annullando il salvataggio non viene aperto alcun documento.

Il template incorporato è identico al file fornito «TA - TEMPLATE WORD v-20261112 (2).dotx», SHA-256 8d1626195baa88503e555a25216a8b48a42f697ce6233b3921de11cf478e94cb. La relazione conserva le tre sezioni: frontespizio, sommario e corpo, con stili, numerazione, intestazione e piè di pagina. I dati di commessa, progetto, committente e codice documento si inseriscono nell'interfaccia. Il sommario è un campo Word con collegamenti già attivi; i numeri di pagina vengono aggiornati da Word all'apertura (oppure con Ctrl+A e F9).

Le formule sono OMML, con frazioni, radici, apici e pedici, non immagini. Le figure provengono dai controlli vettoriali del programma. Quando il mancorrente è disattivato non viene emesso il suo capitolo; quando la deformazione è disattivata non compaiono riferimenti, righe, formule o risultati relativi a tale verifica. Aggiornare in Word i campi di intestazione/paginazione dopo eventuali modifiche del documento.

## Verifiche del software

Test alle soglie di classe, confronto di Wpl per RHS con integrazione numerica a strisce, prove su entrambi gli assi, interazione con taglio elevato, proprietà manuali e compatibilità dei JSON. Casi analitici a due e tre appoggi, equilibrio di forze e momenti, continuità agli appoggi; confronto dell'inviluppo con enumerazione di tutte le disposizioni per 1–7 campate diseguali; prova di 20 appoggi; sezioni, rotazione, classe 4, validazione e JSON. Collaudo WPF di comandi, binding, dati modificati e componenti facoltativi. Controllo strutturale OOXML della relazione unica e delle formule native.

Non deriva da un motore storico: si tratta di un nuovo modulo. Le ipotesi e le differenze dai fogli di calcolo delle singole commesse devono essere confrontate dal progettista.

Fonte normativa: [D.M. 17 gennaio 2018, NTC 2018](https://www.ediltecnico.it/wp-content/uploads/2023/03/NTC-2018-dm-17-gennaio-2018.pdf).

Raggi nominali: [Steel for Life — proprietà delle sezioni e riferimenti EN 10219-2](https://www.steelforlifebluebook.co.uk/explanatory-notes/ec3-ukna/properties/).

Proprietà CHS e confronto tabellare: [Eurocode Applied — CHS](https://eurocodeapplied.com/design/en1993/chs-design-properties). Classificazione: [NTC 2018, Tab. 4.2.V e formula 4.2.23](https://www.reluis.it/images/normativa/NTC-2018%20-%20dm%2017%20gennaio%202018.pdf).
