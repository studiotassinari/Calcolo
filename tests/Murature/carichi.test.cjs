// Controlli dimensionali, combinazioni e applicazione al motore della parete.
const {test}=require('node:test'),assert=require('node:assert/strict');
const C=require('../../apps/STA.Calcolo.Desktop/Murature/carichi.js');
const M=require('../../apps/STA.Calcolo.Desktop/Murature/calcolo.js');
const close=(actual,expected)=>assert.ok(Math.abs(actual-expected)<1e-9,`${actual} != ${expected}`);
const definition=over=>({...C.defaults(),...over});
const project=input=>({app:'TA-Murature-SLU',version:1,input});
test('Schema: 4 m × (2 + 3) m, G1 2.5 / G2 2 / Q 2 kPa',()=>{
 const r=C.calculate(definition({length:4,l1:2,l2:3,enabled2:true}));
 close(r.area,20);close(r.combinations.slu.qd,9.25);close(r.combinations.slu.N,185);
 close(r.combinations.rare.N,130);close(r.combinations.seismic.N,102);close(r.selected.N,185);
});
test('Due lati, singoli lati e nessun lato attivo',()=>{
 for(const [enabled1,enabled2,area] of [[true,true,20],[true,false,8],[false,true,12],[false,false,0]]){
  close(C.calculate(definition({length:4,l1:2,l2:3,enabled1,enabled2})).area,area);
 }
});
test('L1 = L2 raddoppia la sola area; nessun dimezzamento implicito delle larghezze',()=>{
 const r=C.calculate(definition({length:4,l1:2,l2:2,enabled2:true,equal:true}));close(r.area,16);close(r.selected.N,148);
 assert.throws(()=>C.calculate(definition({equal:true})),/entrambi/);
 assert.throws(()=>C.calculate(definition({enabled2:true,equal:true,l2:2})),/uguali/);
});
test('SLU iniziale e selezione delle altre combinazioni',()=>{
 assert.equal(C.defaults().combination,'slu');
 close(C.calculate(definition({combination:'rare'})).selected.N,9.1);
 close(C.calculate(definition({combination:'seismic'})).selected.N,7.14);
});
test('Fattori SLU modificabili, rara invariata, psi2 dipendente dalla categoria',()=>{
 const d=definition({gammaG1:1,gammaG2:1,gammaQ:1,category:'E',psi2:.8}),r=C.calculate(d);
 close(r.combinations.slu.N,9.1);close(r.combinations.rare.N,9.1);close(r.combinations.seismic.N,8.54);
 close(C.calculate({...d,category:'H',psi2:0}).combinations.seismic.N,6.3);
 assert.throws(()=>C.calculate({...d,psi2:.3}),/coerente/);
 close(C.calculate({...d,category:'custom',psi2:.5}).combinations.seismic.N,7.7);
});
test('Tutti i fattori SLE concorrono alla risultante senza influire sullo SLU',()=>{
 const d=definition({length:4,l1:2,l2:3,enabled2:true,rareG1:.8,rareG2:.9,rareQ:.7,seismicG1:1.1,seismicG2:.8}),r=C.calculate(d);
 close(r.combinations.slu.N,185);close(r.combinations.rare.N,104);close(r.combinations.seismic.N,99);
 assert.match(C.calculate({...d,combination:'rare'}).label,/personalizzata/);
 assert.match(C.calculate({...d,combination:'seismic'}).label,/personalizzata/);
});
test('I cinque nuovi fattori accettano zero, rifiutano dati non numerici e persistono nel progetto',()=>{
 for(const key of ['rareG1','rareG2','rareQ','seismicG1','seismicG2']){
  const d=definition({[key]:0}),s=C.apply(M.defaults(),'nRight',d);
  assert.equal(M.validateImport(JSON.parse(JSON.stringify(project(s)))).loadDefinitions.nRight[key],0);
  for(const value of [-1,NaN,null,'1'])assert.throws(()=>C.calculate({...d,[key]:value}));
 }
 const d=definition({rareG1:.8,rareG2:.9,rareQ:.7,combination:'rare'}),s=C.apply(M.defaults(),'nRight',d);
 close(M.calculate(M.validateImport(JSON.parse(JSON.stringify(project(s))))).N,7.28);
});
test('Definizioni precedenti: migrazione dei fattori unitari senza cambiare carichi o oggetto originale',()=>{
 const old=definition({combination:'rare'});
 for(const key of ['rareG1','rareG2','rareQ','seismicG1','seismicG2'])delete old[key];
 close(C.calculate(old).selected.N,9.1);assert.equal(old.rareG1,undefined);
 const s={...M.defaults(),nRight:9.1,loadDefinitions:{nRight:old}},imported=M.validateImport(project(s));
 assert.equal(imported.loadDefinitions.nRight.rareG1,1);close(M.calculate(imported).N,9.1);
});
test('Valori vuoti, negativi, fuori intervallo e overflow sono rifiutati',()=>{
 for(const change of [{length:0},{l1:0},{g1:-1},{q:NaN},{psi2:1.1},{gammaG1:0},{combination:'bad'},{category:'bad'},{enabled1:'true'},{length:1e308,l1:1e308}])assert.throws(()=>C.calculate(definition(change)));
});
test('N2 applicato come risultante, senza applicare di nuovo gamma; lato opposto conservato',()=>{
 const original={...M.defaults(),sides:'both'},next=C.apply(original,'nRight',definition({combination:'rare'}));
 close(next.nRight,9.1);assert.equal(next.rightMode,'direct');close(next.nLeft,10);
 close(M.calculate(next).N,19.1);close(M.calculate({...next,gammaG1:4,gammaG2:5,gammaQ:6}).N,19.1);
 close(original.nRight,10);assert.deepEqual(original.loadDefinitions,{});
});
test('N1 viene attivato anche con un piano, mantiene d1 e aggiorna N ed eccentricita',()=>{
 const next=C.apply({...M.defaults(),d1:2},'n1',definition());
 assert.equal(next.topLoadEnabled,true);assert.equal(next.floors,1);close(next.d1,2);
 const r=M.calculate(next);close(r.n1,12.95);close(r.N,22.95);close(r.es,(12.95*.02+10*.05)/22.95);
});
test('Solaio superiore aggiornato senza raddoppiare il peso del muro',()=>{
 const next=C.apply({...M.defaults(),floors:2,n1Mode:'assembled'},'upperFloor',definition({combination:'seismic'}));
 assert.equal(next.n1Mode,'assembled');const r=M.calculate(next);close(r.upperWeight,35.802);close(r.n1,7.14+35.802);
});
test('Conversione del vecchio carico da area preserva il suo SLU',()=>{
 const state=M.preset('hand'),d=C.seed(state,'nRight'),next=C.apply(state,'nRight',d);
 close(M.calculate(next).right.N,8.4);close(d.g1,1.5);close(d.q,1.2);close(d.l1,.5);assert.equal(d.enabled2,false);
});
test('Definizioni indipendenti e bozza non condivisa con il progetto',()=>{
 let next=C.apply(M.defaults(),'nRight',definition());
 next=C.apply(next,'n1',definition({length:3,combination:'rare'}));
 close(next.nRight,12.95);close(next.n1,9.75);
 const draft=C.seed(next,'nRight');draft.g1=99;close(next.loadDefinitions.nRight.g1,2.5);
});
test('Ritorno alla modalita area: i dati correnti prevalgono sulla definizione conservata',()=>{
 const state={...C.apply(M.defaults(),'nRight',definition()),rightMode:'area',rG1:3,rLength:4,rWidth:2};
 const d=C.seed(state,'nRight');close(d.g1,3);close(d.length,4);close(d.l1,2);
 close(M.calculate(C.apply(state,'nRight',d)).right.N,M.calculate(state).right.N);
});
test('Salvataggio e riapertura di tutti i target conserva definizioni e risultati',()=>{
 let state={...M.defaults(),floors:2,sides:'both'};
 for(const target of C.targets)state=C.apply(state,target,definition());
 const imported=M.validateImport(JSON.parse(JSON.stringify(project(state))));
 assert.deepEqual(imported,state);assert.deepEqual(M.calculate(imported),M.calculate(state));
});
test('Compatibilita con progetti anteriori e import malformati rifiutati',()=>{
 const old=M.defaults();delete old.loadDefinitions;const restored=M.validateImport(project(old));
 assert.deepEqual(restored.loadDefinitions,{});close(M.calculate(restored).N,10);
 for(const value of [null,[],{unknown:C.defaults()},{n1:{...C.defaults(),length:'4'}},{n1:{...C.defaults(),combination:'bad'}}])assert.throws(()=>M.validateImport(project({...M.defaults(),loadDefinitions:value})));
});
