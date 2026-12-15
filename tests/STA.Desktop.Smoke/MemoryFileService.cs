using STA.Calcolo.Desktop.Services;
internal sealed class MemoryFileService : IFileService
{
    public Dictionary<string, string> Content { get; } = [];
    public Dictionary<string,byte[]> Binary {get;}=[];
    public List<string> OpenedDocuments {get;}=[];
    public bool FailDocumentOpen {get;set;}
    public void OpenDocument(string path)
    {
        if(!Binary.ContainsKey(path))throw new Exception("Apertura prima del salvataggio");
        if(FailDocumentOpen)throw new System.ComponentModel.Win32Exception("Associazione DOCX di prova assente");
        OpenedDocuments.Add(path);
    }
    public string? NextOpen { get; set; }
    public string? NextSave { get; set; }
    public string? Open(string filter) => NextOpen;
    // Permette di collaudare la destinazione suggerita anche annullando Salva.
    public string? SuggestedDirectory { get; private set; }
    public string? Save(string filter, string name, string? initialDirectory = null)
    {
        SuggestedDirectory = initialDirectory;
        return NextSave;
    }
    public string Read(string path) => Content.TryGetValue(path, out var text) ? text : System.IO.File.ReadAllText(path);
    public void Write(string path, string text) => Content[path] = text;
    public void WriteBytes(string path,byte[] content)=>Binary[path]=content;
}
