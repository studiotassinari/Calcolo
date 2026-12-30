/* Definizione delle risultanti: lunghezze in m, carichi in kN/m², forze in kN.
   L1 e L2 sono larghezze di influenza già determinate, non luci da dimezzare.
   NTC 2018 §2.5.3: una sola azione variabile; la sismica considera qui solo G + ψ2 Q. */
(function(root){
'use strict';
const targets=['n1','upperFloor','nRight','nLeft'];
const labels={slu:'SLU',rare:'SLE rara',seismic:'SLE sismica · quota gravitazionale'};
// Tabella 2.5.I. Per coperture praticabili o usi speciali è disponibile il valore personalizzato.
const categories=[
 ['A','A · Residenziale',.3],['B','B · Uffici',.3],
 ['C','C · Affollamento',.6],['D','D · Commercio',.6],
 ['E','E · Archivi, magazzini, industria',.8],
 ['F','F · Veicoli ≤ 30 kN',.6],['G','G · Veicoli > 30 kN',.3],
 ['H','H · Copertura per manutenzione',0],
 ['snowLow','Neve · quota ≤ 1000 m',0],['snowHigh','Neve · quota > 1000 m',.2],
 ['custom','ψ₂ personalizzato / altri usi',null]
];
function defaults(){return {length:2.8,l1:.5,l2:.5,enabled1:true,enabled2:false,equal:false,
 g1:2.5,g2:2,q:2,gammaG1:1.3,gammaG2:1.5,gammaQ:1.5,
 rareG1:1,rareG2:1,rareQ:1,seismicG1:1,seismicG2:1,category:'A',psi2:.3,combination:'slu'};}
function validate(d){
 if(!d||Array.isArray(d)||typeof d!=='object')throw Error('Definizione del carico non valida.');
 const clean={},base=defaults();
 // I progetti creati prima dei fattori SLE editabili conservano i precedenti valori unitari.
 const optional=['rareG1','rareG2','rareQ','seismicG1','seismicG2'];
 for(const key of Object.keys(base)){
  if(!Object.hasOwn(d,key)&&optional.includes(key)){clean[key]=1;continue;}
  if(typeof d[key]!==typeof base[key])throw Error('Dato del carico non valido: '+key);
  clean[key]=d[key];
  if(typeof base[key]==='number'&&(!Number.isFinite(d[key])||d[key]<0))throw Error('Inserire un valore finito e non negativo: '+key);
 }
 if(d.length<=0)throw Error('Ltot deve essere maggiore di zero.');
 if((d.enabled1&&d.l1<=0)||(d.enabled2&&d.l2<=0))throw Error('Le larghezze attive devono essere maggiori di zero.');
 if(d.equal&&(!d.enabled1||!d.enabled2||d.l1!==d.l2))throw Error('L₁ = L₂ richiede entrambi i lati attivi e larghezze uguali.');
 if(!Object.hasOwn(labels,d.combination))throw Error('Combinazione del carico non valida.');
 const category=categories.find(x=>x[0]===d.category);
 if(!category||d.psi2>1||(category[2]!==null&&d.psi2!==category[2]))throw Error('ψ₂ non coerente con la categoria selezionata.');
 for(const key of ['gammaG1','gammaG2','gammaQ'])if(d[key]<=0)throw Error('I coefficienti SLU devono essere maggiori di zero.');
 return clean;
}
function calculate(input){
 const d=validate(input),width=(d.enabled1?d.l1:0)+(d.enabled2?d.l2:0),area=d.length*width;
 // Ogni colonna usa i propri fattori, senza modificare le altre combinazioni.
 const factors={slu:[d.gammaG1,d.gammaG2,d.gammaQ],rare:[d.rareG1,d.rareG2,d.rareQ],seismic:[d.seismicG1,d.seismicG2,d.psi2]};
 const combinations={};
 for(const [key,f] of Object.entries(factors)){
  const qd=d.g1*f[0]+d.g2*f[1]+d.q*f[2],N=area*qd;
  if(!Number.isFinite(N)||!Number.isFinite(qd))throw Error('Carico fuori dal campo numerico.');
  combinations[key]={qd,N,factors:f};
 }
 const customized=d.combination==='rare'?factors.rare.some(x=>x!==1):d.combination==='seismic'&&(d.seismicG1!==1||d.seismicG2!==1);
 return {area,width,combinations,selected:combinations[d.combination],label:labels[d.combination]+(customized?' · personalizzata':'')};
}
function validateDefinitions(value){
 if(!value||Array.isArray(value)||typeof value!=='object')throw Error('Archivio delle definizioni dei carichi non valido.');
 const clean={};
 for(const key of Object.keys(value)){
  if(!targets.includes(key))throw Error('Destinazione del carico non riconosciuta.');
  clean[key]=validate(value[key]);calculate(clean[key]);
 }
 return clean;
}
function seed(state,target){
 if(!targets.includes(target))throw Error('Destinazione del carico non riconosciuta.');
 const side=target==='nRight'?'right':target==='nLeft'?'left':null,p=side==='right'?'r':'l';
 // Se l'utente è tornato alla modalità area, prevalgono i dati superficiali correnti.
 if(state.loadDefinitions?.[target]&&(!side||state[side+'Mode']!=='area'))return validate(state.loadDefinitions[target]);
 const d=defaults();
 d.length=side?state[p+'Length']:state.L;
 if(side){d.l1=state[p+'Width'];d.l2=d.l1;}
 for(const key of ['gammaG1','gammaG2','gammaQ'])d[key]=state[key];
 // Conserva i dati di un solaio già definito mediante carico superficiale.
 if(side&&state[side+'Mode']==='area'){d.g1=state[p+'G1'];d.g2=state[p+'G2'];d.q=state[p+'Q'];}
 return d;
}
function apply(state,target,input){
 if(!targets.includes(target))throw Error('Destinazione del carico non riconosciuta.');
 const d=validate(input),N=calculate(d).selected.N;
 const next={...state,[target]:N,loadDefinitions:{...state.loadDefinitions,[target]:d}};
 // La risultante è già combinata: il motore della parete la riceve senza applicare di nuovo γ.
 if(target==='nRight')next.rightMode='direct';
 if(target==='nLeft')next.leftMode='direct';
 if(target==='n1'){next.topLoadEnabled=true;next.n1Mode='direct';}
 return next;
}
const api={targets,labels,categories,defaults,validate,calculate,validateDefinitions,seed,apply};
if(typeof module!=='undefined')module.exports=api;root.Carichi=api;
})(typeof window!=='undefined'?window:globalThis);
