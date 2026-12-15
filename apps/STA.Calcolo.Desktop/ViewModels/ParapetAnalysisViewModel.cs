using System.Globalization;
using STA.Parapetti.Core;
namespace STA.Calcolo.Desktop.ViewModels;

/// <summary>Valori della verifica locale per il componente attivo. Solo qui si arrotondano i rapporti
/// e si convertono mm³ e mm⁴ nelle unità del sagomario.</summary>
public sealed class ParapetAnalysisViewModel(SectionProperties section, MemberCheck critical)
{
    private SectionAnalysis Data => section.Analysis;
    private static string N(double n) => n.ToString("0.###",CultureInfo.GetCultureInfo("it-IT"));
    private static string W(double? n) => n is double w ? N(w/1000) : "—";
    // Il rapporto è solo geometrico. La sua disponibilità non autorizza il ricorso a Wpl.
    private string Factor(double? wp, double we) => !Effective && wp is double value ? N(value/we) : "—";
    public bool Effective => Data.Method == BendingMethod.Effective;
    public string ElasticSuffix => Effective ? "eff" : "el";
    public string ElasticMomentSuffix => Effective ? "eff,Rd" : "el,Rd";
    public ParapetSectionPropertyRow[] Properties =>
        [new("y"+(section.Axis=="y"?" · scelto":""),W(section.Wy),W(Data.WplY),Factor(Data.WplY,section.Wy),N(section.Iy/10000)),
         new("z"+(section.Axis=="z"?" · scelto":""),W(section.Wz),W(Data.WplZ),Factor(Data.WplZ,section.Wz),N(section.Iz/10000))];
    public string Context => $"Asse {section.Axis}   ·   fy = {N(Data.Fy)} MPa   ·   ε = {N(Data.Epsilon)}";
    public bool HasParts => Data.Parts.Length > 0;
    public string RatioName => Data.Parts.Length == 1 ? "D/t" : "c/t";
    public ParapetPartRow[] Rows => Data.Parts.Select(p => new ParapetPartRow(p.Name,
        $"{N(p.Width)} / {N(p.Thickness)}",N(p.Ratio),N(p.Limit1),N(p.Limit2),N(p.Limit3),p.Class)).ToArray();
    public string Classification => Data.Class is int k ? $"Classe {k}" + (HasParts ? "" : " dichiarata") : "Classe da dichiarare";
    public string Verdict => Data.CanUsePlastic ? "Wpl ammesso" :
        Data.Class is 3 or 4 ? "Wpl non ammesso" : "Wpl non disponibile";
    public string Tint => !section.LocalValid ? "#FCE5E2" : Data.CanUsePlastic ? "#DDF2E6" : "#FFF0CE";
    public string Ink => !section.LocalValid ? "#922F29" : Data.CanUsePlastic ? "#116040" : "#795000";
    public bool PlasticUsed => Data.Method == BendingMethod.Plastic;
    public string ElasticStatus => !section.LocalValid ? "Solo lordo" : PlasticUsed ? "Confronto" : "In uso";
    public string PlasticStatus => PlasticUsed ? "In uso" : Data.CanUsePlastic ? "Confronto" : "Escluso";
    public string ElasticModulus => W(section.W) + " cm³";
    public string ElasticResistance => N(critical.ElasticMRd) + " kNm";
    public string PlasticModulus => section.PlasticW.HasValue ? W(section.PlasticW) + " cm³" : "—";
    public string PlasticResistance => critical.PlasticMRd is double m ? N(m) + " kNm" : "—";
    // I due rapporti usano i valori non arrotondati dell’asse scelto. Il modulo è una proprietà geometrica,
    // mentre il rapporto delle resistenze richiede Mpl,Rd ammesso e un denominatore non nullo.
    public string ModulusRatio => section.ShapeFactor is double k ? N(k) : "—";
    public string MomentRatio => critical.PlasticMRd is double m && critical.ElasticMRd > 0
        ? N(m/critical.ElasticMRd) : "—";
    public string Detail => Data.Reason + (section.StabilityValid ? "" : " Stabilità da verificare separatamente.");
    public string Basis => HasParts ? "NTC 2018 §4.2.3.1  ·  Governa la classe più alta." : "Proprietà riferite all’asse di flessione scelto.";
}

public sealed record ParapetSectionPropertyRow(string Axis,string ElasticModulus,string PlasticModulus,string ShapeFactor,string Inertia);
public sealed record ParapetPartRow(string Part,string Dimensions,string Ratio,string First,string Second,string Third,int Class);
