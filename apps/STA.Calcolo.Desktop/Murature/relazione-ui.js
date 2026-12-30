/* Trasporto della relazione al programma desktop. La copia del progetto viene fissata
   prima di convertire gli schemi, così modifiche successive non mescolano dati e figure. */
(function(root){'use strict';
let busy=false;
async function png(svg){
 const match=/viewBox="([^"]+)"/.exec(svg);
 if(!match)throw Error('Dimensioni dello schema mancanti.');
 const [,,width,height]=match[1].split(' ').map(Number);
 const canvas=document.createElement('canvas');canvas.width=Math.round(width*3);canvas.height=Math.round(height*3);
 const styled=svg.replace('<svg ',`<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}" `)
  .replace(/(<svg[^>]*>)/,'$1<style>text{font-family:Arial,sans-serif;font-size:15px;fill:#192845}.soft,.inactive{fill:#526778}.accent{fill:#a44123}.wall-label{font-size:11px;font-weight:bold}</style>');
 const url=URL.createObjectURL(new Blob([styled],{type:'image/svg+xml'}));
 try{
  const image=new Image();image.src=url;await image.decode();
  const ctx=canvas.getContext('2d');if(!ctx)throw Error('Impossibile creare lo schema per Word.');
  ctx.fillStyle='white';ctx.fillRect(0,0,canvas.width,canvas.height);ctx.drawImage(image,0,0,canvas.width,canvas.height);
  // PNG limitati a pochi megapixel, codificati per il messaggio JSON locale WebView2.
  const blob=await new Promise((resolve,reject)=>canvas.toBlob(b=>b?resolve(b):reject(Error('Schema non esportabile.')),'image/png'));
  return await new Promise((resolve,reject)=>{const reader=new FileReader();reader.onload=()=>resolve(String(reader.result).split(',')[1]);reader.onerror=()=>reject(Error('Schema non leggibile.'));reader.readAsDataURL(blob);});
 }finally{URL.revokeObjectURL(url);}
}
async function prepare(state,options){
 const report=MuratureRelazione.build(state,options);
 // Conversione sequenziale: evita picchi di memoria con quattro aree di carico.
 for(const page of report.pages)for(const figure of page.figures){figure.png=await png(figure.svg);delete figure.svg;}
 return report;
}
function available(valid){
 const button=document.getElementById('word');button.disabled=!valid||busy||!root.chrome?.webview;
 button.title=root.chrome?.webview?'Crea la relazione Word con i dati correnti':'Relazione Word disponibile nel modulo desktop TA-Calcolo';
}
function complete(){busy=false;document.getElementById('word').textContent='RELAZIONE WORD';}
async function send(state,options){
 if(busy||!root.chrome?.webview)return;
 busy=true;available(true);document.getElementById('word').textContent='Preparazione Word…';
 try{
  const report=await prepare(state,options);
  const base=(options.sourceName?.replace(/\.json$/i,'')||state.title||'Muratura').replace(/[<>:"/\\|?*\x00-\x1f]/g,'').trim().slice(0,140);
  root.chrome.webview.postMessage({action:'word',name:base+' - Relazione.docx',report});
 }catch(error){complete();throw error;}
}
root.MuratureWord={prepare,send,complete,available};
})(window);
