using System.IO;
using System.IO.Compression;
using System.Windows.Media.Imaging;
using STA.Calcolo.Reporting;

namespace STA.Calcolo.Desktop.Services;

/// <summary>Un'unica risorsa per la copertina del DOCX e il marchio in anteprima.</summary>
public static class StaCoverTemplate
{
    public static Stream Open() => typeof(ParapetTemplateWriter).Assembly
        .GetManifestResourceStream("STA.Calcolo.Reporting.WordTemplate.TA-Template.dotx")
        ?? throw new IOException("Modello Word TA mancante.");

    // Carica il marchio solo quando serve all'anteprima e riutilizza la stessa immagine immutabile.
    private static readonly Lazy<BitmapSource> logo = new(ReadLogo);
    public static BitmapSource Logo => logo.Value;

    private static BitmapSource ReadLogo()
    {
        using var archive = new ZipArchive(Open());
        using var image = archive.GetEntry("word/media/image1.jpeg")!.Open();
        using var buffer = new MemoryStream();
        image.CopyTo(buffer);
        buffer.Position = 0;
        var logo = BitmapFrame.Create(buffer, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        logo.Freeze();
        return logo;
    }
}
