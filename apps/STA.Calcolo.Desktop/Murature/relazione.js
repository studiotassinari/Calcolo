/* Modello della relazione approvata: dati e risultati provengono dal motore esistente.
   Nessuna formula resistente viene ricalcolata qui. Unità del motore: m, kN, MPa.
   Le figure SVG verranno convertite in PNG solo nel livello UI prima dell'invio a Word. */
(function(root){'use strict';
const M=typeof module!=='undefined'?require('./calcolo.js'):root.Murature;
const C=typeof module!=='undefined'?require('./carichi.js'):root.Carichi;
const S=typeof module!=='undefined'?require('./schemi.js'):root.MuratureSchemi;
const materials=typeof module!=='undefined'?require('./materiali.js'):MATERIALI;
const n=(x,d=3)=>Number.isFinite(x)?x.toLocaleString('it-IT',{minimumFractionDigits:d,maximumFractionDigits:d}):'—';
const table=(title,headers,rows)=>({title,headers,rows});
const eq=(title,formula,explanation,substitution='')=>({title,left:'',numerator:'',denominator:'',explanation,substitution,formula});
const figure=(title,svg,caption,scale)=>({title,svg,png:'',caption,scale});
const names={n1:'N₁ · Carico dall’alto',upperFloor:'Solaio superiore',nRight:'N₂d · Solaio a destra',nLeft:'N₂s · Solaio a sinistra'};

// Sono incluse soltanto le azioni effettive. Una vecchia definizione non coincide
// necessariamente con N: un ritocco manuale non deve ricomparire come carico da area.
function loads(s,r){
 if(s.actionMode==='resultant')return [];
 const targets=[];
 if(r.hasTopLoad)targets.push(s.floors===2&&s.n1Mode==='assembled'?'upperFloor':'n1');
 if(s.sides!=='left')targets.push('nRight');if(s.sides!=='right')targets.push('nLeft');
 return targets.map(target=>{
  const side=target==='nRight'?'right':target==='nLeft'?'left':null;
  if(side&&s[side+'Mode']==='area'){
   const definition=C.seed(s,target);const result=C.calculate(definition);
   return {target,label:names[target],definition,result,N:result.selected.N,source:'area'};
  }
  const definition=s.loadDefinitions?.[target],result=definition?C.calculate(definition):null;
  const matches=result&&Math.abs(result.selected.N-s[target])<1e-8;
  return {target,label:names[target],N:s[target],source:matches?'definition':definition?'manual':'direct',definition:matches?definition:null,result:matches?result:null};
 });
}
function status(row,nonSlu){
 if(!row.geometricValid)return 'Limiti non rispettati';
 if(row.phi===null)return 'Non calcolabile';
 if(row.estimated)return row.capacityOk?'Solo stima':'Stima insufficiente';
 return row.capacityOk?(nonSlu?'Capacità ≥ carichi':'Verificata'):'Non verificata';
}
function build(input,{created=new Date().toISOString()}={}){
 // Copia validata e immutabile rispetto alla schermata, anche durante l'esportazione asincrona.
 const s=M.validateImport({app:'TA-Murature-SLU',version:1,input:JSON.parse(JSON.stringify(input))});
 const r=M.calculate(s),g=r.governing,items=loads(s,r);
 const nonSlu=items.some(x=>x.definition&&x.definition.combination!=='slu');
 const valid=r.sections.every(x=>x.valid);
 const overall=!valid?'NON ATTESTABILE CON IL METODO TABELLARE':!r.ok?'VERIFICA NON SODDISFATTA':nonSlu?'CAPACITÀ ≥ CARICHI SELEZIONATI':'VERIFICA SODDISFATTA';
 const mat=materials.find(x=>x.id===s.material)?.name||'Resistenza personalizzata';
 const pages=[];let pageNumber=0;
 const page=(title,tables=[],notes=[],equations=[],figures=[])=>pages.push({title:(++pageNumber)+'. '+title,tables,cards:[],notes,accent:'192845',equations,figures});
 const estimate=g.estimated?' - STIMA':'';
 const actionRows=s.actionMode==='resultant'?[['Modalità','Risultante N ed eccentricità es imposte']]:[['Configurazione',`${s.floors} ${s.floors===1?'piano':'piani'}; solai ${s.sides==='both'?'su entrambi i lati':s.sides==='left'?'a sinistra':'a destra'}`]];
 page('Pressoflessione fuori piano',[
  // La relazione descrive l'oggetto e le ipotesi del calcolo, senza riferimenti all'interfaccia.
  table('Identificazione',['Voce','Dato'],[['Titolo',String(s.title).slice(0,150)],['Calcolo','Pressoflessione fuori piano di parete in muratura'],['Metodo','Parete incernierata; riduzione della resistenza mediante φ']]),
  table('Geometria e materiale',['Parametro','Valore'],[
   ...actionRows,['Altezza di calcolo h',n(s.h,2)+' m'],['Spessore t / lunghezza netta resistente L',n(s.t,2)+' cm / '+n(s.L,2)+' m'],['Area resistente A = t L',n(r.A,4)+' m²'],['Vincolo laterale ρ / snellezza λ',n(s.rho,2)+' / '+n(r.lambda)],['Muratura',mat],['Resistenza prima di FC',n(s.fm,3)+' MPa'],['Conoscenza / fattore FC',s.lc+' / '+n(s.fc,2)],['Coefficiente γM / resistenza fd',n(s.gammaM,2)+' / '+n(r.fd,6)+' MPa'],['Peso specifico / peso proprio di progetto W',n(s.weight,2)+' kN/m³ / '+n(r.W)+' kN'+(s.selfWeight?' · incluso':' · disattivato')]]),
  table('Sintesi del risultato',['Grandezza','Risultato'],[['Carico in testa / alla base',n(r.N)+' / '+n(r.sections[2].NEd)+' kN'],['Sezione determinante numericamente',g.name],['Resistenza NRd'+estimate,n(g.NRd)+' kN'],['Utilizzo massimo η'+estimate,n(g.eta,4)+(g.eta===null?'':' ('+n(g.eta*100,2)+'%)')],['Esito',overall]])
 ],[

  nonSlu?'Sono presenti carichi SLE o quote gravitazionali sismiche. I coefficienti resistenti e i pesi propri sono quelli assunti nel calcolo; il confronto non costituisce una verifica completa SLE o sismica.':'La resistenza iniziale precede FC e γM, applicati una sola volta. Il peso proprio, se considerato, è moltiplicato per γG₁ = '+n(s.gammaG1,2)+'.'
 ]);

 // Una pagina per ogni definizione utilizzata: nessuna area fittizia per le risultanti dirette.
 for(const item of items.filter(x=>x.definition)){
  const d=item.definition,l=item.result;
  const legacy=item.source==='area';
  let plan=S.plan(d);
  if(!d.enabled2)plan=plan.replace('viewBox="0 0 550 250"','viewBox="0 0 550 160"');
  const combinations=legacy?['slu']:['slu','rare','seismic'];
  const category=C.categories.find(x=>x[0]===d.category)?.[1]||d.category;
  page('Definizione del carico '+item.label,[
   table('Area di influenza',['Parametro','Valore'],[['Ltot - lunghezza caricante',n(d.length,2)+' m'],['L₁ - influenza',d.enabled1?n(d.l1,2)+' m · attiva':'Disattivata'],['L₂ - influenza',d.enabled2?n(d.l2,2)+' m · attiva':'Disattivata'],['L₁ = L₂ / area Ainf',(d.equal?'Attivo':'Disattivato')+' / '+n(l.area)+' m²']]),
   table('Carichi e fattori effettivamente impostati',['Carico','Valore [kPa]','SLU · γ',...(legacy?[]:['SLE rara','Sismica (*)'])],[
    ['G₁ - strutturali',n(d.g1,2),n(d.gammaG1,2),...(legacy?[]:[n(d.rareG1,2),n(d.seismicG1,2)])],
    ['G₂ - non strutturali',n(d.g2,2),n(d.gammaG2,2),...(legacy?[]:[n(d.rareG2,2),n(d.seismicG2,2)])],
    ['Qₖ - variabile',n(d.q,2),n(d.gammaQ,2),...(legacy?[]:[n(d.rareQ,2),n(d.psi2,2)])]]),
   table('Combinazioni del carico',['Combinazione','q [kPa]','N [kN]','Usata'],combinations.map(key=>[key==='slu'?'SLU':key==='rare'?'SLE rara':'Sismica (*)',n(l.combinations[key].qd),n(l.combinations[key].N),key===d.combination?'SÌ':'No']))
  ],[
   'L₁ e L₂ sono larghezze di influenza già determinate, senza ulteriori dimezzamenti. Ltot = '+n(d.length,2)+' m è distinto dalla lunghezza resistente L = '+n(s.L,2)+' m.',
   legacy?'Il carico è determinato dall’area di influenza con i coefficienti SLU; per questo carico non sono definite combinazioni SLE.':'(*) '+category+'; ψ₂ = '+n(d.psi2,2)+'. La combinazione sismica comprende la sola quota gravitazionale, senza E. Combinazione assunta nel calcolo: '+l.label+'. Le altre combinazioni non sono applicate.',
   'La risultante trasferita è già combinata e non riceve ulteriori fattori γ.'
  ],[eq('Risultante trasferita alla parete',String.raw`N=A_{inf}(c_{G1}G_{1}+c_{G2}G_{2}+c_{Q}Q_{k})`,
   'N = '+n(l.area)+' × ('+l.selected.factors.map((f,i)=>n(f,2)+' × '+n([d.g1,d.g2,d.q][i],2)).join(' + ')+') = '+n(item.N)+' kN.')],
   [figure('Planimetria dell’area caricante',plan,'Le aree attive concorrono alla risultante '+item.label+'.',.64)]);
 }
 const plain=items.filter(x=>!x.definition);
 if(plain.length&&items.some(x=>x.definition))pages[1].notes.push(plain.map(x=>x.label+' = '+n(x.N)+' kN: '+(x.source==='manual'?'valore modificato manualmente; definizione precedente esclusa':'inserimento diretto, senza area definita')).join('. ')+'. Nessun ulteriore coefficiente applicato.');
 else if(plain.length||s.actionMode==='resultant')page('Carichi inseriti direttamente',[
  table('Risultanti applicate',['Carico','Valore','Provenienza'],s.actionMode==='resultant'?[['N',n(r.N)+' kN','Risultante imposta'],['es',n(r.es*100,4)+' cm','Eccentricità imposta']]:plain.map(x=>[x.label,n(x.N)+' kN',x.source==='manual'?'Modificato manualmente':'Inserimento diretto']))
 ],['Per questi carichi sono assegnate direttamente le risultanti, senza ulteriori coefficienti e senza ricavarle dalle aree di influenza.']);

 let node=S.node(s,r).svg;
 if(!r.hasTopLoad&&s.actionMode==='node')node=node.replace('viewBox="0 0 580 390"','viewBox="0 120 580 270"');
 const upperNotes=r.hasTopLoad?[s.floors===2&&s.n1Mode==='assembled'?'N₁ = solaio superiore '+n(s.upperFloor)+' + peso muro superiore '+n(r.upperWeight)+' = '+n(r.n1)+' kN. Geometria superiore h = '+n(s.upperH,2)+' m, t = '+n(s.upperT,2)+' cm, L = '+n(s.upperL,2)+' m; γG₁ = '+n(s.gammaG1,2)+'.':'N₁ = '+n(r.n1)+' kN; d₁ = '+n(s.d1,2)+' cm. Il peso di un eventuale muro superiore non è considerato separatamente.']:['Carico dall’alto N₁ non considerato.'];
 page('Azioni ed eccentricità',[],[
  ...(s.actionMode==='node'?upperNotes:[]),
  'Alla base si assume cautelativamente e₁ anche considerando il peso proprio. In mezzeria si usa e₂, mai inferiore a ea. Eccentricità positiva verso destra.'
 ],[
  eq('Carichi verticali e peso proprio',s.actionMode==='node'?String.raw`N=N_{1}+N_{2d}+N_{2s} ; W=γ_{G1}γ_{mur}Ah`:String.raw`W=γ_{G1}γ_{mur}Ah`,
   (s.actionMode==='node'?'N = '+n(r.n1)+' + '+n(r.right.N)+' + '+n(r.left.N)+' = ': 'N imposto = ')+n(r.N)+' kN. Peso proprio '+(s.selfWeight?'attivo':'disattivato')+': W = '+n(r.W)+' kN.',
   'Nmez = N + W/2 = '+n(r.sections[1].NEd)+' kN; Nbase = N + W = '+n(r.sections[2].NEd)+' kN.'),
  eq('Eccentricità strutturale e accidentale',s.actionMode==='node'?String.raw`M_{s}=N_{1}d_{1}+(N_{2d}-N_{2s})\frac{t}{6} ; e_{s}=\frac{M_{s}}{N} ; e_{a}=\frac{h}{200}`:String.raw`M_{s}=Ne_{s} ; e_{a}=\frac{h}{200}`,
   'Ms = '+n(r.moment,4)+' kN m; es = '+n(r.es*100,4)+' cm; ea = '+n(r.ea*100,4)+' cm.'),
  eq('Eccentricità convenzionali',String.raw`e_{1}=|e_{s}|+e_{a} ; e_{2}=max(\frac{e_{1}}{2}+|e_{v}|;e_{a}) ; e_{v}=\frac{M_{v}}{N+W/2}`,
   'q = '+n(s.q)+' kN/m²; Mv = q L h² / 8 = '+n(r.Mv,4)+' kN m; ev = '+n(r.ev*100,4)+' cm.',
   'e₁ = '+n(r.e1*100,4)+' cm; e₂ = '+n(r.e2*100,4)+' cm; limite 0,33t = '+n(r.limit*100,4)+' cm.')
 ],[figure('Schema del nodo muro-solaio',node,'Schema qualitativo non in scala; risultanti ed eccentricità assunte nel calcolo.',.63)]);

 // Il grafico riguarda la sezione determinante, indipendentemente da quella selezionata in UI.
 const a=g.interpolation,bounds=a.lambdaBounds;
 const rows=bounds?[...new Set(bounds)].map(l=>M.lambdas.indexOf(l)).filter(i=>i>=0):M.lambdas.map((_,i)=>i);
 const phiTables=[table('Tab. 4.5.III NTC 2018 - righe di riferimento',['λ / m','0','0,5','1,0','1,5','2,0'],rows.map(i=>[n(M.lambdas[i],0),...M.table[i].map(v=>n(v,2))]))];
 let detail;
 if(a.extrapolated){
  phiTables.push(table('Valutazione per '+g.name.toLowerCase(),['Riga λ','Intervallo m','φ calcolato','Procedura'],a.rows.map(x=>[n(x.lambda,0),x.mBounds.map(v=>n(v,2)).join(' - '),n(x.value,6),x.extrapolated?'ESTRAPOLAZIONE':'Interpolazione'])));
  detail='Stima ottenuta prolungando gli ultimi tratti disponibili. '+(r.lambda>20?'Anche λ supera il limite tabellare. ':'')+'φ = '+n(g.phi,6)+'. '+(a.reason||'');
 }else if(g.phi===null)detail=a.reason;
 else detail='Interpolazione: φa = '+n(a.low,6)+'; φb = '+n(a.high,6)+'; frazione in m = '+n(a.v,6)+'; φ = '+n(g.phi,6)+'.';
 page('Coefficiente di riduzione φ',phiTables,[
  detail,
  'Linea continua: tabella/interpolazione. Tratto tratteggiato: estrapolazione, esterna al metodo tabellare. I valori non disponibili rimangono indicati con —.'
 ],[
  eq('Snellezza e coefficiente di eccentricità',String.raw`λ=\frac{ρh}{t} ; m=\frac{6e}{t}`,'λ = '+n(s.rho,2)+' × '+n(s.h,2)+' / '+n(r.t)+' = '+n(r.lambda)+'; m ('+g.name.toLowerCase()+') = '+n(g.m,6)+'.'),
  eq(a.extrapolated?'Combinazione delle righe - STIMA':'Interpolazione lineare',a.extrapolated?String.raw`φ=φ_{a}+u(φ_{b}-φ_{a})`:String.raw`φ=φ_{a}+\frac{m-m_{a}}{m_{b}-m_{a}}(φ_{b}-φ_{a})`,
   a.extrapolated?'u = '+n(a.u,6)+'; φ risultante = '+n(g.phi,6)+(g.phi===null?' · stima non utilizzabile.':'.'):g.phi===null?'Formula non applicabile: punto o celle non disponibili.':'φ = '+n(a.low,6)+' + '+n(a.v,6)+' × ('+n(a.high,6)+' − '+n(a.low,6)+') = '+n(g.phi,6)+'.')
 ],[figure('Sezione determinante: '+g.name.toLowerCase(),S.phi(s,r,g).svg,'m = '+n(g.m,4)+'; φ = '+n(g.phi,6)+(g.estimated?' · STIMA.':'.'),.65)]);

 page('Risultati e conclusioni',[
  table('Risultati nelle tre sezioni',['Sezione','NEd [kN]','e [cm]','φ','NRd [kN]','η','Metodo'],r.sections.map(x=>[x.name,n(x.NEd),n(x.e*100,4),n(x.phi,6),n(x.NRd),n(x.eta,4),x.phi===null?'—':x.estimated?'STIMA':'Tabella'])),
  table('Controlli e stato della verifica',['Controllo','Valore / criterio','Esito'],[
   ['Snellezza',n(r.lambda)+' ≤ 20',r.lambda<=20?'Rispettato':'Non rispettato'],
   ['Eccentricità testa/base',n(r.e1*100,4)+' ≤ '+n(r.limit*100,4)+' cm',r.e1<=r.limit+1e-12?'Rispettato':'Non rispettato'],
   ['Eccentricità mezzeria',n(r.e2*100,4)+' ≤ '+n(r.limit*100,4)+' cm',r.e2<=r.limit+1e-12?'Rispettato':'Non rispettato'],
   ...r.sections.map(x=>[x.name,x.reasons.join('; ')||'φ interpolato e NEd ≤ NRd',status(x,nonSlu)])])
 ],[

  'Riferimento bibliografico: Santino Ferretti, «Strutture in muratura: teoria, progetto, interventi».',
  'Il calcolo è riferito alla parete e alle condizioni di carico descritte nella presente relazione.'
 ],[
  eq('Resistenza di progetto',String.raw`f_{d}=\frac{f}{FC·γ_{M}}`,'fd = '+n(s.fm,3)+' / ('+n(s.fc,2)+' × '+n(s.gammaM,2)+') = '+n(r.fd,6)+' MPa; A = '+n(r.A,4)+' m².'),
  eq('Capacità e rapporti - '+g.name.toLowerCase()+estimate,String.raw`N_{Rd}=φf_{d}A·1000 ; η=\frac{N_{Ed}}{N_{Rd}} ; c.s.=\frac{N_{Rd}}{N_{Ed}}`,
   'NRd = '+n(g.phi,6)+' × '+n(r.fd,6)+' × '+n(r.A,4)+' × 1000 = '+n(g.NRd)+' kN. Il fattore 1000 converte MPa × m² in kN.',
   'η = '+n(g.eta,4)+'; c.s. = '+n(g.cs,4)+'.'+(g.estimated?' Rapporti derivanti da φ estrapolato.':''))
 ]);
 return {title:String(s.title||'Verifica parete in muratura').slice(0,150),created,pages};
}
const api={build,loads};if(typeof module!=='undefined')module.exports=api;root.MuratureRelazione=api;
})(typeof window!=='undefined'?window:globalThis);
