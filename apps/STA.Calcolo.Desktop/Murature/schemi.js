/* Schemi puri condivisi fra interfaccia e relazione: nessuna modifica al progetto.
   Lunghezze del motore in m, quote visualizzate in cm; grafici qualitativi non in scala. */
(function(root){'use strict';
const Murature=typeof module!=='undefined'?require('./calcolo.js'):root.Murature;
const number=(n,d=3)=>Number.isFinite(n)?n.toLocaleString('it-IT',{minimumFractionDigits:d,maximumFractionDigits:d}):'—';
const fmt=number,esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
function node(state,r){
 const cx=290,half=57,scale=114/r.t,xL=cx-half,xR=cx+half;
 const txt=(x,y,text,attr='')=>`<text x="${x}" y="${y}" ${attr}>${text}</text>`;
 const arrow=(x,y1,y2,color)=>`<line x1="${x}" y1="${y1}" x2="${x}" y2="${y2}" stroke="${color}" stroke-width="2.5"/><path d="M${x-5},${y2-9} L${x},${y2} L${x+5},${y2-9}" fill="none" stroke="${color}" stroke-width="2.5"/>`;
 const dim=(x1,x2,y,label)=>`<path d="M${x1},${y-7} v14 M${x1},${y} H${x2} M${x2},${y-7} v14" fill="none" stroke="#738999"/>${txt((x1+x2)/2,y-10,label,'text-anchor="middle"')}`;
 let s=`<svg viewBox="0 0 580 390" role="img" aria-label="Schema aggiornato della parete, dei solai e delle eccentricità"><defs><pattern id="wallHatch" width="12" height="12" patternUnits="userSpaceOnUse"><path d="M0 12L12 0" stroke="#dae4eb" stroke-width="1"/></pattern></defs><rect x="${xL}" y="164" width="114" height="154" fill="url(#wallHatch)" stroke="#55758a" stroke-width="1.7"/>`;
 const upper=r.hasTopLoad;
 if(upper){const xx=cx+state.d1/100*scale;if(state.floors===2)s+=`<rect x="${xx-45}" y="33" width="90" height="109" fill="#eef3f6" stroke="#55758a" stroke-width="1.7"/>`;s+=arrow(xx,48,120,'#173e59')+txt(xx+12,61,'N₁')+txt(30,35,`N₁ = ${fmt(r.n1,2)} kN`)+dim(Math.min(cx,xx),Math.max(cx,xx),153,`d₁ = ${fmt(state.d1,2)} cm`);}
 const floor=(side,N)=>{const right=side==='right',start=right?xR:35,width=right?198:xL-35,dx=cx+(right?1:-1)*half/3;let a=`<rect x="${start}" y="165" width="${width}" height="49" fill="#edf3f7" stroke="#758b9b"/>`+txt(right?450:120,192,'solaio','text-anchor="middle"');
  a+=arrow(dx,170,241,'#b94721')+txt(right?xR+14:60,230,`${right?'N₂d':'N₂s'} = ${fmt(N,2)} kN`,'class="accent"');
  const y=right?249:285,dep=N===0?0:26*N/Math.max(r.right.N,r.left.N);const path=right?`M${xL},${y} H${xR} V${y+dep} Z`:`M${xL},${y} H${xR} L${xL},${y+dep} Z`;a+=`<path d="${path}" fill="#b9472117" stroke="#b94721" stroke-width="1"/>`;
  for(let i=1;i<10;i++){let x=xL+i*114/10,d=dep*(right?i/10:1-i/10);a+=`<line x1="${x}" y1="${y}" x2="${x}" y2="${y+d}" stroke="#bd6d50"/>`;}
  a+=txt(right?xR+14:45,y+18,`d₂${right?'d':'s'} = ${right?'+':'−'}${fmt(state.t/6,2)} cm`,'class="soft"');return a;
 };
 if(state.actionMode==='node'){if(state.sides!=='left')s+=floor('right',r.right.N);if(state.sides!=='right')s+=floor('left',r.left.N);}
 else{s+=arrow(cx+Math.max(-half*1.5,Math.min(half*1.5,r.es*scale)),65,153,'#b94721')+txt(38,40,`N = ${fmt(r.N,2)} kN`)+txt(38,63,`eₛ = ${fmt(r.es*100,3)} cm`);}
 s+=`<line x1="${cx}" y1="20" x2="${cx}" y2="338" stroke="#7992a4" stroke-dasharray="6 5"/>`;
 const ex=cx+Math.max(-half*1.5,Math.min(half*1.5,r.es*scale));s+=`<line x1="${ex}" y1="302" x2="${ex}" y2="340" stroke="#126b5b" stroke-width="2"/>`+dim(xL,xR,358,`t = ${fmt(state.t,1)} cm`)+txt(38,381,`Risultante: N = ${fmt(r.N,3)} kN · eₛ = ${fmt(r.es*100,3)} cm`);
 s+='</svg>';const svg=s;
 const caseTag=state.actionMode==='resultant'?'Risultante imposta':`${state.floors} ${state.floors===1?'piano':'piani'} · ${state.sides==='both'?'2 solai':'1 solaio'}${state.floors===1&&r.hasTopLoad?' · N₁ aggiuntivo':''}`;
 const formula=state.actionMode==='resultant'?`Eccentricità strutturale imposta: <strong>eₛ = ${fmt(r.es*100,3)} cm</strong><br>M<sub>s</sub> = N · eₛ = ${fmt(r.moment,4)} kN m`:`eₛ = [N₁ · d₁ + (N₂d − N₂s) · t/6] / (N₁ + N₂d + N₂s)<br>eₛ = [${fmt(r.n1,2)} · ${fmt(r.hasTopLoad?state.d1:0,2)} + (${fmt(r.right.N,2)} − ${fmt(r.left.N,2)}) · ${fmt(state.t/6,2)}] / ${fmt(r.N,2)} = <strong>${fmt(r.es*100,3)} cm</strong>`;
 return {svg,formula,caseTag};
}
function phi(state,r,sel){
 let formula;
 const mMax=Math.max(2,Math.ceil(sel.m*2)/2),x0=65,y0=319,w=460,h=250,x=m=>x0+m/mMax*w,y=v=>y0-v*h;
 let s=`<svg viewBox="0 0 580 390" role="img" aria-label="Grafico del coefficiente phi in funzione di m alla snellezza corrente">`;
 for(let v=0;v<=1.001;v+=.2)s+=`<path d="M${x0} ${y(v)}H${x0+w}" stroke="#e1e9ef"/><text x="${x0-12}" y="${y(v)+5}" text-anchor="end" class="soft">${fmt(v,1)}</text>`;
 for(const m of Array.from({length:5},(_,i)=>i*mMax/4))s+=`<path d="M${x(m)} ${y0}v6" stroke="#768a99"/><text x="${x(m)}" y="${y0+25}" text-anchor="middle" class="soft">${fmt(m,1)}</text>`;
 s+=`<path d="M${x0} 52V${y0}H545" fill="none" stroke="#6f8798" stroke-width="1.5"/><text x="36" y="43" style="font-size:21px">φ</text><text x="548" y="345" style="font-size:18px">m</text><text x="320" y="35" text-anchor="middle">λ = ${fmt(r.lambda,4)} · ${sel.name}</text>`;
 const points=[...new Set([...Murature.ms,sel.m,...Array.from({length:81},(_,i)=>i*mMax/80)])].sort((a,b)=>a-b);
 const vals=points.map(m=>({m,...Murature.phi(r.lambda,m,{extrapolate:state.extrapolatePhi})}));let previous=null;
 for(const v of vals){if(v.value===null){previous=null;continue;}const extended=v.extrapolated||previous?.extrapolated;
  if(previous)s+=`<line x1="${x(previous.m)}" y1="${y(previous.value)}" x2="${x(v.m)}" y2="${y(v.value)}" stroke="${extended?'#b94721':'#2a6489'}" ${extended?'stroke-dasharray="5 4"':''} stroke-width="2.5"/>`;
  if(Murature.ms.includes(v.m))s+=`<circle cx="${x(v.m)}" cy="${y(v.value)}" r="4" fill="${v.extrapolated?'#b94721':'#2a6489'}"/>`;previous=v;
 }
 if(sel.phi!==null){const xx=x(sel.m),yy=y(sel.phi);s+=`<path d="M${x0} ${yy}H${xx}V${y0}" fill="none" stroke="#b94721" stroke-dasharray="5 4" stroke-width="1.5"/><circle cx="${xx}" cy="${yy}" r="6" fill="#b94721" stroke="white" stroke-width="2"/><rect x="${Math.min(420,Math.max(80,xx-40))}" y="${Math.max(42,yy-33)}" width="104" height="24" rx="4" fill="#fff4ed"/><text x="${Math.min(420,Math.max(80,xx-40))+52}" y="${Math.max(42,yy-33)+17}" text-anchor="middle" class="accent">φ = ${fmt(sel.phi,4)}</text><text x="290" y="380" text-anchor="middle">m = ${fmt(sel.m,4)} · e = ${fmt(sel.e*100,4)} cm</text>`;}
 else s+=`<text x="300" y="375" text-anchor="middle" class="accent">${sel.estimated?'Estrapolazione non utilizzabile':'Punto non interpolabile nella tabella'}</text>`;
 const svg=s+'</svg>';
 const a=sel.interpolation;
 if(a.extrapolated){
  const rows=a.rows.map(row=>`λ = ${fmt(row.lambda,1)}, m da ${fmt(row.mBounds[0],1)} a ${fmt(row.mBounds[1],1)}: ${fmt(row.low,5)} + ${fmt(row.v,5)} · (${fmt(row.high,5)} − ${fmt(row.low,5)}) = ${fmt(row.value,6)}${row.extrapolated?' (estrapolato)':''}`).join('<br>');
  const blend=a.rows.length===1?'':`<br>${r.lambda>20?'Estrapolazione':'Interpolazione'} in λ: ${fmt(a.rows[0].value,6)} + ${fmt(a.u,5)} · (${fmt(a.rows[1].value,6)} − ${fmt(a.rows[0].value,6)})`;
  formula=`<b>Stima per estrapolazione lineare</b><br>${rows}${blend}<br>φ = <strong>${fmt(a.rawValue,6)}</strong>${a.value===null?`<br><span class="bad">${esc(a.reason)}</span>`:' · fuori dal metodo tabellare NTC'}`;
 }else formula=a.value===null?`<span class="bad">${esc(a.reason)}</span>`:`A λ = ${fmt(r.lambda,4)}: φ(${fmt(a.mBounds[0],1)}) = ${fmt(a.low,5)}; φ(${fmt(a.mBounds[1],1)}) = ${fmt(a.high,5)}<br>${a.mBounds[0]===a.mBounds[1]?'Valore sulla colonna tabellata':`Interpolazione in m: ${fmt(a.low,5)} + ${fmt(a.v,5)} · (${fmt(a.high,5)} − ${fmt(a.low,5)})`} = <strong>${fmt(a.value,6)}</strong>`;
 return {svg,formula};
}
function plan(draft){
 const fmt=(n,d=2)=>number(n,d);
 const a=draft.enabled1?draft.l1:0,b=draft.enabled2?draft.l2:0;
 if(![draft.length,a,b].every(Number.isFinite)||draft.length<=0||a<0||b<0){return '';}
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
 return svg+'</svg>';
}
const api={node,phi,plan};if(typeof module!=='undefined')module.exports=api;root.MuratureSchemi=api;
})(typeof window!=='undefined'?window:globalThis);
