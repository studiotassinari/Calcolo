using System.IO.Compression;
using System.Xml.Linq;
using STA.Calcolo.Reporting;
using STA.Parapetti.Core;

/// <summary>Verifica la struttura del documento unico, le equazioni OMML e l'assenza di verifiche disattivate.</summary>
internal static class ParapetReportChecks
{
    public static void Run(byte[] figure)
    {
        XNamespace w="http://schemas.openxmlformats.org/wordprocessingml/2006/main",m="http://schemas.openxmlformats.org/officeDocument/2006/math";
        foreach(bool rail in new[]{true,false})foreach(bool deflection in new[]{true,false})
        {
            var p=new ParapetProject{HandrailEnabled=rail,CheckTopDeflection=deflection,JobCode="C26000",ProjectName="Prova parapetto",Client="Committente di prova"};
            var chapter=ParapetReportBuilder.Build(p,ParapetCalculator.Calculate(p),figure,figure,figure,figure);
            byte[] data=ParapetTemplateWriter.Write(p,chapter,new DateOnly(2026,12,13));
            using var zip=new ZipArchive(new MemoryStream(data));
            using var input=zip.GetEntry("word/document.xml")!.Open();var xml=XDocument.Load(input);
            void Check(bool ok,string text){if(!ok)throw new Exception("Relazione parapetti: "+text);}
            string body=string.Concat(xml.Descendants(w+"t").Select(x=>x.Value));
            Check(xml.Descendants(m+"oMath").Count()>=5,"formule native mancanti");
            Check(xml.Descendants(m+"f").Count()>=5,"frazioni native mancanti");
            Check(xml.Descendants(m+"rad").Any(),"radice nativa mancante");
            Check(body.Contains("C26000")&&body.Contains("Committente di prova")&&!body.Contains("C24001"),"segnaposto frontespizio");
            Check(xml.Descendants(w+"instrText").Any(t=>t.Value.Contains("TOC")),"sommario Word mancante");
            Check(!body.Contains("η")&&body.Contains("C.S.ₘ")&&body.Contains("C.S.ᵥ"),"etichette coefficienti di sicurezza");
            foreach(var table in xml.Descendants(w+"tbl"))
            {
                string row=string.Concat(table.Descendants(w+"tr").First().Descendants(w+"t").Select(t=>t.Value));
                if(row.Contains("MEd [kNm]")&&row.Contains("VEd [kN]"))Check(row.IndexOf("MEd",StringComparison.Ordinal)<row.IndexOf("VEd",StringComparison.Ordinal),"ordine momento/taglio");
            }
            Check(body.Contains("Altezza e forza in testa ai montanti")&&body.Contains("Fk testa [kN]")&&body.Contains("h [m]"),"altezza e forze nei risultati");
            Check(body.Contains("Risultati del mancorrente")==rail,"capitolo mancorrente non coerente");
            Check(body.Contains("Deformazione della sommità sotto Hk")==deflection,"tabella SLE non coerente");
            if(!deflection)
            {
                string allText=string.Concat(xml.Descendants().Where(x=>x.Name==w+"t"||x.Name==m+"t").Select(x=>x.Value));
                Check(!allText.Contains("deform",StringComparison.OrdinalIgnoreCase)&&!allText.Contains("δ")&&!allText.Contains("Non richiesta"),"verifica disattivata ancora citata");
            }
            Check(xml.Descendants(w+"drawing").Count()>=(rail?4:3),"figure mancanti");
            Check(xml.Descendants(w+"sectPr").Count()==3,"sezioni del template perse");
            // Tutte le parti del template non destinate al contenuto restano identiche.
            using var templateStream=typeof(TemplateChapterWriter).Assembly.GetManifestResourceStream("STA.Calcolo.Reporting.WordTemplate.TA-Template.dotx")!;
            using var template=new ZipArchive(templateStream);
            foreach(var part in template.Entries.Where(e=>e.FullName is not ("[Content_Types].xml" or "word/document.xml" or "word/_rels/document.xml.rels" or "word/header1.xml" or "word/settings.xml")))
            {
                using var original=part.Open();using var saved=zip.GetEntry(part.FullName)!.Open();
                using var a=new MemoryStream();using var c=new MemoryStream();original.CopyTo(a);saved.CopyTo(c);
                Check(a.ToArray().SequenceEqual(c.ToArray()),"parte del template modificata: "+part.FullName);
            }

            Check(zip.GetEntry("word/styles.xml") is not null&&zip.GetEntry("word/header1.xml") is not null,"template perso");
            using var types=new StreamReader(zip.GetEntry("[Content_Types].xml")!.Open());
            Check(!types.ReadToEnd().Contains("template.main"),"tipo DOTX invece di DOCX");
        }
        Console.WriteLine("PASS relazione parapetti: documento unico, formule OMML, figure e sezioni condizionali");
    }
}
