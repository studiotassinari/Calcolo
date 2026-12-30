using Microsoft.Win32;
namespace STA.Calcolo.Desktop.Services;

public sealed class FileService : IFileService
{
    private readonly Dictionary<string, string> saveDirectories = new(StringComparer.Ordinal);
    private readonly Func<SaveFileDialog, bool?> showSave;
    private readonly Func<string?, bool> directoryExists;
    // Il controllo iniettabile permette di provare anche l'assenza dell'unità di rete.
    public FileService(Func<SaveFileDialog, bool?>? showSave = null, Func<string?, bool>? directoryExists = null)
    {
        this.showSave = showSave ?? (dialog => dialog.ShowDialog());
        this.directoryExists = directoryExists ?? System.IO.Directory.Exists;
    }
    public string? Open(string filter) { var dialog = new OpenFileDialog { Filter = filter }; return dialog.ShowDialog() == true ? dialog.FileName : null; }
    public string? Save(string filter, string name, string? initialDirectory = null)
    {
        // La commessa corrente ha precedenza sul percorso ricordato; senza cartella valida usa lavori, poi Documenti.
        var directory = initialDirectory ?? saveDirectories.GetValueOrDefault(filter);
        if (!directoryExists(directory)) directory = directoryExists(@"Z:\lavori") ? @"Z:\lavori" : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var dialog = new SaveFileDialog { Filter = filter, FileName = name, InitialDirectory = directory };
        if (showSave(dialog) != true) return null;
        saveDirectories[filter] = System.IO.Path.GetDirectoryName(dialog.FileName)!;
        return dialog.FileName;
    }
    public string Read(string path) => System.IO.File.ReadAllText(path);
    public void Write(string path, string text) => System.IO.File.WriteAllText(path, text);
    public void WriteBytes(string path,byte[] content)=>System.IO.File.WriteAllBytes(path,content);
    /// <summary>Usa l'associazione documentale di Windows senza imporre Microsoft Word.</summary>
    public void OpenDocument(string path)=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(System.IO.Path.GetFullPath(path)){UseShellExecute=true});
}
