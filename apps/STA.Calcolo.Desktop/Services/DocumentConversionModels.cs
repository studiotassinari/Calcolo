using System.Text.Json.Nodes;
namespace STA.Calcolo.Desktop.Services;

/// <summary>Stato della copia preparata: il documento originale rimane esterno al motore.</summary>
public sealed record DocumentInspection(string Input, string Workspace, DateTime SourceWriteUtc, long SourceLength, JsonObject Data)
{
    public bool HasCover => Data["has_cover"]?.GetValue<bool>() ?? false;
    public bool HasToc => Data["has_toc"]?.GetValue<bool>() ?? false;
    public int Tables => Data["tables"]?.GetValue<int>() ?? 0;
    public int Pictures => Data["pictures"]?.GetValue<int>() ?? 0;
    public string Text(string key) => Data[key]?.GetValue<string>() ?? "";
}
/// <summary>Opzioni esplicite dell'utente; dimensioni dei caratteri espresse in punti.</summary>
public sealed record DocumentConversionRequest(string Output, bool AddCover, string CoverTitle, string CoverSubtitle,
    bool PreserveExistingCover, bool AddToc, int TocLevels, bool RemoveImages, bool HeadingPageBreak,
    string FooterLeft, string FooterCenter, string FooterRight, double FooterSize, StaCoverData? StaCover = null);

/// <summary>Valori del solo frontespizio STA. Le tre sigle restano indipendenti anche se il modello le inizializza tutte a STA.</summary>
public sealed record StaCoverData(string Job, string Project, string Client, string Subject, string Discipline,
    string Document, string Date, string Issue, string Author, string Checker, string Approver, string Revision = "00");
public sealed record DocumentConversionProgress(int Percent, string Message);
public sealed record DocumentConversionResult(string Output, int Tables, int Images, int Captions, long Bytes);

/// <summary>Confine tra interfaccia e processo documentale, sostituibile nei test WPF.</summary>
public interface IDocumentConversionService
{
    Task<DocumentInspection> InspectAsync(string input, IProgress<DocumentConversionProgress> progress, CancellationToken token);
    Task<DocumentConversionResult> ConvertAsync(DocumentInspection input, DocumentConversionRequest request, IProgress<DocumentConversionProgress> progress, CancellationToken token);
    void Release(DocumentInspection input);
}
public interface IDocumentConversionDialogs
{
    string? Open();
    string? Save(string proposed);
    bool ConfirmOverwrite(string path);
    void OpenFolder(string path);
}
