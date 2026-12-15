using System.Globalization;
using STA.Parapetti.Core;
namespace STA.Calcolo.Desktop.ViewModels;

/// <summary>Riga sintetica del componente selezionato. C.S. = capacità/domanda, soddisfatto per C.S. ≥ 1.
/// Il colore non dà un esito favorevole quando restano condizioni di applicabilità da completare.</summary>
public sealed record ParapetVerificationRow(string Label,double DemandValue,double CapacityValue,double Ratio,double SafetyFactor,string Unit,bool Applicable,string Member,bool Available=true)
{
    private static string N(double value)=>double.IsFinite(value)?value.ToString("0.###",CultureInfo.GetCultureInfo("it-IT")):"∞";
    public string Demand=>N(DemandValue)+" "+Unit;
    public string Capacity=>Available?N(CapacityValue)+" "+Unit:"—";
    public string Safety=>Available?N(SafetyFactor):"—";
    public string SafetyBackground=>Applicable&&SafetyFactor>=1?"#DCF1DF":"#F8DAD7";
    public string SafetyForeground=>Applicable&&SafetyFactor>=1?"#1D6634":"#9A2525";
    public string Note=>Member+": "+(!Applicable?"da completare":Ratio>1?"non soddisfatta":"soddisfatta");
    public static IReadOnlyList<ParapetVerificationRow> Build(MemberCheck[] checks,double? limit)
    {
        if(checks.Length==0)return [];
        var bending=checks.MaxBy(c=>c.BendingRatio)!;var shear=checks.MaxBy(c=>c.ShearRatio)!;
        var rows=new List<ParapetVerificationRow>{
            new("Flessione",bending.MEd,bending.MRd,bending.BendingRatio,bending.BendingSafetyFactor,"kNm",bending.Applicable,bending.Name,bending.HasBendingResistance),
            new("Taglio",shear.VEd,shear.VRd,shear.ShearRatio,shear.ShearSafetyFactor,"kN",shear.Applicable,shear.Name)};
        if(limit is double allowed&&checks.Any(c=>c.Deflection is not null))
        {
            var deflection=checks.MaxBy(c=>c.DeflectionRatio??0)!;
            rows.Add(new("Spostamento SLE",deflection.Deflection!.Value,allowed,deflection.DeflectionRatio!.Value,deflection.DeflectionSafetyFactor!.Value,"mm",deflection.Applicable,deflection.Name));
        }
        return rows;
    }
}
