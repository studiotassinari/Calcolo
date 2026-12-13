using STA.Profilati.Core;
namespace STA.Parapetti.Core;

/// <summary>Quote in m, larghezza dei montanti in mm. Le luci sono distanze fra assi.
/// Le proprietà manuali non consentono di dedurre una larghezza geometrica.</summary>
public static class ParapetDimensions
{
    public static double? PostWidth(SectionInput section)=>section.Family switch
    {
        "SHS"=>section.H,"RHS" or "FLAT"=>section.B,
        "H"=>ProfileCatalog.All.FirstOrDefault(p=>p.Id==section.ProfileId)?.B,
        _=>null
    };
    public static double SpanSum(ParapetProject project)=>project.Spans.Sum();
    public static double? OverallLength(ParapetProject project)=>PostWidth(project.Post) is double width?SpanSum(project)+width/1000:null;
}
