/* Collaudo del confine JS/C#: produce lo stesso JSON inviato dal WebView2.
   Le figure dei test strutturali usano il logo PNG; la resa degli SVG è verificata nel modulo desktop. */
const fs=require('node:fs'),path=require('node:path');
const R=require('../../apps/STA.Calcolo.Desktop/Murature/relazione.js');const {cases}=require('./report-cases.cjs');
const out=path.resolve(process.argv[2]);fs.mkdirSync(out,{recursive:true});
const png=fs.readFileSync(path.resolve(__dirname,'../../apps/STA.Calcolo.Desktop/Assets/Brand/Logo.png')).toString('base64');
for(const [name,input]of Object.entries(cases())){
 const report=R.build(input,{version:'test',sourceName:'Progetto di collaudo.json',created:'2026-12-30T12:00:00Z'});
 for(const page of report.pages)for(const figure of page.figures){figure.png=png;delete figure.svg;}
 fs.writeFileSync(path.join(out,name+'.json'),JSON.stringify(report));
}
