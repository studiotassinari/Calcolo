using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using STA.Calcolo.Reporting;

/// <summary>Verifica il trasporto JS/C#, le equazioni Word e le correzioni approvate, anche nei casi limite.</summary>
internal static class WallBendingReportChecks
{
    public static void Run(byte[] logo)
    {
        string directory=Path.GetFullPath("artifacts/reports/wall-fixtures");
        var start=new ProcessStartInfo("node"){UseShellExecute=false,CreateNoWindow=true};
        start.ArgumentList.Add("tests/Murature/report-fixtures.cjs");start.ArgumentList.Add(directory);
        using var process=Process.Start(start)!;process.WaitForExit();if(process.ExitCode!=0)throw new Exception("Fixture relazione murature fallite.");
        XNamespace w="http://schemas.openxmlformats.org/wordprocessingml/2006/main",m="http://schemas.openxmlformats.org/officeDocument/2006/math";
        foreach(var file in Directory.GetFiles(directory,"*.json"))
        {
            var report=WallBendingWordWriter.Read(File.ReadAllText(file));var bytes=WallBendingWordWriter.Write(report,logo);
            using var zip=new ZipArchive(new MemoryStream(bytes));
            foreach(var entry in zip.Entries.Where(e=>e.FullName.EndsWith(".xml")||e.FullName.EndsWith(".rels"))){using var stream=entry.Open();XDocument.Load(stream);}
            using var xml=zip.GetEntry("word/document.xml")!.Open();var doc=XDocument.Load(xml);
            string text=string.Concat(doc.Descendants(w+"t").Select(t=>t.Value));
            if(!text.Contains("Santino Ferretti")||text.Contains("bcc8924")||text.Contains("Scansioni")||text.Contains("30/12/2026"))throw new Exception("Riferimenti o sottotitoli non aggiornati.");
            if(doc.Descendants(m+"oMath").Count()<7||doc.Descendants(w+"tblHeader").Count()<6)throw new Exception("Formule o tabelle mancanti.");
            if(doc.Descendants(w+"pageBreakBefore").Count()!=report.Pages.Count-1||zip.GetEntry("word/header-murature.xml") is null)throw new Exception("Intestazione o sezioni errate.");
            if(Path.GetFileNameWithoutExtension(file)=="thin"&&(!text.Contains("131,299")||!text.Contains("NON ATTESTABILE")))throw new Exception("Stima trasformata in esito positivo.");
            if(Path.GetFileNameWithoutExtension(file)=="default")File.WriteAllBytes("artifacts/reports/test-murature-word.docx",bytes);
        }
        // Dati di immagine incompleti non devono produrre un Word corrotto o un documento apparentemente riuscito.
        var valid=File.ReadAllText(Path.Combine(directory,"default.json"));
        var model=System.Text.Json.Nodes.JsonNode.Parse(valid)!;
        model["pages"]![2]!["figures"]![0]!["png"]="AA==";
        try{WallBendingWordWriter.Read(model.ToJsonString());throw new Exception("PNG non valido accettato.");}catch(InvalidDataException){}
        Console.WriteLine("PASS relazione murature: 14 scenari JS/C#, formule native, immagini, stime, riferimenti e impaginazione approvata");
    }
}
