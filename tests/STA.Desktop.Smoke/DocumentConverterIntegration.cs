using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using STA.Calcolo.Desktop.Services;

/// <summary>Collaudo facoltativo del servizio reale e della prima estrazione del runtime incluso.</summary>
internal static class DocumentConverterIntegration
{
    public static async Task<int> RunAsync(string input, string output)
    {
        byte[] before = SHA256.HashData(await File.ReadAllBytesAsync(input));
        var service = new DocumentConversionService();
        var progress = new Progress<DocumentConversionProgress>(p => Console.WriteLine($"{p.Percent}: {p.Message}"));
        var inspection = await service.InspectAsync(input, progress, CancellationToken.None);
        try
        {
            var request = new DocumentConversionRequest(output, true, "COLLAUDO DEL MODULO\nCORPO D", "FASCICOLO DEI CALCOLI", true, true, 3, true, true, "Studio di prova", "", "Pagina {pagina} di {pagine}", 7);
            var result = await service.ConvertAsync(inspection, request, progress, CancellationToken.None);
            if (!File.Exists(result.Output) || result.Tables < 1) throw new Exception("Il servizio non ha prodotto il documento convertito.");
            using var zip = ZipFile.OpenRead(result.Output);
            using var reader = new StreamReader(zip.GetEntry("word/document.xml")!.Open());
            var xml = await reader.ReadToEndAsync();
            if (xml.Contains("<w:tbl>") || !xml.Contains("TOC ")) throw new Exception("Documento finale non convertito o sommario assente.");
            byte[] after = SHA256.HashData(await File.ReadAllBytesAsync(input));
            if (!before.SequenceEqual(after)) throw new Exception("Originale modificato.");
            // Una copia preparata non deve mascherare modifiche apportate in seguito all'originale.
            try
            {
                await service.ConvertAsync(inspection with { SourceWriteUtc = DateTime.MinValue }, request, progress, CancellationToken.None);
                throw new Exception("Modifica dell'originale non rilevata.");
            }
            catch (IOException e) when (e.Message.Contains("cambiato")) { }
            Console.WriteLine("PASS servizio reale: runtime incluso, preparazione, conversione, sommario e originale invariato");
            return 0;
        }
        finally { service.Release(inspection); }
    }
}
