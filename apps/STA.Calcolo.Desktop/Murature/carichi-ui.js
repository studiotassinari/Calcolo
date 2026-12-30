/* Finestra locale di definizione del carico. Le modifiche restano in una bozza
   fino a «USA NEL CALCOLO»; chiusura ed Escape non modificano il progetto. */
(function(){
'use strict';
const fmt=(n,d=2)=>Number.isFinite(n)?n.toLocaleString('it-IT',{minimumFractionDigits:d,maximumFractionDigits:d}):'—';
const esc=s=>String(s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const dialog=document.createElement('dialog');
dialog.id='loadDialog';dialog.className='load-dialog';dialog.setAttribute('aria-labelledby','loadDialogTitle');
document.body.append(dialog);
let draft,targetLabel,onApply;
const find=id=>dialog.querySelector('#'+id);
function number(key,label,min=0){return `<label for="load-${key}">${label}<input id="load-${key}" type="number" data-load="${key}" ${key==='length'?'autofocus':''} value="${draft[key]}" min="${min}" step="any" required></label>`;}
// Nella matrice il nome accessibile identifica azione e combinazione senza duplicare le intestazioni.
function factor(key,label,min=0){return `<input id="load-${key}" type="number" data-load="${key}" aria-label="${esc(label)}" value="${draft[key]}" min="${min}" step="any" required>`;}
function open(options){
 draft={...options.definition};targetLabel=options.label;onApply=options.onApply;
 dialog.innerHTML=`<header class="load-dialog-header"><div><p>DEFINIZIONE DEL CARICO</p><h1 id="loadDialogTitle">${esc(targetLabel)}</h1></div><button type="button" data-dismiss aria-label="Chiudi senza applicare">×</button></header>
 <div class="load-dialog-body"><div class="load-editor-grid">
 <section><h3>Area di influenza</h3><div id="loadPlan" class="load-plan"></div>
 <div class="load-dimensions">${number('length','Ltot · lunghezza caricante [m]',.001)}
 <label class="check equal-width"><input type="checkbox" data-load="equal" ${draft.equal?'checked':''}>L₁ = L₂</label>
 <div><label class="check"><input type="checkbox" data-load="enabled1" ${draft.enabled1?'checked':''}>Attiva L₁</label>${number('l1','L₁ · influenza [m]',.001)}</div>
 <div><label class="check"><input type="checkbox" data-load="enabled2" ${draft.enabled2?'checked':''}>Attiva L₂</label>${number('l2','L₂ · influenza [m]',.001)}</div></div>
 <p class="help">L₁ e L₂ sono larghezze di influenza, già determinate (ad esempio metà luce). Ltot è la lunghezza caricante sul maschio, indipendente dalla lunghezza netta resistente.</p><div id="loadArea" class="load-area"></div></section>
 <section><h3>Carichi e fattori</h3><div class="fields three">${number('g1','G₁ [kPa]')}${number('g2','G₂ [kPa]')}${number('q','Qₖ [kPa]')}</div>
 <p class="help">G₁: strutturali · G₂: non strutturali · Qₖ: variabile.<br>1 kPa = 1 kN/m². Stessi carichi sulle due aree attive.</p>
 <!-- Tutti i coefficienti sono editabili; i valori iniziali conservano le combinazioni precedenti. -->
 <div class="table-scroll"><table class="load-factors"><caption>Fattori applicati ai carichi</caption><thead><tr><th scope="col">Carico</th><th scope="col">SLU · γ</th><th scope="col">SLE rara</th><th scope="col">SLE sismica</th></tr></thead><tbody>
 <tr><th scope="row">G₁</th><td>${factor('gammaG1','G₁ · SLU · γG₁',.001)}</td><td>${factor('rareG1','G₁ · SLE rara')}</td><td>${factor('seismicG1','G₁ · SLE sismica')}</td></tr>
 <tr><th scope="row">G₂</th><td>${factor('gammaG2','G₂ · SLU · γG₂',.001)}</td><td>${factor('rareG2','G₂ · SLE rara')}</td><td>${factor('seismicG2','G₂ · SLE sismica')}</td></tr>
 <tr><th scope="row">Qₖ</th><td>${factor('gammaQ','Qₖ · SLU · γQ',.001)}</td><td>${factor('rareQ','Qₖ · SLE rara')}</td><td>${factor('psi2','Qₖ · SLE sismica · ψ₂')}</td></tr></tbody></table></div>
 <label class="load-category">Categoria di Qₖ · ψ₂<select data-load="category" aria-label="Categoria di Qₖ">${Carichi.categories.map(([id,label])=>`<option value="${id}" ${draft.category===id?'selected':''}>${label}</option>`).join('')}</select></label>
 <p class="help">Valori iniziali: NTC 2018, Tab. 2.5.I e §2.5.3. Tutti i fattori sono modificabili. La rara parte da 1 / 1 / 1; la sismica da 1 / 1 / ψ₂, senza l’azione E. Modificando i fattori unitari si ottiene una combinazione personalizzata. Modificare ψ₂ imposta la categoria personalizzata.</p>
 <p class="help">La scelta trasferisce una risultante in kN. I coefficienti della verifica della parete e gli altri carichi restano quelli della schermata principale.</p></section></div>
 <section class="load-selection" aria-labelledby="loadSelectionTitle"><h3 id="loadSelectionTitle">Carico da usare nel calcolo <small>Seleziona una sola combinazione</small></h3><div class="load-combinations">${['rare','seismic','slu'].map(key=>`<label class="load-combination" data-combination-card="${key}"><input type="checkbox" data-combination="${key}" aria-label="Usa ${esc(Carichi.labels[key])}" ${draft.combination===key?'checked':''}><span><b>${key==='seismic'?'SLE sismica':Carichi.labels[key]}</b><strong id="loadValue-${key}"></strong><small id="loadFormula-${key}"></small></span></label>`).join('')}</div></section>
 <p id="loadError" class="load-error" role="alert" hidden></p></div>
 <footer class="load-dialog-footer"><div id="loadChoice" role="status" aria-live="polite"></div><button type="button" id="applyDefinedLoad">USA NEL CALCOLO</button><button type="button" class="load-cancel" data-dismiss>Annulla</button></footer>`;
 refresh();dialog.showModal();
}
function refresh(){
 const field=key=>dialog.querySelector(`[data-load="${key}"]`);
 field('l1').disabled=!draft.enabled1;field('l2').disabled=!draft.enabled2||draft.equal;
 field('equal').disabled=!draft.enabled1||!draft.enabled2;field('equal').checked=draft.equal;
 if(draft.equal){draft.l2=draft.l1;field('l2').value=Number.isFinite(draft.l2)?draft.l2:'';}
 field('category').value=draft.category;field('psi2').max=1;
 for(const key of Object.keys(Carichi.labels)){
  dialog.querySelector(`[data-combination="${key}"]`).checked=key===draft.combination;
  dialog.querySelector(`[data-combination-card="${key}"]`).classList.toggle('selected',key===draft.combination);
 }
 drawPlan();
 try{
  const result=Carichi.calculate(draft);
  find('loadArea').textContent=`A = Ltot × (L₁ attiva + L₂ attiva) = ${fmt(result.area,3)} m²`;
  for(const [key,c] of Object.entries(result.combinations)){
   find('loadValue-'+key).textContent=fmt(c.N,3)+' kN';
   find('loadFormula-'+key).textContent=`(${c.factors.map((f,i)=>fmt(f)+' × '+['G₁','G₂','Qₖ'][i]).join(' + ')}) × A`;
  }
  find('loadChoice').textContent=`${targetLabel} ← ${fmt(result.selected.N,3)} kN · ${result.label}`;
  find('applyDefinedLoad').disabled=false;find('loadError').hidden=true;
 }catch(error){
  find('loadArea').textContent='Area in attesa di dati validi.';
  for(const key of Object.keys(Carichi.labels)){find('loadValue-'+key).textContent='— kN';find('loadFormula-'+key).textContent='';}
  find('loadChoice').textContent='Completa i dati per applicare il carico.';
  find('loadError').textContent=error.message;find('loadError').hidden=false;find('applyDefinedLoad').disabled=true;
 }
}
function drawPlan(){
 const a=draft.enabled1?draft.l1:0,b=draft.enabled2?draft.l2:0;
 if(![draft.length,a,b].every(Number.isFinite)||draft.length<=0||a<0||b<0){find('loadPlan').textContent='Completa le dimensioni per aggiornare la planimetria.';return;}
 const scale=Math.min(320/draft.length,160/Math.max(a+b,.01)),w=draft.length*scale,x=(440-w)/2,y=42,wallY=y+a*scale,h=18;
 const rect=(top,height,color)=>`<rect x="${x}" y="${top}" width="${w}" height="${height}" fill="${color}" stroke="#135F6E"/>`;
 const text=(xx,yy,s,extra='')=>`<text x="${xx}" y="${yy}" ${extra}>${s}</text>`;
 const dim=(start,end,label)=>`<path d="M${x+w+12},${start} h12 m-6,0 V${end} m-6,0 h12" stroke="#135F6E" fill="none"/>${text(x+w+28,(start+end)/2+4,label)}`;
 let svg=`<svg viewBox="0 0 550 250" role="img" aria-label="Planimetria dell’area di influenza del carico"><defs><pattern id="loadWallHatch" width="9" height="9" patternUnits="userSpaceOnUse"><path d="M0 9L9 0" stroke="#b6c4cd"/></pattern></defs>`;
 if(draft.enabled1)svg+=rect(y,a*scale,'#E6F1F1')+dim(y,wallY,`L₁ = ${fmt(a)} m`);
 else svg+=text(220,wallY-12,'L₁ disattivata','text-anchor="middle" class="inactive"');
 if(draft.enabled2)svg+=rect(wallY+h,b*scale,'#EFF4F9')+dim(wallY+h,wallY+h+b*scale,`L₂ = ${fmt(b)} m`);
 else svg+=text(220,wallY+h+22,'L₂ disattivata','text-anchor="middle" class="inactive"');
 svg+=`<rect x="${x}" y="${wallY}" width="${w}" height="${h}" fill="url(#loadWallHatch)" stroke="#192845" stroke-width="2"/>`+text(220,wallY+13,'MASCHIO','text-anchor="middle" class="wall-label"');
 svg+=`<path d="M${x},20 v12 m0,-6 H${x+w} m0,-6 v12" stroke="#192845" fill="none"/>`+text(220,16,`Ltot = ${fmt(draft.length)} m`,'text-anchor="middle"');
 // Frecce di trasferimento solo nelle porzioni attive, coerenti con le larghezze disegnate.
 for(const [enabled,start,end] of [[draft.enabled1,y+4,wallY-5],[draft.enabled2,wallY+h+b*scale-4,wallY+h+5]]){
  if(enabled&&Math.abs(start-end)>20){const sign=end>start?1:-1;svg+=`<path d="M220,${start} V${end} m-5,${-sign*7} l5,${sign*7} l5,${-sign*7}" stroke="#135F6E" stroke-width="2" fill="none"/>`;}
 }
 find('loadPlan').innerHTML=svg+'</svg>';
}
dialog.addEventListener('input',event=>{
 const el=event.target,key=el.dataset.load;if(!key||el.tagName==='SELECT')return;
 draft[key]=el.type==='checkbox'?el.checked:el.valueAsNumber;
 if((key==='enabled1'||key==='enabled2')&&(!draft.enabled1||!draft.enabled2))draft.equal=false;
 if(key==='psi2')draft.category='custom';refresh();
});
dialog.addEventListener('change',event=>{
 const el=event.target;
 if(el.dataset.combination){draft.combination=el.dataset.combination;refresh();}
 if(el.dataset.load==='category'){
  draft.category=el.value;const psi=Carichi.categories.find(x=>x[0]===el.value)[2];
  if(psi!==null){draft.psi2=psi;dialog.querySelector('[data-load="psi2"]').value=psi;}refresh();
 }
});
dialog.addEventListener('click',event=>{
 if(event.target.closest('[data-dismiss]'))dialog.close();
 if(event.target.id==='applyDefinedLoad'){
  try{const clean=Carichi.validate(draft);Carichi.calculate(clean);onApply(clean);dialog.close();}
  catch(error){find('loadError').textContent=error.message;find('loadError').hidden=false;}
 }
});
window.CarichiDialog={open};
})();
