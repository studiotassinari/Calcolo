using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using STA.Parapetti.Core;
namespace STA.Calcolo.Reporting;

/// <summary>Relazione completa sul DOTX fornito: conserva frontespizio, sommario e tre sezioni, sostituendo soltanto i segnaposto.
/// Il corpo usa il writer comune; il sommario è un campo Word aggiornabile con collegamenti già utilizzabili prima dell'aggiornamento.</summary>
public static class ParapetTemplateWriter
{
    private static readonly XNamespace W="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private const string Document="word/document.xml",Settings="word/settings.xml",Header="word/header1.xml";
    public static byte[] Write(ParapetProject project,ReportChapter chapter,DateOnly? reportDate=null)
    {
        byte[] content=TemplateChapterWriter.Write(chapter);
        using var sourceStream=typeof(TemplateChapterWriter).Assembly.GetManifestResourceStream("STA.Calcolo.Reporting.WordTemplate.TA-Template.dotx")!;
        using var template=new ZipArchive(sourceStream);
        using var generated=new ZipArchive(new MemoryStream(content));
        static XDocument Read(ZipArchive z,string name){using var s=z.GetEntry(name)!.Open();return XDocument.Load(s,LoadOptions.PreserveWhitespace);}
        var original=Read(template,Document);var document=Read(generated,Document);
        var originalBody=original.Root!.Element(W+"body")!;var body=document.Root!.Element(W+"body")!;
        // Il modello ha due interruzioni di sezione prima del corpo; non si ricostruiscono copertina e impaginazione.
        var prefix=new List<XElement>();int sections=0;
        foreach(var element in originalBody.Elements())
        {
            prefix.Add(new XElement(element));
            if(element.Descendants(W+"sectPr").Any()&&++sections==2)break;
        }
        if(sections!=2)throw new InvalidOperationException("Il template non contiene frontespizio e sommario attesi.");
        var replacement=new Dictionary<string,string>
        {
            ["yyyyMMdd"]=(reportDate??DateOnly.FromDateTime(DateTime.Today)).ToString("yyyyMMdd"),
            ["TITOLO DOCUMENTO"]=project.Title,["C24001"]=Value(project.JobCode),
            ["PROGETTO-COMMESSA"]=Value(project.ProjectName),["Committente"]=Value(project.Client),
            ["REL01"]=Value(project.DocumentCode)
        };
        foreach(var element in prefix)ReplaceParagraphs(element,replacement);
        var toc=prefix.SelectMany(e=>e.DescendantsAndSelf(W+"sdtContent")).Single();
        var tocTitle=new XElement(toc.Elements(W+"p").First());
        toc.RemoveNodes();toc.Add(tocTitle);
        toc.Add(new XElement(W+"p",new XElement(W+"r",new XElement(W+"fldChar",new XAttribute(W+"fldCharType","begin"),new XAttribute(W+"dirty","true"))),
            new XElement(W+"r",new XElement(W+"instrText",new XAttribute(XNamespace.Xml+"space","preserve")," TOC \\o \"1-3\" \\h \\z \\u ")),
            new XElement(W+"r",new XElement(W+"fldChar",new XAttribute(W+"fldCharType","separate")))));
        int bookmark=30000;int[] numbers=[0,0,0];
        // I numeri di pagina sono calcolati da Word all'apertura; non si inseriscono numeri presunti nel campo.
        foreach(var paragraph in body.Elements(W+"p").ToArray())
        {
            string? style=paragraph.Element(W+"pPr")?.Element(W+"pStyle")?.Attribute(W+"val")?.Value;
            if(style is not ("Titolo1" or "Titolo2" or "Titolo3"))continue;
            int level=style[^1]-'0';numbers[level-1]++;for(int i=level;i<3;i++)numbers[i]=0;
            string anchor="_ParapettoIndice"+bookmark,text=string.Concat(paragraph.Descendants(W+"t").Select(t=>t.Value));
            paragraph.AddFirst(new XElement(W+"bookmarkStart",new XAttribute(W+"id",bookmark),new XAttribute(W+"name",anchor)));
            // pPr deve precedere i bookmark nel contenuto di un paragrafo.
            var properties=paragraph.Element(W+"pPr");if(properties is not null){properties.Remove();paragraph.AddFirst(properties);}
            paragraph.Add(new XElement(W+"bookmarkEnd",new XAttribute(W+"id",bookmark++)));
            toc.Add(new XElement(W+"p",new XElement(W+"pPr",new XElement(W+"pStyle",new XAttribute(W+"val","Sommario"+Math.Min(level,2)))),
                new XElement(W+"hyperlink",new XAttribute(W+"anchor",anchor),new XAttribute(W+"history","1"),
                    new XElement(W+"r",new XElement(W+"t",string.Join(".",numbers.Take(level))+". "+text)))));
        }
        toc.Add(new XElement(W+"p",new XElement(W+"r",new XElement(W+"fldChar",new XAttribute(W+"fldCharType","end")))));
        // Riprende anche il titolo non numerato del corpo del modello.
        var bodyTitle=originalBody.Elements(W+"p").First(p=>string.Concat(p.Descendants(W+"t").Select(t=>t.Value))=="Titolo documento");
        var title=new XElement(bodyTitle);ReplaceParagraphs(title,new Dictionary<string,string>{{"Titolo documento",project.Title}});
        var chapterBody=body.Elements().Select(e=>new XElement(e)).ToArray();
        body.RemoveNodes();body.Add(prefix);body.Add(title);body.Add(chapterBody);
        // Il terzo sectPr coincide col corpo del template; le intestazioni vengono ereditate dalla prima sezione.
        var finalSection=body.Element(W+"sectPr")!;
        finalSection.ReplaceWith(new XElement(originalBody.Element(W+"sectPr")!));
        var header=Read(generated,Header);
        ReplaceParagraphs(header.Root!,new Dictionary<string,string>
        {
            ["COMMESSA"]="COMMESSA: "+Value(project.JobCode),["COMMITTENTE"]="COMMITTENTE: "+Value(project.Client),
            ["PROGETTO"]="PROGETTO: "+Value(project.ProjectName),["DOCUMENTO"]="DOCUMENTO: "+Value(project.DocumentCode)
        });
        var settings=Read(generated,Settings);
        var update=settings.Root!.Element(W+"updateFields");
        if(update is null)settings.Root.Add(new XElement(W+"updateFields",new XAttribute(W+"val","true")));else update.SetAttributeValue(W+"val","true");
        using var memory=new MemoryStream();
        using(var output=new ZipArchive(memory,ZipArchiveMode.Create,true))
        {
            foreach(var entry in generated.Entries)
            {
                using var stream=output.CreateEntry(entry.FullName).Open();
                var xml=entry.FullName switch {Document=>document,Settings=>settings,Header=>header,_=>null};
                if(xml is not null){using var writer=new StreamWriter(stream,new UTF8Encoding(false));writer.Write(xml.ToString(SaveOptions.DisableFormatting));}
                else{using var input=entry.Open();input.CopyTo(stream);}
            }
        }
        return memory.ToArray();
    }
    private static string Value(string? text)=>string.IsNullOrWhiteSpace(text)?"—":text;
    /// <summary>Sostituisce testo nei run esistenti, preservando formattazione e proprietà del paragrafo del template.</summary>
    private static void ReplaceParagraphs(XElement root,IReadOnlyDictionary<string,string> replacements)
    {
        foreach(var p in root.DescendantsAndSelf(W+"p"))
        {
            var runs=p.Descendants(W+"t").ToArray();string text=string.Concat(runs.Select(t=>t.Value));
            if(runs.Length==0||!replacements.TryGetValue(text,out string? value))continue;
            runs[0].Value=value;foreach(var run in runs.Skip(1))run.Value="";
        }
    }
}
