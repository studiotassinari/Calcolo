using System.Globalization;
using STA.Calcolo.Desktop.Infrastructure;
using STA.Parapetti.Core;
using STA.Profilati.Core;
namespace STA.Calcolo.Desktop.ViewModels;

/// <summary>Editor indipendente di montante o mancorrente. Le proprietà manuali esposte in cm vengono convertite in mm nel core.</summary>
public sealed class ParapetSectionViewModel : ObservableObject
{
    private readonly Action changed;
    private readonly Dictionary<string, ParapetField> fields = [];
    private string family = "SHS", profileId = "HEA 100", axis = "y", name = "SEZ-01", sectionClass = "3";
    private bool effective, restrained, loading;
    public ParapetSectionViewModel(Action changed)
    {
        this.changed = changed;
        foreach (var (key, label, value) in new[] {
            ("b","Larghezza b [mm]","80"),("h","Altezza sezione h [mm]","80"),("t","Spessore t [mm]","4"),("r","Raggio esterno r [mm]","8"),
            ("A","Area A [cm²]","12"),("Iy","Inerzia Iy [cm⁴]","110"),("Iz","Inerzia Iz [cm⁴]","110"),
            ("Wy","Modulo Wel,y [cm³]","27.5"),("Wz","Modulo Wel,z [cm³]","27.5"),("AvY","Area taglio asse y [cm²]","5"),("AvZ","Area taglio asse z [cm²]","5") })
            fields[key] = new(label, value, Notify);
    }
    private void Notify() { if (!loading) { Changed(nameof(Preview)); changed(); } }
    public IReadOnlyList<ParapetChoice> Families { get; } = [new("SHS","Scatolare quadrato"),new("RHS","Scatolare rettangolare"),new("H","Ad H: HEA / HEB / HEM"),new("CUSTOM","Personalizzata: proprietà")];
    public string Family { get => family; set { if (Set(ref family,value)) { Changed(nameof(VisibleFields)); Changed(nameof(IsH)); Changed(nameof(IsCustom)); Changed(nameof(NeedsRestraint)); Notify(); } } }
    public string[] Profiles { get; } = ProfileCatalog.All.Where(p => p.Family.StartsWith("HE",StringComparison.Ordinal)).Select(p=>p.Id).ToArray();
    public string ProfileId { get => profileId; set { if(Set(ref profileId,value)) Notify(); } }
    public string[] Axes { get; } = ["y","z"];
    public string Axis { get => axis; set { if(Set(ref axis,value)) Notify(); } }
    public bool IsH => Family == "H";
    public bool IsCustom => Family == "CUSTOM";
    public bool NeedsRestraint => IsH || IsCustom;
    public string Name { get => name; set { if(Set(ref name,value)) Notify(); } }
    public string[] Classes { get; } = ["1","2","3","4"];
    public string SectionClass { get => sectionClass; set { if(Set(ref sectionClass,value)) Notify(); } }
    public bool Effective { get => effective; set { if(Set(ref effective,value)) Notify(); } }
    public bool Restrained { get => restrained; set { if(Set(ref restrained,value)) Notify(); } }
    public IReadOnlyList<ParapetField> VisibleFields => (Family switch {
        "SHS" => new[]{"h","t","r"}, "RHS" => ["b","h","t","r"], "CUSTOM" => ["A","Iy","Iz","Wy","Wz","AvY","AvZ"], _ => []
    }).Select(k=>fields[k]).ToArray();
    public SectionInput? Preview { get { try { return Build(); } catch(ArgumentException) { return null; } } }
    public ParapetField Field(string key) => fields[key];
    public SectionInput Build()
    {
        var s = new SectionInput { Family=Family, ProfileId=ProfileId, Axis=Axis, Name=Name,
            SectionClass=int.TryParse(SectionClass,out int c)?c:0, EffectiveProperties=Effective, LaterallyRestrained=Restrained };
        double N(string k) => fields[k].Number();
        if (Family is "RHS" or "SHS") s = s with { B=Family=="SHS"?N("h"):N("b"), H=N("h"), T=N("t"), Radius=N("r") };
        if (IsCustom) s=s with { Area=N("A")*100,Iy=N("Iy")*10000,Iz=N("Iz")*10000,Wy=N("Wy")*1000,Wz=N("Wz")*1000,AvY=N("AvY")*100,AvZ=N("AvZ")*100 };
        return s;
    }
    public void Load(SectionInput s)
    {
        loading=true;
        try {
            Family=s.Family; ProfileId=s.ProfileId; Axis=s.Axis; Name=s.Name; SectionClass=s.SectionClass.ToString(CultureInfo.InvariantCulture);
            Effective=s.EffectiveProperties; Restrained=s.LaterallyRestrained;
            foreach(var (k,v) in new[]{("b",s.B),("h",s.H),("t",s.T),("r",s.Radius),("A",s.Area/100),("Iy",s.Iy/10000),("Iz",s.Iz/10000),("Wy",s.Wy/1000),("Wz",s.Wz/1000),("AvY",s.AvY/100),("AvZ",s.AvZ/100)})
                fields[k].Text=v.ToString("G12",CultureInfo.InvariantCulture);
        } finally { loading=false; }
        Notify();
    }
}
