namespace STA.Calcolo.Desktop.ViewModels;

/// <summary>Stato persistente della finestra WebView2 quando il modulo viene chiuso e riaperto.</summary>
public sealed class WallBendingSession
{
    public string? Input { get; set; }
    public string SourceName { get; set; } = "";
}
