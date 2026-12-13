using System.Globalization;
using STA.Calcolo.Desktop.Infrastructure;
namespace STA.Calcolo.Desktop.ViewModels;

/// <summary>Campo testuale con parsing esplicito: una digitazione incompleta invalida i risultati anziché mantenere il vecchio numero.</summary>
public sealed class ParapetField(string label, string value, Action changed) : ObservableObject
{
    private string text = value;
    private bool isEditable=true;
    public bool IsEditable {get=>isEditable;set=>Set(ref isEditable,value);}
    public string Label { get; } = label;
    public string Text { get => text; set { if (Set(ref text, value)) changed(); } }
    public double Number()
    {
        if (!double.TryParse(Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) || !double.IsFinite(n))
            throw new ArgumentException(Label + ": numero non valido.");
        return n;
    }
}
public sealed record ParapetChoice(string Id, string Label);
