using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace STA.Calcolo.Reporting;

/// <summary>
/// Relazione di pressoflessione dal modello prodotto dal motore JavaScript validato.
/// Conserva lo scrittore comune per formule OMML e tabelle; applica soltanto il formato approvato
/// (A4, intestazione ripetuta, valori centrati). Nessun calcolo strutturale è duplicato in C#.
/// </summary>
public static class WallBendingWordWriter
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace P = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace T = "http://schemas.openxmlformats.org/package/2006/content-types";

    /// <summary>Legge il trasporto JSON locale; evita documenti incompleti o immagini non decodificabili.</summary>
    public static ReportDocument Read(string json)
    {
        if (json.Length > 32_000_000) throw new InvalidDataException("Relazione troppo grande.");
        var doc = JsonSerializer.Deserialize<ReportDocument>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Relazione mancante.");
        if (string.IsNullOrWhiteSpace(doc.Title) || doc.Pages is null || doc.Pages.Count is < 1 or > 20)
            throw new InvalidDataException("Dati della relazione incompleti.");
        foreach (var page in doc.Pages)
        {
            if (page.Tables is null || page.Notes is null || page.Cards is null || string.IsNullOrWhiteSpace(page.Title))
                throw new InvalidDataException("Sezione della relazione incompleta.");
            foreach (var table in page.Tables)
                if (table.Headers is null || table.Headers.Length is < 1 or > 12 || table.Rows is null || table.Rows.Any(row => row is null || row.Length != table.Headers.Length))
                    throw new InvalidDataException("Tabella della relazione non valida.");
            foreach (var figure in page.Figures ?? [])
            {
                // Il browser invia solo PNG incorporati, non file o URL esterni.
                var bytes = figure.Png;
                if (bytes is null || bytes.Length is < 24 or > 6_000_000 || !bytes.AsSpan(0,8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}) || figure.Scale is <= 0 or > 1)
                    throw new InvalidDataException("Schema della relazione non valido.");
                uint width = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(16,4));
                uint height = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(20,4));
                if (width is < 1 or > 6000 || height is < 1 or > 6000) throw new InvalidDataException("Dimensioni dello schema non valide.");
            }
        }
        return doc;
    }

    public static byte[] Write(ReportDocument document, byte[] logo)
    {
        using var source = new ZipArchive(new MemoryStream(WordReportWriter.Write(document,logo)));
        var parts = source.Entries.ToDictionary(e => e.FullName, e => { using var s=e.Open();using var b=new MemoryStream();s.CopyTo(b);return b.ToArray(); });
        XDocument Xml(string name) => XDocument.Parse(Encoding.UTF8.GetString(parts[name]));
        void Set(string name, XDocument value) => parts[name]=Encoding.UTF8.GetBytes(value.ToString(SaveOptions.DisableFormatting));
        var doc=Xml("word/document.xml");var rels=Xml("word/_rels/document.xml.rels");
        var body=doc.Root!.Element(W+"body")!;
        var logos=body.Elements(W+"p").Where(p=>p.Descendants().Any(e=>(string?)e.Attribute(R+"embed")=="rLogo")).ToArray();
        var header=new XDocument(new XElement(W+"hdr",new XAttribute(XNamespace.Xmlns+"w",W),new XAttribute(XNamespace.Xmlns+"r",R),new XElement(logos[0])));
        foreach(var p in logos)p.Remove();
        foreach(var p in body.Elements(W+"p").Where(p=>p.Descendants(W+"br").Any()).ToArray())p.Remove();
        foreach(var p in body.Elements(W+"p").Where(p=>(string?)p.Element(W+"pPr")?.Element(W+"pStyle")?.Attribute(W+"val")=="Title").Skip(1))
            p.Element(W+"pPr")!.Add(new XElement(W+"pageBreakBefore"));
        // Rimuove la riga ripetuta titolo/data richiesta dall'utente, lasciando il titolo nei dati iniziali.
        foreach(var title in body.Elements(W+"p").Where(p=>(string?)p.Element(W+"pPr")?.Element(W+"pStyle")?.Attribute(W+"val")=="Title").ToArray())
        {
            var subtitle=title.ElementsAfterSelf().FirstOrDefault();
            if(subtitle?.Name==W+"p" && string.Concat(subtitle.Descendants(W+"t").Select(t=>t.Value)).StartsWith(document.Title+" · ",StringComparison.Ordinal)) subtitle.Remove();
        }
        var section=body.Element(W+"sectPr")!;
        section.AddFirst(new XElement(W+"headerReference",new XAttribute(W+"type","default"),new XAttribute(R+"id","rWallHeader")));
        section.Element(W+"pgMar")!.SetAttributeValue(W+"top","1800");
        section.Element(W+"pgMar")!.SetAttributeValue(W+"header","850");
        rels.Root!.Add(new XElement(P+"Relationship",new XAttribute("Id","rWallHeader"),new XAttribute("Type",R.NamespaceName+"/header"),new XAttribute("Target","header-murature.xml")));
        Set("word/header-murature.xml",header);
        Set("word/_rels/header-murature.xml.rels",new XDocument(new XElement(P+"Relationships",new XElement(P+"Relationship",new XAttribute("Id","rLogo"),new XAttribute("Type",R.NamespaceName+"/image"),new XAttribute("Target","media/logo.png")))));
        var types=Xml("[Content_Types].xml");
        types.Root!.Add(new XElement(T+"Override",new XAttribute("PartName","/word/header-murature.xml"),new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.wordprocessingml.header+xml")));
        Set("[Content_Types].xml",types);

        // Allineamento della matrice G1/G2/Qk e dei riepiloghi numerici come nell'anteprima approvata.
        foreach(var table in body.Elements(W+"tbl"))
        {
            if(table.Elements(W+"tr").First().Elements(W+"tc").Count()<3)continue;
            foreach(var cell in table.Elements(W+"tr").SelectMany(row=>row.Elements(W+"tc").Skip(1)))
                foreach(var p in cell.Elements(W+"p"))
                {
                    var prop=p.Element(W+"pPr")!;prop.Elements(W+"jc").Remove();
                    prop.Add(new XElement(W+"jc",new XAttribute(W+"val","center")));
                }
        }
        Set("word/document.xml",doc);Set("word/_rels/document.xml.rels",rels);
        using var output=new MemoryStream();
        using(var zip=new ZipArchive(output,ZipArchiveMode.Create,true))foreach(var (name,bytes) in parts){using var entry=zip.CreateEntry(name).Open();entry.Write(bytes);}
        return output.ToArray();
    }
}
