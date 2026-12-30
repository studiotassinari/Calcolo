'use strict';
const $=id=>document.getElementById(id),fmt=(v,d=3)=>Number.isFinite(v)?v.toLocaleString('it-IT',{minimumFractionDigits:d,maximumFractionDigits:d}):'—';
const esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
let state=Murature.defaults(),lastResult=null,sourceName="",appVersion="";
const loadLabels={n1:'N₁ · Carico dall’alto',upperFloor:'Solaio superiore',nRight:'N₂d · Solaio a destra',nLeft:'N₂s · Solaio a sinistra'};
// Mantiene riconoscibile la combinazione applicata anche dopo un ritocco manuale di N.
function loadSource(key){const d=state.loadDefinitions?.[key];if(!d)return '';const r=Carichi.calculate(d);return Math.abs(state[key]-r.selected.N)<1e-8?r.label+' · A = '+fmt(r.area,3)+' m²':'Valore modificato manualmente · definizione conservata';}
function loadField(key,label,options={}){return `<div class="load-field ${options.full?'full':''}"><div class="load-input-row">${num(key,label,options)}<button type="button" data-define-load="${key}" aria-label="Definisci il carico ${esc(loadLabels[key])}">Definisci carico…</button></div><small class="load-source" data-load-source="${key}">${esc(loadSource(key))}</small></div>`;}
function activeDefinedLoads(){return Carichi.targets.filter(key=>{
 if(state.actionMode!=='node'||!state.loadDefinitions?.[key])return false;
 if(key==='n1'&&(!(state.floors===2||state.topLoadEnabled)||(state.floors===2&&state.n1Mode!=='direct')))return false;
 if(key==='upperFloor'&&(state.floors!==2||state.n1Mode!=='assembled'))return false;
 if(key==='nRight'&&(state.sides==='left'||state.rightMode!=='direct'))return false;
 if(key==='nLeft'&&(state.sides==='right'||state.leftMode!=='direct'))return false;
 return Math.abs(state[key]-Carichi.calculate(state.loadDefinitions[key]).selected.N)<1e-8;
});}
function num(key,label,options={}){return `<label class="${options.full?'full':''}">${label}<input type="number" data-key="${key}" aria-label="${esc(label)}" step="any" ${options.min!==undefined?`min="${options.min}"`:''} ${options.max!==undefined?`max="${options.max}"`:''} ${options.disabled?'disabled':''} value="${Number.isFinite(state[key])?state[key]:''}" required></label>`;}
function select(key,label,items){return `<label>${label}<select data-key="${key}" aria-label="${esc(label)}">${items.map(([v,t])=>`<option value="${v}" ${String(state[key])===String(v)?'selected':''}>${t}</option>`).join('')}</select></label>`;}
const title=(icon,t)=>`<div class="panel-title"><span class="icon" aria-hidden="true">${icon}</span><h2>${t}</h2></div>`;
function render(){
 $('projectTitle').value=state.title;$('selectedSection').value=state.selectedSection;$('extrapolatePhi').checked=state.extrapolatePhi;
 $('geometry').innerHTML=title('▥','Parete e vincoli')+`<div class="fields">${select('floors','Configurazione',[[1,'1 piano'],[2,'2 piani · N₁ attivo']])}${select('sides','Solai al nodo',[['right','Solo a destra'],['left','Solo a sinistra'],['both','Su entrambi i lati']])}${num('h','Altezza h [m]',{min:.01})}${num('t','Spessore t [cm]',{min:.1})}${num('L','Lunghezza netta L [m]',{min:.01})}${num('rho','Coefficiente di vincolo ρ',{min:.01,max:1})}</div><p class="help">ρ = 1: parete senza irrigidimenti laterali. h₀ = ρh. L è la lunghezza resistente al netto delle aperture.</p><label class="check"><input type="checkbox" data-key="selfWeight" ${state.selfWeight?'checked':''}>Aggiungi il peso proprio della parete</label><p class="help">Con la spunta: zero in testa, metà in mezzeria, intero alla base; moltiplicato per γG1.</p><div class="readout" id="geometryReadout"></div>`;
 const mat=MATERIALI.find(x=>x.id===state.material);
 $('material').innerHTML=title('▧','Muratura')+select('material','Tipologia · catalogo TA-Calcolo',[...MATERIALI.map(x=>[x.id,x.name]),['custom','Resistenza personalizzata']])+`<div class="fields" style="margin-top:12px">${select('lc','Livello di conoscenza',[['LC1','LC1 · minimo / FC 1,35'],['LC2','LC2 · medio / FC 1,20'],['LC3','LC3 · dati sperimentali'],['custom','FC personalizzato / fₖ']])}${num('fc','Fattore di confidenza FC',{min:1,disabled:state.lc!=='custom'})}${num('fm',state.lc==='custom'?'Resistenza f prima di FC [MPa]':'Resistenza fm prima di FC [MPa]',{min:.001})}${num('gammaM','Coefficiente γM',{min:1})}${num('weight','Peso specifico [kN/m³]',{min:.001,full:true})}</div><p id="materialNote" class="help">${esc(mat?.note||'Parametri personalizzati: indicare la resistenza prima di FC. Per fₖ di muratura nuova utilizzare FC = 1.')}</p><div class="readout" id="materialReadout"></div>`;
 let upper='';if(state.floors===2&&state.actionMode==='node')upper=`<h3>Carico del piano superiore</h3>${select('n1Mode','Definizione di N₁',[['direct','N₁ totale / carico selezionato'],['assembled','Solaio superiore + peso muro']])}<div class="fields" style="margin-top:12px">${state.n1Mode==='direct'?loadField('n1','N₁ [kN]',{min:0}):loadField('upperFloor','Solaio superiore [kN]',{min:0})}${num('d1','d₁ firmato [cm]')}${state.n1Mode==='assembled'?num('upperH','h muro superiore [m]',{min:.01})+num('upperT','t muro superiore [cm]',{min:.1})+num('upperL','L muro superiore [m]',{min:.01}):''}</div><p class="help">d₁ = 0: muro superiore centrato. Negativo a sinistra, positivo a destra.${state.n1Mode==='assembled'?' N₁ = Nsolaio,sup + γG1 · peso del muro superiore.':' N₁ deve già comprendere i carichi superiori e il peso del muro sovrastante.'}</p>`;
 if(state.floors===1&&state.actionMode==='node')upper=`<h3>Carico dall’alto definito dall’utente</h3><label class="check"><input type="checkbox" data-key="topLoadEnabled" ${state.topLoadEnabled?'checked':''}>Aggiungi carico dall’alto N₁</label><div class="fields">${loadField('n1','N₁ [kN]',{min:0,disabled:!state.topLoadEnabled})}${num('d1','d₁ firmato [cm]',{disabled:!state.topLoadEnabled})}</div><p class="help">N₁ totale sul tratto di parete, già combinato; d₁ = 0 per un carico centrato, positivo a destra e negativo a sinistra. Il carico memorizzato si applica solo con la spunta, anche con un piano. Nessun peso del muro superiore viene aggiunto automaticamente.</p><div class="readout" id="topLoadReadout"></div>`;
 $('loads').innerHTML=title('↓','Azioni di progetto')+select('actionMode','Dati dei carichi',[['node','Carichi sul nodo N₁, N₂'],['resultant','Risultante N ed eccentricità eₛ']])+ (state.actionMode==='resultant'?`<div class="fields" style="margin-top:12px">${num('resultN','N totale SLU [kN]',{min:.001})}${num('resultE','eₛ firmata [cm]')}</div>`:'')+upper+`<h3>Azione orizzontale e coefficienti</h3>${num('q','Pressione normale alla parete q [kN/m²]')}<p class="help">Mv = q · L · h² / 8, schema incernierato. q già allo SLU; 0 = nessuna azione orizzontale.</p><div class="fields three">${num('gammaG1','γG1',{min:.01})}${num('gammaG2','γG2',{min:.01})}${num('gammaQ','γQ',{min:.01})}</div><p class="help">Questi coefficienti si applicano solo ai carichi G₁, G₂, Q e ai pesi propri calcolati. N₁ e N₂ diretti non vengono moltiplicati.</p>`;
 $('floorFields').hidden=state.actionMode!=='node';
 const sides=state.sides==='both'?['left','right']:[state.sides];
 $('floorFields').innerHTML=`<div class="section-heading"><div><p class="eyebrow">REAZIONI DEI SOLAI</p><h2>Carichi al livello della parete</h2></div><span class="tag">d₂ = ±t/6</span></div><div class="floor-grid ${sides.length===1?'single':''}">${sides.map(floorForm).join('')}${sides.length===1?'<div class="floor-block"><h3>Da carico superficiale a risultante</h3><p class="help">N₂ = (γG1 · G₁ + γG2 · G₂ + γQ · Q) · L<sub>carico</sub> · b<sub>influenza</sub></p><p class="help">L<sub>carico</sub> è la larghezza di solaio che scarica sul maschio. b<sub>influenza</sub> è una lunghezza, ad esempio metà luce per un solaio semplicemente appoggiato. Il loro prodotto è l’area in m².</p><p class="help">La lunghezza netta resistente L della parete è indipendente dalla larghezza di solaio caricante.</p></div>':''}</div>`;
 const notes={hand:'Confronto a mano: h = 2,90 m, L = 1,70 m, t = 30 cm, N₂ ricavato da 2,80 × 0,50 m². φ è ricalcolato, non imposto a 0,36. Peso proprio escluso, come nel foglio.',book1:'Esempio 1 del libro: N = 400 kN, eₛ = 4 cm, q = 1 kN/m², fₖ = 8 MPa, FC = 1. Il libro verifica la mezzeria e arrotonda i passaggi; qui si controllano anche le estremità con precisione completa.',book2:'Esempio 2 del libro: N₁ = 120 kN, N₂s = 23,85 kN, N₂d = 19,08 kN; fₖ = 5,3 MPa, FC = 1. Risultanti riprese dal testo usando la sua conversione kgf ≈ 10 N. Il testo non moltiplica i carichi dei solai per L = 6 m: è una discrepanza dimensionale, non un modello di carico da riutilizzare. Qui i carichi sono inseriti esplicitamente come risultanti.'};
 $('presetNote').hidden=!notes[state.preset];$('presetNote').textContent=notes[state.preset]||'';
 $('phiTable').innerHTML=`<table><thead><tr><th>λ / m</th>${Murature.ms.map(x=>`<th>${fmt(x,1)}</th>`).join('')}</tr></thead><tbody>${Murature.table.map((row,i)=>`<tr><th>${Murature.lambdas[i]}</th>${row.map(x=>`<td>${fmt(x,2)}</td>`).join('')}</tr>`).join('')}</tbody></table>`;
 update();
}
function floorForm(side){const p=side==='right'?'r':'l',label=side==='right'?'destra · N₂d':'sinistra · N₂s';return `<div class="floor-block"><h3>Solaio a ${label}</h3>${select(side+'Mode','Modalità di inserimento',[['direct','Carico totale N₂ / combinazione selezionata [kN]'],['area','Da G₁, G₂, Q e area di influenza']])}<div class="fields ${state[side+'Mode']==='area'?'three':''}" style="margin-top:12px">${state[side+'Mode']==='direct'?loadField(side==='right'?'nRight':'nLeft','N₂'+(side==='right'?'d':'s')+' [kN]',{min:0,full:true}):num(p+'G1','G₁ [kN/m²]',{min:0})+num(p+'G2','G₂ [kN/m²]',{min:0})+num(p+'Q','Q [kN/m²]',{min:0})+num(p+'Length','Lcarico [m]',{min:.01})+num(p+'Width','binfluenza [m]',{min:.01})}</div>${state[side+'Mode']==='area'?`<button type="button" class="area-load-button" data-define-load="${side==='right'?'nRight':'nLeft'}">Definisci carico e combinazioni…</button>`:''}<div class="readout" id="${side}Readout"></div></div>`;}
function update(){
 document.querySelectorAll('[data-load-source]').forEach(el=>{el.textContent=loadSource(el.dataset.loadSource);});
 const defined=activeDefinedLoads(),nonSlu=defined.some(key=>state.loadDefinitions[key].combination!=='slu');
 $('loadCombinationNote').hidden=defined.length===0;
 $('loadCombinationNote').textContent=defined.map(key=>loadLabels[key]+': '+loadSource(key)).join(' · ')+(nonSlu?' — Confronto della capacità con i carichi selezionati. La scelta non costituisce una verifica SLE o sismica completa.':'');
 window.chrome?.webview?.postMessage({action:'edit',input:state,sourceName});
 try{const r=Murature.calculate(state);lastResult=r;const g=r.governing;
 $('geometryReadout').innerHTML=`<small>Area resistente / snellezza</small><b>${fmt(r.A,3)} m² <span style="font-size:16px">· λ = ${fmt(r.lambda,3)}</span></b>`;
 $('materialReadout').innerHTML=`<small>f<sub>d</sub> = f / (FC · γM)</small><b>${fmt(r.fd,4)} MPa</b><small>${fmt(state.fm,3)} / (${fmt(state.fc,2)} · ${fmt(state.gammaM,2)})</small>`;
 for(const side of ['right','left'])if($(side+'Readout')){const f=r[side];$(side+'Readout').innerHTML=`<b>N₂${side==='right'?'d':'s'} = ${fmt(f.N,3)} kN</b><small>${f.area!==null&&f.area!==undefined?`q<sub>d</sub> = ${fmt(f.qd,3)} kN/m² · area = ${fmt(f.area,3)} m²`:esc(loadSource(side==='right'?'nRight':'nLeft')||'Risultante inserita direttamente')}</small>`;}
 if($('topLoadReadout'))$('topLoadReadout').innerHTML=`<b>N₁ applicato = ${fmt(r.n1,3)} kN</b><small>${r.hasTopLoad?'Incluso in N e nel momento con d₁.':'Carico dall’alto disattivato.'}</small>`;
 const valid=r.sections.every(x=>x.valid),computable=r.sections.every(x=>x.phi!==null),geometricValid=r.sections.every(x=>x.geometricValid);
 const label=r.estimated?(computable?(geometricValid?(r.sections.every(x=>x.capacityOk)?'Stima: capacità sufficiente':'Stima: capacità insufficiente'):'Stima: limiti superati'):'Stima non utilizzabile'):r.ok?(nonSlu?'Capacità ≥ carichi selezionati':'Verifica soddisfatta'):valid?'Verifica non soddisfatta':'Limiti non rispettati';
 $('phiModeNote').textContent=state.extrapolatePhi?'Estrapolazione abilitata. Le NTC §4.5.6.2 non ammettono estrapolazioni: i risultati estesi sono stime, fuori dal metodo tabellare.':'Modalità tabellare NTC: nessuna estrapolazione. Le celle vuote restano non definite.';
 $('estimateNote').hidden=!r.estimated;$('estimateNote').textContent=r.estimated?'Calcolo con φ estrapolato: resistenze e rapporti delle sezioni indicate come «stima» sono ottenuti prolungando linearmente la tabella. Non costituiscono un esito positivo del metodo NTC §4.5.6.2.':'';
 $('summary').innerHTML=`<div class="verdict ${r.ok?'':valid?'bad':'warn'}"><span class="metric-label">PRESSOFLESSIONE FUORI PIANO</span><strong class="metric-value" style="font-size:23px">${label}</strong><span class="metric-detail">${r.estimated?'φ estrapolato · fuori dal metodo NTC':valid?`Sezione determinante: ${g.name.toLowerCase()}`:'Controllare i limiti nelle sezioni'}</span></div><div><span class="metric-label">SFRUTTAMENTO MASSIMO</span><strong class="metric-value">${fmt(g.eta===null?null:g.eta*100,1)} <small>%</small></strong><span class="metric-detail">NEd / NRd${g.estimated?' · stima':''}</span></div><div><span class="metric-label">RESISTENZA · ${g.name.toUpperCase()}</span><strong class="metric-value">${fmt(g.NRd,2)} <small>kN</small></strong><span class="metric-detail">NEd = ${fmt(g.NEd,2)} kN${g.estimated?' · NRd stimata':''}</span></div><div><span class="metric-label">RAPPORTO DI CAPACITÀ</span><strong class="metric-value">${fmt(g.cs,2)}</strong><span class="metric-detail">NRd / NEd · richiesto ≥ 1${g.estimated?' · stima':''}</span></div>`;
 $('results').innerHTML=`<table><thead><tr>${['Sezione','NEd [kN]','e [cm]','m = 6e/t','φ','NRd [kN]','NEd / NRd','NRd / NEd','Esito'].map(x=>`<th>${x}</th>`).join('')}</tr></thead><tbody>${r.sections.map(x=>`<tr class="${x.id===state.selectedSection?'active':''}"><td><b>${x.name}</b></td><td>${fmt(x.NEd,3)}</td><td>${fmt(x.e*100,3)}</td><td>${fmt(x.m,4)}</td><td>${fmt(x.phi,4)}${x.estimated?'<small class="estimate-label">stima</small>':''}</td><td>${fmt(x.NRd,3)}</td><td>${fmt(x.eta,4)}</td><td>${fmt(x.cs,3)}</td><td class="status-cell ${x.estimated?'estimated':x.ok?'good':'bad'}">${x.estimated?(x.NRd===null?'Stima non utilizzabile':!x.geometricValid?'Stima · fuori limite':x.capacityOk?'Stima · NEd ≤ NRd':'Stima · NEd > NRd'):x.ok?'Soddisfatta':x.valid?'Non soddisfatta':'Fuori limite'}${x.reasons.map(t=>`<small>${esc(t)}</small>`).join('')}</td></tr>`).join('')}</tbody></table>`;
 $('weightNote').textContent=`${state.selfWeight?'Peso proprio di progetto aggiunto: '+fmt(r.W,3)+' kN.':'Peso proprio della parete escluso: attivarlo se non già incluso nei carichi.'} Alle due estremità si conserva cautelativamente e₁ = |eₛ| + eₐ; alla base non si assume il ricentraggio. Il controllo di mezzeria usa e₂ = max(e₁/2 + |eᵥ|, eₐ).`;
 const sel=r.sections.find(x=>x.id===state.selectedSection);drawNode(r);drawPhi(r,sel);
 $('steps').innerHTML=`<div class="step"><h3>Carichi ed eccentricità</h3><p>N in testa = ${fmt(r.N,3)} kN</p><p>${state.actionMode==='node'?`N₁ = ${fmt(r.n1,3)} kN<br>N₂d = ${fmt(r.right.N,3)} kN · N₂s = ${fmt(r.left.N,3)} kN`:'Risultante N ed eₛ inserite direttamente'}</p><p>M<sub>s</sub> = ${fmt(r.moment,4)} kN m</p><p>eₛ = M<sub>s</sub> / N = <b>${fmt(r.es*100,4)} cm</b></p>${state.n1Mode==='assembled'&&state.floors===2?`<p>Peso superiore SLU = ${fmt(r.upperWeight,3)} kN</p>`:''}</div><div class="step"><h3>Eccentricità convenzionali</h3><p>eₐ = h/200 = ${fmt(r.ea*100,4)} cm</p><p>Mᵥ = q L h²/8 = ${fmt(r.Mv,4)} kN m</p><p>eᵥ = Mᵥ / N<sub>mez</sub> = ${fmt(r.ev*100,4)} cm</p><p>e₁ = |eₛ| + eₐ = ${fmt(r.e1*100,4)} cm</p><p>e₂ = max(e₁/2 + |eᵥ|; eₐ) = ${fmt(r.e2*100,4)} cm</p><p>Limite 0,33t = ${fmt(r.limit*100,3)} cm</p></div><div class="step"><h3>Resistenza · ${sel.name.toLowerCase()}</h3><p>λ = ρ h/t = ${fmt(r.lambda,4)}</p><p>m = 6e/t = ${fmt(sel.m,4)}</p><p>φ = ${fmt(sel.phi,6)}${sel.estimated?' (stima estrapolata)':''}</p><p>A = t · L = ${fmt(r.A,4)} m²</p><p>f<sub>d</sub> = f/(FC · γM) = ${fmt(r.fd,6)} MPa</p><p>NRd = φ · f<sub>d</sub> · A · 1000 = <b>${fmt(sel.NRd,3)} kN</b></p></div>`;
 $('print').disabled=false;$('save').disabled=false;MuratureWord.available(true);
 }catch(e){lastResult=null;$('estimateNote').hidden=true;$('summary').innerHTML=`<p class="error" role="alert">${esc(e.message)} Risultati sospesi.</p>`;$('results').textContent='Completare o correggere i dati di input.';$('steps').textContent='';$('weightNote').textContent='';for(const id of ['geometryReadout','materialReadout','rightReadout','leftReadout','topLoadReadout'])if($(id))$(id).textContent='—';for(const id of ['nodeDiagram','phiDiagram'])$(id).innerHTML='<div class="empty-diagram">Schema sospeso: dati incompleti o non validi.</div>';for(const id of ['nodeFormula','phiFormula','caseTag'])$(id).textContent='';$('print').disabled=true;$('save').disabled=true;MuratureWord.available(false);}
}
// UI e Word usano gli stessi schemi, senza alterare la sezione selezionata.
function drawNode(r){const d=MuratureSchemi.node(state,r);$('nodeDiagram').innerHTML=d.svg;$('nodeFormula').innerHTML=d.formula;$('caseTag').textContent=d.caseTag;}
function drawPhi(r,sel){const d=MuratureSchemi.phi(state,r,sel);$('phiDiagram').innerHTML=d.svg;$('phiFormula').innerHTML=d.formula;}
function applyMaterial(){const m=MATERIALI.find(x=>x.id===state.material);if(m&&['LC1','LC2'].includes(state.lc)){state.fm=state.lc==='LC1'?m.f[0]:(m.f[0]+m.f[1])/2;state.weight=m.w;}}
// L'applicazione è esplicita: nessun aggiornamento dello stato mentre la finestra è aperta.
 $('inputs').addEventListener('click',event=>{
 const button=event.target.closest('[data-define-load]');if(!button)return;
 const target=button.dataset.defineLoad;
 CarichiDialog.open({label:loadLabels[target],definition:Carichi.seed(state,target),onApply:definition=>{
  state=Carichi.apply(state,target,definition);render();
  $('message').textContent=loadLabels[target]+' aggiornato: '+fmt(state[target],3)+' kN · '+Carichi.calculate(definition).label;
  requestAnimationFrame(()=>document.querySelector('[data-define-load="'+target+'"]')?.focus());
 }});
});
const selectKeys=new Set(['floors','sides','material','lc','actionMode','n1Mode','rightMode','leftMode']);
document.getElementById('inputs').addEventListener('input',e=>{
 const el=e.target,k=el.dataset.key;if(!k||el.tagName==='SELECT')return;
 state[k]=el.type==='checkbox'?el.checked:el.valueAsNumber;
 if(k==='topLoadEnabled'){render();return;}
 if(k==='fm'){state.material='custom';document.querySelector('[data-key="material"]').value='custom';$('materialNote').textContent='Resistenza personalizzata prima di FC. Nessuna correzione aggiuntiva automatica.';}
 if(state.preset!=='default'){$('presetNote').textContent='Caso di confronto modificato: i valori correnti possono differire dall’esempio originale.';}
 update();
});
$('inputs').addEventListener('change',e=>{const el=e.target,k=el.dataset.key;if(!selectKeys.has(k))return;state[k]=k==='floors'?Number(el.value):el.value;
 if(k==='material'){if(state.lc==='LC3'||state.lc==='custom'){state.lc='LC1';state.fc=1.35;}applyMaterial();}
 if(k==='lc'){state.fc={LC1:1.35,LC2:1.2,LC3:1,custom:state.fc}[state.lc];if(state.lc==='LC3'||state.lc==='custom')state.material='custom';else applyMaterial();}
 render();
});
$('projectTitle').addEventListener('input',e=>{state.title=e.target.value;window.chrome?.webview?.postMessage({action:'edit',input:state,sourceName});});
$('selectedSection').addEventListener('change',e=>{state.selectedSection=e.target.value;update();});
$('extrapolatePhi').addEventListener('change',e=>{state.extrapolatePhi=e.target.checked;update();});
document.querySelectorAll('[data-preset]').forEach(b=>b.onclick=()=>{state=Murature.preset(b.dataset.preset);sourceName="";render();$('message').textContent='Caso caricato. Puoi modificare tutti i dati.';});
$('print').onclick=()=>window.print();
// Lo snapshot è costruito al clic: non esporta risultati precedenti dopo una modifica.
$('word').onclick=async()=>{
 try{await MuratureWord.send(state,{version:appVersion,sourceName});}
 catch(error){$('message').textContent='Relazione Word non creata: '+error.message;MuratureWord.available(lastResult!==null);}
};
$('save').onclick=()=>{
 try{
  Murature.calculate(state);
  const data={app:'TA-Murature-SLU',version:1,savedAt:new Date().toISOString(),catalogCommit:'bcc8924303f7e3ecf1e2c81d56d044fbc96b5933',input:state};
  const json=JSON.stringify(data,null,2);
  const name=(state.title.replace(/[^a-zA-Z0-9àèéìòù _-]/g,'').trim()||'muratura')+'.json';
  if(window.chrome?.webview){
   window.chrome.webview.postMessage({action:'save',name,json});
   return;
  }
  const url=URL.createObjectURL(new Blob([json],{type:'application/json'}));
  const a=document.createElement('a');
  a.href=url;
  a.download=name;
  a.click();
  setTimeout(()=>URL.revokeObjectURL(url),1000);
  $('message').textContent='Progetto esportato in JSON.';
 }catch(e){$('message').textContent=e.message;}
};
$('load').onchange=async e=>{const file=e.target.files[0];if(!file)return;try{const next=Murature.validateImport(JSON.parse(await file.text()));if(next.material!=='custom'&&!MATERIALI.some(x=>x.id===next.material))throw Error('Materiale non riconosciuto.');state=next;sourceName=file.name;render();$('message').textContent='Progetto aperto: '+file.name;}catch(err){$('message').textContent='File non aperto: '+err.message;}e.target.value='';};
if(window.chrome?.webview){
 const host=window.chrome.webview;
 host.addEventListener('message',e=>{
  if(typeof e.data==='string'){$('message').textContent=e.data;return;}
  if(e.data?.type==='word-result'){MuratureWord.complete();MuratureWord.available(lastResult!==null);$('message').textContent=e.data.message;return;}
  if(e.data?.type==='init'){appVersion=e.data.version||'';sourceName=e.data.sourceName||'';if(e.data.input)state={...Murature.defaults(),...e.data.input};}
  else if(e.data)state={...Murature.defaults(),...e.data};
  render();
 });
 host.postMessage({action:'ready'});
}else render();
