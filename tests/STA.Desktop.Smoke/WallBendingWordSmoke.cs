using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Resources;
using STA.Calcolo.Desktop;
using STA.Calcolo.Reporting;

/// <summary>Controlla le risorse distribuite e la relazione con i valori iniziali.</summary>
internal static class WallBendingWordSmoke
{
    public static void Run()
    {
        // Nell'eseguibile WPF un file marcato Content nasconde la Resource dello stesso percorso.
        // Il test host ha un'altra assembly di ingresso: il solo GetResourceStream non rileverebbe il difetto.
        var assembly = typeof(App).Assembly;
        string[] assets = ["assets/brand/logo.png", "assets/brand/acherus-regular.otf", "assets/brand/acherus-bold.otf"];
        foreach (var content in assembly.GetCustomAttributes<AssemblyAssociatedContentFileAttribute>())
            if (assets.Contains(content.RelativeContentFilePath, StringComparer.OrdinalIgnoreCase))
                throw new Exception("Risorsa WPF nascosta da Content: " + content.RelativeContentFilePath);
        using var logo = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/STA.Calcolo.Desktop;component/Assets/Brand/Logo.png"))?.Stream
            ?? throw new Exception("Logo della relazione Word non disponibile.");
        using var buffer = new MemoryStream(); logo.CopyTo(buffer);
        foreach (string asset in new[] { "Logo.png", "Acherus-Regular.otf", "Acherus-Bold.otf" })
            if (!File.Exists(Path.Combine(AppContext.BaseDirectory, "Murature", "assets", asset)))
                throw new Exception("Risorsa della pagina murature non distribuita: " + asset);
        // Le fixture sono prodotte dal costruttore JS reale, non da una copia delle formule in C#.
        string fixtures = Path.GetFullPath("artifacts/reports/wall-desktop");
        var start = new ProcessStartInfo("node") { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add("tests/Murature/report-fixtures.cjs"); start.ArgumentList.Add(fixtures);
        using var process = Process.Start(start)!; process.WaitForExit();
        if (process.ExitCode != 0) throw new Exception("Creazione fixture Word desktop fallita.");
        string fixture = Path.Combine(fixtures, "default.json");
        var report = WallBendingWordWriter.Read(File.ReadAllText(fixture));
        byte[] bytes = WallBendingWordWriter.Write(report, buffer.ToArray());
        using var zip = new ZipArchive(new MemoryStream(bytes));
        if (zip.GetEntry("word/header-murature.xml") is null || zip.GetEntry("word/media/logo.png") is null)
            throw new Exception("Intestazione della relazione Word mancante.");
        Console.WriteLine("PASS Word murature desktop: risorse WPF senza collisioni, risorse WebView e DOCX con logo");
    }
}
