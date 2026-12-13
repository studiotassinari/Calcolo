using System.Globalization;
using STA.Calcolo.Desktop.Infrastructure;
using STA.Parapetti.Core;
using STA.Profilati.Core;
namespace STA.Calcolo.Desktop.ViewModels;

/// <summary>Editor indipendente di montante o mancorrente. Le proprietà manuali esposte in cm vengono convertite in mm nel core.</summary>
public sealed class ParapetSectionViewModel : ObservableObject
{
    private readonly Action changed;
    private readonly Func<bool,ParapetProfileProposal[]>? design;
    private readonly Dictionary<string, ParapetField> fields = [];
    private string family = "SHS", profileId = "HEA 100", axis = "y", name = "SEZ-01", sectionClass = "3";
    private bool effective, restrained, loading, sameFamily;
    private ParapetProfileProposal? selectedProposal;
    private IReadOnlyList<ParapetProfileProposal> proposals=[];
    private string designStatus="";
    private IReadOnlyList<ParapetVerificationRow> checks=[];
    public IReadOnlyList<ParapetVerificationRow> Checks {get=>checks;private set=>Set(ref checks,value);}
    public void UpdateChecks(MemberCheck[] members,double? limit)=>Checks=ParapetVerificationRow.Build(members,limit);
    public ParapetSectionViewModel(Action changed,Func<bool,ParapetProfileProposal[]>? design=null)
    {
        this.changed = changed;this.design=design;
        DesignCommand=new(FindProfiles,()=>design is not null);
        UseProfileCommand=new(()=>{if(SelectedProposal is { } proposal)Load(proposal.Section);},()=>SelectedProposal is not null);
        foreach (var (key, label, value) in new[] {
            ("d","Diametro esterno D [mm]","48.3"),("b","Larghezza b [mm]","40"),("h","Altezza sezione h [mm]","40"),("t","Spessore t [mm]","4"),
            ("A","Area A [cm²]","12"),("Iy","Inerzia Iy [cm⁴]","110"),("Iz","Inerzia Iz [cm⁴]","110"),
            ("Wy","Modulo Wel,y [cm³]","27.5"),("Wz","Modulo Wel,z [cm³]","27.5"),("AvY","Area taglio asse y [cm²]","5"),("AvZ","Area taglio asse z [cm²]","5") })
            fields[key] = new(label, value, Notify);
    }
    private void Notify() { if (!loading) { Changed(nameof(Preview));Changed(nameof(RadiusNote));Changed(nameof(Properties)); changed(); } }
    public IReadOnlyList<ParapetChoice> Families { get; } = [new("SHS","SHS · quadrato cavo"),new("RHS","RHS · rettangolare cavo"),new("CHS","CHS · circolare cavo"),new("FLAT","Piatto rettangolare pieno"),new("H","Ad H: HEA / HEB / HEM"),new("CUSTOM","Personalizzata: proprietà")];
    public string Family { get => family; set { if (Set(ref family,value)) { Changed(nameof(VisibleFields)); Changed(nameof(IsH)); Changed(nameof(IsCustom)); Changed(nameof(IsFlat)); Changed(nameof(NeedsRestraint)); Changed(nameof(RadiusNote)); Notify(); } } }
    public string[] Profiles { get; } = ProfileCatalog.All.Where(p => p.Family.StartsWith("HE",StringComparison.Ordinal)).Select(p=>p.Id).ToArray();
    public string ProfileId { get => profileId; set { if(Set(ref profileId,value)) Notify(); } }
    public string[] Axes { get; } = ["y","z"];
    public string Axis { get => axis; set { if(Set(ref axis,value)) Notify(); } }
    public bool IsH => Family == "H";
    public bool IsCustom => Family == "CUSTOM";
    public bool IsFlat => Family == "FLAT";
    public bool NeedsRestraint => IsH || IsCustom || IsFlat;
    public string Name { get => name; set { if(Set(ref name,value)) Notify(); } }
    public string[] Classes { get; } = ["1","2","3","4"];
    public string SectionClass { get => sectionClass; set { if(Set(ref sectionClass,value)) Notify(); } }
    public bool Effective { get => effective; set { if(Set(ref effective,value)) Notify(); } }
    public bool Restrained { get => restrained; set { if(Set(ref restrained,value)) Notify(); } }
    public IReadOnlyList<ParapetField> VisibleFields => (Family switch {
        "SHS" => new[]{"h","t"}, "CHS" => ["d","t"], "RHS" => ["b","h","t"], "FLAT" => ["b","h"], "CUSTOM" => ["A","Iy","Iz","Wy","Wz","AvY","AvZ"], _ => []
    }).Select(k=>fields[k]).ToArray();
    public SectionInput? Preview { get { try { return Build(); } catch(ArgumentException) { return null; } } }
    /// <summary>Proprietà geometriche in cm³ e cm⁴, identiche a quelle usate dal core. fy non influisce su I e Wel.</summary>
    public IReadOnlyList<ParapetSectionPropertyRow> Properties
    {
        get {
            try {
                var p=ParapetSections.Calculate(Build(),275);
                string N(double v)=>v.ToString("0.###",CultureInfo.GetCultureInfo("it-IT"));
                return [new("y"+(Axis=="y"?" · scelto":""),N(p.Wy/1000),N(p.Iy/10000)),new("z"+(Axis=="z"?" · scelto":""),N(p.Wz/1000),N(p.Iz/10000))];
            }catch(ArgumentException){return [];}
        }
    }
    public ParapetField Field(string key) => fields[key];
    public SectionInput Build()
    {
        var s = new SectionInput { Family=Family, ProfileId=ProfileId, Axis=Axis, Name=Name,
            SectionClass=int.TryParse(SectionClass,out int c)?c:0, EffectiveProperties=Effective, LaterallyRestrained=Restrained };
        double N(string k) => fields[k].Number();
        if (Family is "RHS" or "SHS") s = s with { B=Family=="SHS"?N("h"):N("b"), H=N("h"), T=N("t"), Radius=ParapetSections.CornerRadius(N("t")) };
        if (Family=="CHS") s=s with {Diameter=N("d"),B=N("d"),H=N("d"),T=N("t"),Radius=N("d")/2};
        if (IsFlat) s=s with {B=N("b"),H=N("h"),T=Math.Min(N("b"),N("h")),Radius=0};
        if (IsCustom) s=s with { Area=N("A")*100,Iy=N("Iy")*10000,Iz=N("Iz")*10000,Wy=N("Wy")*1000,Wz=N("Wz")*1000,AvY=N("AvY")*100,AvZ=N("AvZ")*100 };
        return s;
    }
    public string RadiusNote
    {
        get {
            if(Family is not ("SHS" or "RHS"))return "";
            try{return $"Raggio esterno automatico: {ParapetSections.CornerRadius(fields["t"].Number()):0.##} mm (EN 10219-2).";}
            catch(ArgumentException){return "Raggio automatico: inserire uno spessore valido.";}
        }
    }
    public RelayCommand DesignCommand {get;}
    public RelayCommand UseProfileCommand {get;}
    public bool SameFamily {get=>sameFamily;set{if(Set(ref sameFamily,value))ClearProposals();}}
    public IReadOnlyList<ParapetProfileProposal> Proposals {get=>proposals;private set=>Set(ref proposals,value);}
    public ParapetProfileProposal? SelectedProposal {get=>selectedProposal;set{if(Set(ref selectedProposal,value))UseProfileCommand.Refresh();}}
    public string DesignStatus {get=>designStatus;private set=>Set(ref designStatus,value);}
    /// <summary>Le proposte non restano applicabili dopo una modifica dei dati o dell'altro componente.</summary>
    public void ClearProposals(){Proposals=[];SelectedProposal=null;DesignStatus="";}
    private void FindProfiles()
    {
        ClearProposals();
        try {
            Proposals=design!(SameFamily);SelectedProposal=Proposals.FirstOrDefault();
            DesignStatus=Proposals.Count>=3?$"{Proposals.Count} alternative verificate per questo componente, ordinate per massa."
                :$"Trovate {Proposals.Count} alternative verificate: non vengono proposti profili non verificati.";
            DesignStatus+=" C.S. ≥ 1. Per H e piatti sull'asse forte occorre il ritegno dichiarato. Dimensioni nominali: confermare la disponibilità commerciale.";
        }catch(ArgumentException ex){DesignStatus=ex.Message;}
    }
    public void Load(SectionInput s)
    {
        loading=true;
        try {
            Family=s.Family; ProfileId=s.ProfileId; Axis=s.Axis; Name=s.Name; SectionClass=s.SectionClass.ToString(CultureInfo.InvariantCulture);
            Effective=s.EffectiveProperties; Restrained=s.LaterallyRestrained;
            foreach(var (k,v) in new[]{("d",s.Diameter),("b",s.B),("h",s.H),("t",s.T),("A",s.Area/100),("Iy",s.Iy/10000),("Iz",s.Iz/10000),("Wy",s.Wy/1000),("Wz",s.Wz/1000),("AvY",s.AvY/100),("AvZ",s.AvZ/100)})
                fields[k].Text=v.ToString("G12",CultureInfo.InvariantCulture);
        } finally { loading=false; }
        Notify();
    }
}

public sealed record ParapetSectionPropertyRow(string Axis,string ElasticModulus,string Inertia);
