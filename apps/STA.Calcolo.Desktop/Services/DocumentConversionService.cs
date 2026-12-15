using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace STA.Calcolo.Desktop.Services;

/// <summary>Avvia il motore isolato, legge l'avanzamento e interrompe solo i processi della conversione.</summary>
public sealed class DocumentConversionService : IDocumentConversionService
{
    private static readonly string TemporaryRoot = Path.Combine(Path.GetTempPath(), "TA-Calcolo-Documenti");
    public async Task<DocumentInspection> InspectAsync(string input, IProgress<DocumentConversionProgress> progress, CancellationToken token)
    {
        input = Path.GetFullPath(input);
        if (!new[] { ".rtf", ".docx", ".doc" }.Contains(Path.GetExtension(input).ToLowerInvariant())) throw new IOException("Scegli un file RTF o Word.");
        var file = new FileInfo(input);
        if (!file.Exists) throw new IOException("Il file originale non esiste.");
        var stamp = file.LastWriteTimeUtc; var length = file.Length;
        string workspace = Path.Combine(TemporaryRoot, Guid.NewGuid().ToString("N")); Directory.CreateDirectory(workspace);
        try
        {
            var engine = await DocumentRuntime.ResolveAsync(progress, token);
            var data = await RunAsync(new JsonObject { ["action"] = "inspect", ["input"] = input, ["engine"] = engine, ["workspace"] = workspace }, progress, token);
            file.Refresh();
            if (stamp != file.LastWriteTimeUtc || length != file.Length) throw new IOException("Il file è cambiato durante la lettura. Selezionalo nuovamente.");
            return new(input, workspace, stamp, length, data);
        }
        catch { Cleanup(workspace); throw; }
    }
    public async Task<DocumentConversionResult> ConvertAsync(DocumentInspection input, DocumentConversionRequest request, IProgress<DocumentConversionProgress> progress, CancellationToken token)
    {
        string output = Path.GetFullPath(request.Output);
        if (output.Equals(Path.GetFullPath(input.Input), StringComparison.OrdinalIgnoreCase)) throw new IOException("Il risultato deve avere un nome diverso dall'originale.");
        if (!Path.GetExtension(output).Equals(".docx", StringComparison.OrdinalIgnoreCase)) throw new IOException("Il risultato deve essere un file .docx.");
        var file = new FileInfo(input.Input);
        if (!file.Exists || file.LastWriteTimeUtc != input.SourceWriteUtc || file.Length != input.SourceLength) throw new IOException("L'originale è cambiato: premi Rileggi prima di convertirlo.");
        var engine = await DocumentRuntime.ResolveAsync(progress, token);
        var options = JsonSerializer.SerializeToNode(new
        {
            add_cover = request.AddCover, cover_title = request.CoverTitle, cover_subtitle = request.CoverSubtitle,
            existing_cover = request.PreserveExistingCover ? "preserve" : "replace", add_toc = request.AddToc, toc_levels = request.TocLevels,
            remove_images = request.RemoveImages, heading_page_break = request.HeadingPageBreak,
            left = request.FooterLeft, center = request.FooterCenter, right = request.FooterRight, font_size = request.FooterSize
        });
        // Il DOTX è quello incorporato nella distribuzione, mai un modello scelto dal file RTF di origine.
        if (request.StaCover is { } cover && request.AddCover && !(input.HasCover && request.PreserveExistingCover))
        {
            var template = Path.Combine(input.Workspace, "TA-Template.dotx");
            await using var embedded = StaCoverTemplate.Open();
            await using var copy = File.Create(template);
            await embedded.CopyToAsync(copy, token);
            options!["sta_cover"] = JsonSerializer.SerializeToNode(cover, JsonSerializerOptions.Web);
        }
        var data = await RunAsync(new JsonObject { ["action"] = "convert", ["input"] = input.Input, ["prepared"] = input.Data["prepared"]!.GetValue<string>(),
            ["workspace"] = input.Workspace, ["engine"] = engine, ["output"] = output, ["fast_tables"] = input.Data["fast_tables"]?.GetValue<int>() ?? 0, ["options"] = options }, progress, token);
        return new(output, data["tables_converted"]!.GetValue<int>(), data["images_removed"]!.GetValue<int>(), data["captions_removed"]!.GetValue<int>(), data["output_bytes"]!.GetValue<long>());
    }
    private static async Task<JsonObject> RunAsync(JsonObject job, IProgress<DocumentConversionProgress> progress, CancellationToken token)
    {
        string workspace = job["workspace"]!.GetValue<string>();
        string id = Guid.NewGuid().ToString("N"), result = Path.Combine(workspace, id + ".result.json"), jobPath = Path.Combine(workspace, id + ".job.json");
        job["result"] = result;
        await File.WriteAllTextAsync(jobPath, job.ToJsonString(), Encoding.UTF8, token);
        string script = Path.Combine(DocumentRuntime.Assets, "convert_document.py");
        if (!File.Exists(script)) throw new IOException("Script del convertitore mancante. Reinstalla TA-Calcolo.");
        var start = new ProcessStartInfo(Path.Combine(job["engine"]!.GetValue<string>(), "program", "python.exe"))
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
        start.ArgumentList.Add(script); start.ArgumentList.Add(jobPath); start.Environment["PYTHONIOENCODING"] = "utf-8";
        using var process = Process.Start(start) ?? throw new IOException("Impossibile avviare il convertitore.");
        using var cancellation = token.Register(() => { try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { } });
        var errors = process.StandardError.ReadToEndAsync(token);
        try
        {
            while (await process.StandardOutput.ReadLineAsync(token) is { } line)
            {
                try
                {
                    var update = JsonNode.Parse(line);
                    if (update?["message"] is { } message) progress.Report(new(update["progress"]?.GetValue<int>() ?? 0, message.GetValue<string>()));
                }
                catch (JsonException) { /* Il motore può scrivere anche avvisi non strutturati. */ }
            }
            await process.WaitForExitAsync(token);
            string diagnostic = await errors;
            token.ThrowIfCancellationRequested();
            var data = File.Exists(result) ? JsonNode.Parse(await File.ReadAllTextAsync(result, token))?.AsObject() : null;
            if (data?["ok"]?.GetValue<bool>() != true || process.ExitCode != 0)
                throw new IOException(data?["error"]?.GetValue<string>() ?? ("Conversione non completata. " + diagnostic[..Math.Min(diagnostic.Length, 2000)]));
            return data;
        }
        finally
        {
            if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(CancellationToken.None); }
        }
    }
    public void Release(DocumentInspection input) => Cleanup(input.Workspace);
    private static void Cleanup(string directory)
    {
        string full = Path.GetFullPath(directory), parent = Path.GetFullPath(TemporaryRoot);
        if (Path.GetDirectoryName(full) != parent || !Guid.TryParseExact(Path.GetFileName(full), "N", out _) || !Directory.Exists(full)) return;
        if ((File.GetAttributes(full) & FileAttributes.ReparsePoint) != 0) return;
        try { Directory.Delete(full, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
