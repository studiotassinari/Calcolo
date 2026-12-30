const {test}=require('node:test');const assert=require('node:assert/strict');
const M=require('../../apps/STA.Calcolo.Desktop/Murature/calcolo.js');
const R=require('../../apps/STA.Calcolo.Desktop/Murature/relazione.js');
const S=require('../../apps/STA.Calcolo.Desktop/Murature/schemi.js');
const {cases}=require('./report-cases.cjs');
const text=d=>JSON.stringify(d);
test('Relazione: tutte le sezioni, numeri coerenti col motore, schema determinante e snapshot immutato',()=>{
 for(const [name,state]of Object.entries(cases())){
  const before=JSON.stringify(state),calc=M.calculate(state),doc=R.build(state,{created:'2026-12-30T12:00:00Z'});
  assert.equal(JSON.stringify(state),before,name);
  const last=doc.pages.at(-1),rows=last.tables[0].rows;
  for(let i=0;i<3;i++){
   const section=calc.sections[i];assert.equal(rows[i][0],section.name);
   assert.equal(rows[i][1],section.NEd.toLocaleString('it-IT',{minimumFractionDigits:3,maximumFractionDigits:3}));
   assert.equal(rows[i][6],section.phi===null?'—':section.estimated?'STIMA':'Tabella');
  }
  assert.ok(doc.pages.some(p=>p.figures.some(f=>f.svg.includes(calc.governing.name))));
  assert.ok(!text(doc).includes('NaN'));assert.ok(!text(doc).includes('undefined'));
 }
});
test('Relazione stima: cinque pagine, N1 da area, N2 diretto, nessun esito tabellare complessivo positivo',()=>{
 const doc=R.build(cases().thin),summary=doc.pages[0].tables.at(-1).rows;
 assert.equal(doc.pages.length,5);assert.match(summary.at(-1)[1],/NON ATTESTABILE/);
 assert.ok(text(doc).includes('28,431'));assert.ok(text(doc).includes('131,299'));assert.ok(text(doc).includes('111,604'));
 assert.ok(doc.pages[1].notes.some(x=>x.includes('40,000 kN: inserimento diretto')));
 assert.ok(doc.pages[1].figures[0].svg.includes('L₂ = 1,80 m'));
 assert.ok(doc.pages.some(p=>p.figures.some(f=>f.svg.includes('stroke-dasharray="5 4"'))));
});
test('Relazione: definizioni inattive o superate non generano aree fittizie',()=>{
 for(const key of ['manual','dormant']){
  const state=cases()[key],doc=R.build(state);
  assert.equal(doc.pages.filter(p=>p.title.includes('Definizione del carico')).length,0);
 }
 assert.match(text(R.build(cases().manual)),/73,000/);
 assert.match(text(R.build(cases().legacyArea)),/8,400/);
});
test('Relazione: due piani composti, risultante imposta e SLE conservano la propria semantica',()=>{
 assert.equal(R.build(cases().assembled).pages.filter(p=>p.title.includes('Definizione del carico')).length,3);
 assert.match(text(R.build(cases().assembled)),/peso muro superiore/);
 assert.match(text(R.build(cases().resultant)),/Risultante imposta/);
 const doc=R.build(cases().nonSlu);assert.match(text(doc),/CAPACITÀ ≥ CARICHI SELEZIONATI/);
 assert.ok(!text(doc).includes('VERIFICA SODDISFATTA'));assert.ok(!doc.pages.at(-1).tables[1].rows.some(row=>row[2]==='Verificata'));
});
test('Relazione: correzioni editoriali, libro di Ferretti e assenza di riferimenti tecnici interni',()=>{
 const doc=R.build(cases().thin);assert.match(text(doc),/Santino Ferretti/);assert.match(text(doc),/Strutture in muratura: teoria, progetto, interventi/);
 for(const forbidden of ['Scansioni','commit','bcc8924','pp. 36','La sezione numericamente determinante','La relazione usa i dati del file'])assert.ok(!text(doc).includes(forbidden),forbidden);
});
test('Schemi puri: simmetria, planimetria disattivata e rifiuto dei dati non validi',()=>{
 const s=cases().signed,r=M.calculate(s);assert.match(S.node(s,r).svg,/N₂s/);assert.match(S.node(s,r).formula,/−/);
 assert.equal(S.plan({length:NaN}), '');
 assert.throws(()=>R.build({...M.defaults(),t:0}));
 const a=R.build(M.defaults());const b=R.build({...M.defaults(),nRight:50});assert.notEqual(text(a),text(b));
});
