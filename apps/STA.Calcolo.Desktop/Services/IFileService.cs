namespace STA.Calcolo.Desktop.Services;

public interface IFileService
{
    string? Open(string filter);
    string? Save(string filter, string name, string? initialDirectory = null);
    string Read(string path);
    void Write(string path, string text);
    void WriteBytes(string path,byte[] content);
    void OpenDocument(string path);
}
