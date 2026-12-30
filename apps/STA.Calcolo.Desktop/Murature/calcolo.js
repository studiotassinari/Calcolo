(function(root){'use strict';
// Metodo del §4.1 delle scansioni, pp. 36–41 e 44–48; NTC 2018 §4.5.6.2.
// Unità interne: m, kN, MPa; le risultanti dirette sono già combinate e non vengono amplificate.
const Loads=typeof module!=='undefined'?require('./carichi.js'):root.Carichi;
const lambdas=[0,5,10,15,20], ms=[0,.5,1,1.5,2];
const table=[[1,.74,.59,.44,.33],[.97,.71,.55,.39,.27],[.86,.61,.45,.27,.16],[.69,.48,.32,.17,null],[.53,.36,.23,null,null]];
const near=(a,b)=>Math.abs(a-b)<1e-10;
function bracket(axis,x){const exact=axis.findIndex(v=>near(v,x));if(exact>=0)return [exact,exact];const hi=axis.findIndex(v=>v>x);return hi>0?[hi-1,hi]:null;}
function phiTabular(lambda,m){
 if(!Number.isFinite(lambda)||!Number.isFinite(m)||lambda<0||lambda>20||m<0||m>2)return {value:null,reason:'λ o m fuori dalla tabella: estrapolazione non ammessa.'};
 const li=bracket(lambdas,lambda),mi=bracket(ms,m);if(!li||!mi)return {value:null,reason:'Punto fuori dalla tabella.'};
 const [i,j]=li,[a,b]=mi;const corners=[table[i][a],table[i][b],table[j][a],table[j][b]];
 if(corners.some(v=>v===null))return {value:null,reason:'Cella tabellare incompleta: interpolazione non disponibile.'};
 const u=i===j?0:(lambda-lambdas[i])/(lambdas[j]-lambdas[i]);
 const v=a===b?0:(m-ms[a])/(ms[b]-ms[a]);
 const low=table[i][a]+u*(table[j][a]-table[i][a]);
 const high=table[i][b]+u*(table[j][b]-table[i][b]);
 return {value:low+v*(high-low),lambdaBounds:[lambdas[i],lambdas[j]],mBounds:[ms[a],ms[b]],low,high,u,v};
}
// Stima opzionale: prolungamento dell'ultimo tratto disponibile in m per ogni
// riga, poi interpolazione in lambda (ultimo intervallo se lambda supera 20).
// La tabella originale e l'esito del metodo NTC restano distinti dalla stima.
function phi(lambda,m,{extrapolate=false}={}){
 const tabular={...phiTabular(lambda,m),extrapolated:false};
 if(tabular.value!==null||!extrapolate||!Number.isFinite(lambda)||!Number.isFinite(m)||lambda<0||m<0)return tabular;
 const [i,j]=bracket(lambdas,lambda)||[lambdas.length-2,lambdas.length-1];
 const rows=[...new Set([i,j])].map(index=>{
  const axis=ms.filter((_,k)=>table[index][k]!==null);
  const [a,b]=bracket(axis,m)||[axis.length-2,axis.length-1];
  const low=table[index][a],high=table[index][b],v=a===b?0:(m-axis[a])/(axis[b]-axis[a]);
  return {lambda:lambdas[index],mBounds:[axis[a],axis[b]],low,high,v,value:low+v*(high-low),extrapolated:m>axis[axis.length-1]};
 });
 const u=i===j?0:(lambda-lambdas[i])/(lambdas[j]-lambdas[i]);
 const rawValue=rows[0].value+u*(rows[rows.length-1].value-rows[0].value);
 const result={value:rawValue,rawValue,extrapolated:true,lambdaBounds:[lambdas[i],lambdas[j]],u,rows};
 if(!Number.isFinite(rawValue)||rawValue<=0||rawValue>1)return {...result,value:null,reason:'Estrapolazione non utilizzabile: φ deve essere finito e compreso tra 0 (escluso) e 1.'};
 return result;
}
function defaults(){return {
 version:1,title:'Verifica parete in muratura',floors:1,sides:'right',h:3,t:30,L:1.7,rho:1,
 material:'mattoni-calce',lc:'LC1',fm:2.6,fc:1.35,gammaM:3,weight:18,
 actionMode:'node',n1Mode:'direct',n1:10,d1:0,topLoadEnabled:false,upperH:3,upperT:30,upperL:1.7,upperFloor:10,
 rightMode:'direct',leftMode:'direct',nRight:10,nLeft:10,
 rG1:1.5,rG2:1.5,rQ:1.2,rLength:2.8,rWidth:.5,lG1:1.5,lG2:1.5,lQ:1.2,lLength:2.8,lWidth:.5,
 gammaG1:1.3,gammaG2:1.5,gammaQ:1.5,selfWeight:false,q:0,resultN:10,resultE:5,selectedSection:'top',preset:'default',extrapolatePhi:false,loadDefinitions:{}
 };}
function positive(v,label){if(!Number.isFinite(v)||v<=0)throw Error(label+': inserire un valore positivo.');}
function nonnegative(v,label){if(!Number.isFinite(v)||v<0)throw Error(label+': inserire un valore maggiore o uguale a zero.');}
function floorLoad(s,side){const right=side==='right',p=right?'r':'l';
 if(s[side+'Mode']==='direct'){const n=s[right?'nRight':'nLeft'];nonnegative(n,'Carico solaio');return {N:n,area:null,qd:null};}
 for(const k of ['G1','G2','Q'])nonnegative(s[p+k],p+k);
 for(const k of ['Length','Width'])positive(s[p+k],'Dimensione area di influenza');
 for(const k of ['gammaG1','gammaG2','gammaQ'])positive(s[k],k);
 const qd=s[p+'G1']*s.gammaG1+s[p+'G2']*s.gammaG2+s[p+'Q']*s.gammaQ;
 const area=s[p+'Length']*s[p+'Width'];return {N:qd*area,area,qd};
}
function calculate(s){
 if(s.extrapolatePhi!==undefined&&typeof s.extrapolatePhi!=='boolean')throw Error('Modalità di estrapolazione non valida.');
 if(s.topLoadEnabled!==undefined&&typeof s.topLoadEnabled!=='boolean')throw Error('Attivazione del carico dall’alto non valida.');
 for(const k of ['h','t','L','rho','fm','fc','gammaM'])positive(s[k],k);
 positive(s.weight,'Peso specifico della muratura');
 if(s.rho>1)throw Error('ρ deve essere compreso tra 0 e 1.');
 if(s.fc<1||s.gammaM<1)throw Error('FC e γM non possono essere minori di 1.');
 if(![1,2].includes(s.floors))throw Error('Numero di piani non valido.');
 if(!['right','left','both'].includes(s.sides))throw Error('Configurazione solai non valida.');
 if(!['node','resultant'].includes(s.actionMode)||!['direct','assembled'].includes(s.n1Mode)||!['direct','area'].includes(s.rightMode)||!['direct','area'].includes(s.leftMode))throw Error('Modalità di carico non valida.');
 if(!Number.isFinite(s.q))throw Error('Pressione orizzontale non valida.');
 const t=s.t/100,A=t*s.L,lambda=s.rho*s.h/t,ea=s.h/200,fd=s.fm/s.fc/s.gammaM;
 const hasTopLoad=s.actionMode==='node'&&(s.floors===2||s.topLoadEnabled===true);
 let n1=0,right={N:0},left={N:0},N,es,moment,upperWeight=0;
 if(s.actionMode==='resultant'){positive(s.resultN,'Risultante N');if(!Number.isFinite(s.resultE))throw Error('Eccentricità risultante non valida.');N=s.resultN;es=s.resultE/100;moment=N*es;}
 else {
  if(hasTopLoad){if(!Number.isFinite(s.d1))throw Error('d₁ non valido.');
   if(s.floors===1||s.n1Mode==='direct'){nonnegative(s.n1,'N₁');n1=s.n1;}
   else{for(const k of ['upperH','upperT','upperL','weight','gammaG1'])positive(s[k],k);nonnegative(s.upperFloor,'Solaio superiore');upperWeight=s.upperH*s.upperT/100*s.upperL*s.weight*s.gammaG1;n1=s.upperFloor+upperWeight;}
   if(Math.abs(s.d1/100)>t/2)throw Error('N₁ è esterno allo spessore del muro: controllare d₁.');
  }
  if(s.sides!=='left')right=floorLoad(s,'right');if(s.sides!=='right')left=floorLoad(s,'left');
  N=n1+right.N+left.N;positive(N,'Somma dei carichi verticali');
  moment=n1*(hasTopLoad?s.d1/100:0)+(right.N-left.N)*t/6;es=moment/N;
 }
 let W=0;if(s.selfWeight){positive(s.weight,'Peso specifico');positive(s.gammaG1,'γG1');W=A*s.h*s.weight*s.gammaG1;}
 const e1=Math.max(Math.abs(es)+ea,ea),Mv=s.q*s.L*s.h*s.h/8;
 const ev=Mv/(N+W/2),e2=Math.max(e1/2+Math.abs(ev),ea),limit=.33*t;
 const sections=[['top','Testa',N,e1],['middle','Mezzeria',N+W/2,e2],['base','Base',N+W,e1]].map(([id,name,NEd,e])=>{
  const m=6*e/t,interpolation=phi(lambda,m,{extrapolate:s.extrapolatePhi===true}),p=interpolation.value,NRd=p===null?null:p*fd*A*1000;
  const reasons=[];if(lambda>20)reasons.push('λ > 20');if(e>limit+1e-12)reasons.push('e > 0,33 t');if(p===null)reasons.push(interpolation.reason);
  const estimated=interpolation.extrapolated,geometricValid=lambda<=20&&e<=limit+1e-12,capacityOk=NRd!==null&&NEd<=NRd+1e-9;
  if(estimated)reasons.push('φ estrapolato: stima fuori dal metodo NTC.');
  if(NRd!==null&&NEd>NRd+1e-9)reasons.push('NEd > NRd');
  return {id,name,NEd,e,m,phi:p,interpolation,NRd,eta:NRd?NEd/NRd:null,cs:NRd===null?null:NRd/NEd,estimated,geometricValid,capacityOk,valid:geometricValid&&p!==null&&!estimated,ok:reasons.length===0,reasons};
 });
 const governing=sections.reduce((a,b)=>(b.eta??Infinity)>(a.eta??Infinity)?b:a);
 const values=[t,A,lambda,ea,fd,N,es,moment,W,Mv,ev,e1,e2];if(!values.every(Number.isFinite))throw Error('Valori fuori dal campo numerico.');
 return {t,A,lambda,ea,fd,N,es,moment,W,Mv,ev,e1,e2,limit,n1,hasTopLoad,right,left,upperWeight,sections,governing,estimated:sections.some(x=>x.estimated),ok:sections.every(x=>x.ok)};
}
function preset(id){const s=defaults();s.preset=id;
 if(id==='hand')Object.assign(s,{title:'Confronto con il calcolo a mano',h:2.9,rightMode:'area'});
 if(id==='book1')Object.assign(s,{title:'Esempio 1 · scansioni pp. 44–46',t:40,L:5,material:'custom',lc:'custom',fm:8,fc:1,actionMode:'resultant',resultN:400,resultE:4,q:1,selectedSection:'middle'});
 if(id==='book2')Object.assign(s,{title:'Esempio 2 · scansioni pp. 47–48',floors:2,sides:'both',L:6,n1:120,nRight:19.08,nLeft:23.85,material:'custom',lc:'custom',fm:5.3,fc:1});
 return s;
}
function validateImport(data){
 if(!data||data.app!=='TA-Murature-SLU'||data.version!==1||!data.input)throw Error('Formato progetto non riconosciuto.');
 // I progetti precedenti non contengono le definizioni delle aree: i loro N restano invariati.
 const d=defaults(),s={};for(const k of Object.keys(d)){if(!(k in data.input)){if(['extrapolatePhi','topLoadEnabled','loadDefinitions'].includes(k)){s[k]=d[k];continue;}throw Error('Campo mancante: '+k);}s[k]=data.input[k];if(typeof s[k]!==typeof d[k])throw Error('Tipo non valido: '+k);}
 s.loadDefinitions=Loads.validateDefinitions(s.loadDefinitions);
 if(!['top','middle','base'].includes(s.selectedSection))throw Error('Sezione non valida.');
 if(!['LC1','LC2','LC3','custom'].includes(s.lc))throw Error('Livello di conoscenza non valido.');
 if(s.lc!=='custom'&&!near(s.fc,{LC1:1.35,LC2:1.2,LC3:1}[s.lc]))throw Error('FC incoerente con il livello di conoscenza.');
 calculate(s);return s;
}
const api={lambdas,ms,table,phi,defaults,calculate,preset,validateImport};
if(typeof module!=='undefined')module.exports=api;root.Murature=api;
})(typeof window!=='undefined'?window:globalThis);
