using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
namespace STA.Calcolo.Desktop.Services;

/// <summary>Espande una sola volta il motore incluso nel setup; la conversione funziona anche senza rete.</summary>
public static class DocumentRuntime
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    public static string Assets => Path.Combine(AppContext.BaseDirectory, "DocumentEngine");
    private static bool Ready(string path) => File.Exists(Path.Combine(path, "program", "python.exe")) && File.Exists(Path.Combine(path, "program", "soffice.exe"));
    public static async Task<string> ResolveAsync(IProgress<DocumentConversionProgress> progress, CancellationToken token)
    {
        // Percorso esplicito solo per sviluppo e collaudo; nessuna ricerca nell'installazione di Word.
        var configured = Environment.GetEnvironmentVariable("STA_DOCUMENT_ENGINE");
        if (!string.IsNullOrWhiteSpace(configured) && Ready(configured)) return configured;
        await Gate.WaitAsync(token);
        try
        {
            var manifestPath = Path.Combine(Assets, "runtime.json");
            if (!File.Exists(manifestPath)) throw new IOException("Motore documenti non disponibile. Installa il setup completo di TA-Calcolo.");
            var manifest = JsonNode.Parse(await File.ReadAllTextAsync(manifestPath, token))!;
            string hash = manifest["sha256"]!.GetValue<string>(), version = manifest["version"]!.GetValue<string>();
            string archiveName = manifest["archive"]!.GetValue<string>();
            if (Path.GetFileName(archiveName) != archiveName || !System.Text.RegularExpressions.Regex.IsMatch(hash, "^[a-f0-9]{64}$") || !System.Text.RegularExpressions.Regex.IsMatch(version, @"^\d+\.\d+\.\d+$"))
                throw new IOException("Manifest del motore documenti non valido.");
            string cache = Environment.GetEnvironmentVariable("STA_DOCUMENT_CACHE") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StudioTassinari", "Calcolo", "DocumentEngine");
            cache = Path.GetFullPath(cache);
            string root = Path.Combine(cache, version + "-" + hash[..12]);
            string marker = Path.Combine(root, "ready.sha256");
            if (Ready(root) && File.Exists(marker) && (await File.ReadAllTextAsync(marker, token)).Trim() == hash) return root;
            progress.Report(new(1, "Preparazione iniziale del motore documenti…"));
            string archive = Path.Combine(Assets, archiveName);
            await using (var stream = File.OpenRead(archive))
                if (!Convert.ToHexString(await SHA256.HashDataAsync(stream, token)).Equals(hash, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Il motore documenti è incompleto o danneggiato. Reinstalla TA-Calcolo.");
            Directory.CreateDirectory(cache);
            string temporary = Path.Combine(cache, "preparazione-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporary);
            try
            {
                await Task.Run(() =>
                {
                    using var zip = ZipFile.OpenRead(archive);
                    if (zip.Entries.Count > 30000 || zip.Entries.Sum(e => e.Length) > 3L * 1024 * 1024 * 1024) throw new IOException("Motore documenti non valido.");
                    int count = 0;
                    foreach (var entry in zip.Entries)
                    {
                        token.ThrowIfCancellationRequested();
                        string target = Path.GetFullPath(Path.Combine(temporary, entry.FullName));
                        if (!target.StartsWith(temporary + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000)
                            throw new IOException("Percorso non valido nel motore documenti.");
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        if (!entry.FullName.EndsWith('/')) entry.ExtractToFile(target);
                        if (++count % 500 == 0) progress.Report(new(1 + count * 8 / zip.Entries.Count, "Preparazione iniziale del motore documenti…"));
                    }
                }, token);
                if (!Ready(temporary)) throw new IOException("Motore documenti incompleto.");
                await File.WriteAllTextAsync(Path.Combine(temporary, "ready.sha256"), hash, token);
                if (Directory.Exists(root)) throw new IOException("La cache del motore documenti è incompleta: rimuovere soltanto " + root + " e riprovare.");
                Directory.Move(temporary, root);
            }
            finally
            {
                // È sempre la cartella casuale creata da questa chiamata, mai un percorso scelto dall'utente.
                if (Directory.Exists(temporary)) Directory.Delete(temporary, true);
            }
            return root;
        }
        finally { Gate.Release(); }
    }
}
