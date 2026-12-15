using System.IO;
namespace STA.Calcolo.Desktop.Services;

/// <summary>Individua la cartella di lavoro già esistente. Nessun percorso di rete viene accettato dal JSON.
/// I codici manuali o riaperti possono essere risolti anche se TaGeco non è disponibile.</summary>
public sealed class ParapetJobFolders(string jobsRoot = @"Z:\lavori")
{
    public async Task<string?> ResolveAsync(string code, TaGecoJob? imported)
    {
        code = code.Trim().ToUpperInvariant();
        if (!TaGecoJobService.ValidCode(code)) return null;
        try
        {
            // Una rete disconnessa non deve fermare il thread della finestra né impedire il salvataggio locale.
            return await Task.Run(() => Find(code, imported)).WaitAsync(TimeSpan.FromSeconds(4));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException
            or System.Security.SecurityException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    private string? Find(string code, TaGecoJob? imported)
    {
        static string? Work(string root)
        {
            string path = Path.Combine(root, "00_LAVORO");
            return Directory.Exists(path) ? path : null;
        }
        if (imported?.Code.Equals(code, StringComparison.OrdinalIgnoreCase) == true &&
            imported.JobRoot is { Length: > 0 } root && Path.IsPathFullyQualified(root) && Work(root) is { } folder)
            return folder;

        // Nel percorso per anno si accetta solo il codice esatto, mai un suffisso numerico o una copia ambigua.
        string year = Path.Combine(jobsRoot, "20" + code.Substring(1,2));
        var matches = Directory.EnumerateDirectories(year, code + "*")
            .Where(d => Path.GetFileName(d).Equals(code,StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(d).StartsWith(code + " -",StringComparison.OrdinalIgnoreCase))
            .Take(2).ToArray();
        return matches.Length == 1 ? Work(matches[0]) : null;
    }
}
