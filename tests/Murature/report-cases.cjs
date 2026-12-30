/* Casi di regressione anonimi: comprendono il campo tabellare, le stime e le diverse provenienze dei carichi. */
const M=require('../../apps/STA.Calcolo.Desktop/Murature/calcolo.js');
const C=require('../../apps/STA.Calcolo.Desktop/Murature/carichi.js');
const defaults=M.defaults;
function cases(){
 const defined=C.apply(defaults(),'nRight',C.defaults());
 let thin={...defaults(),h:2.46,t:15,L:5,nRight:40,selfWeight:true,extrapolatePhi:true};
 thin=C.apply(thin,'n1',{...C.defaults(),length:2.7,l1:2.1,l2:1.8,enabled2:true,g1:1.5,g2:.5,q:0,category:'snowLow',psi2:0});
 let two={...defaults(),floors:2,sides:'both',n1Mode:'assembled',selfWeight:true};
 for(const key of ['upperFloor','nRight','nLeft'])two=C.apply(two,key,{...C.defaults(),length:3,enabled2:true});
 return {default:defaults(),defined,thin,tabularMissing:{...thin,extrapolatePhi:false},manual:{...defined,nRight:73},
  legacyArea:M.preset('hand'),resultant:M.preset('book1'),twoSides:M.preset('book2'),assembled:two,
  nonSlu:C.apply(defaults(),'nRight',{...C.defaults(),combination:'rare',rareG1:.8}),
  failed:{...defaults(),nRight:1000},outside:{...defaults(),h:7,extrapolatePhi:true},
  dormant:{...defined,sides:'left'},signed:{...defaults(),sides:'left',floors:2,n1:22,d1:-3,q:-1}};
}
module.exports={cases};
