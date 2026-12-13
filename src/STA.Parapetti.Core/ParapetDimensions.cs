using STA.Profilati.Core;
namespace STA.Parapetti.Core;

/// <summary>Quote in m, larghezza dei montanti in mm. Le luci sono distanze fra assi.
/// Le proprietà manuali non consentono di dedurre una larghezza geometrica.</summary>
public static class ParapetDimensions
{
    /// <summary>Sigla della campata con indice in pedice, comune a campi, disegni e tabelle Word.</summary>
    public static string SpanLabel(int number)
    {
        if(number<1)throw new ArgumentOutOfRangeException(nameof(number));
        return "L"+string.Concat(number.ToString(System.Globalization.CultureInfo.InvariantCulture).Select(c=>"₀₁₂₃₄₅₆₇₈₉"[c-'0']));
    }

    public static double? PostWidth(SectionInput section)=>section.Family switch
    {
        "SHS"=>section.H,"CHS"=>section.Diameter,"RHS" or "FLAT"=>section.B,
        "H"=>ProfileCatalog.All.FirstOrDefault(p=>p.Id==section.ProfileId)?.B,
        _=>null
    };
    public static double SpanSum(ParapetProject project)=>project.Spans.Sum();
    public static double? OverallLength(ParapetProject project)=>PostWidth(project.Post) is double width?SpanSum(project)+width/1000:null;
}
