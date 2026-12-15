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
    private readonly Func<string,bool,CatalogProfile[]>? browse;
    private ParapetCatalogViewModel? catalog;
    public ParapetCatalogViewModel? Catalog { get=>catalog; private set { if(Set(ref catalog,value))Changed(nameof(HasCatalog)); } }
    public bool HasCatalog => Catalog is not null;
    private readonly Dictionary<string, ParapetField> fields = [];
    private string family = "SHS", profileId = "HEA 100", axis = "y", name = "SEZ-01", sectionClass = "3";
    private bool effective, restrained, loading, sameFamily;
    private ParapetProposalRow? selectedProposal;
    private IReadOnlyList<ParapetProposalRow> proposals=[];
    private string designStatus="";
    private IReadOnlyList<ParapetVerificationRow> checks=[];
    public IReadOnlyList<ParapetVerificationRow> Checks {get=>checks;private set=>Set(ref checks,value);}
    private bool usePlastic = true;
    private string flatClass = "Non dichiarata";
    public bool UsePlastic { get => usePlastic; set { if (Set(ref usePlastic,value)) Notify(); } }
    public string[] FlatClasses { get; } = ["Non dichiarata","1","2","3"];
    public string FlatClass { get => flatClass; set { if (Set(ref flatClass,value)) Notify(); } }
    public ParapetAnalysisViewModel? Analysis { get; private set; }
    public IReadOnlyList<ParapetSectionPropertyRow> Properties { get; private set; } = [];

    /// <summary>Il riepilogo e le verifiche ricevono la stessa sezione, senza un secondo calcolo con acciaio fisso.</summary>
    public void UpdateChecks(MemberCheck[] members,double? limit,SectionProperties? section)
    {
        Checks = ParapetVerificationRow.Build(members,limit);
        Analysis = section is null ? null : new(section, members.MaxBy(m => m.VEd)!);
        Properties = Analysis?.Properties ?? [];
        Changed(nameof(Analysis));
        Changed(nameof(Properties));
    }
    public ParapetSectionViewModel(Action changed,Func<bool,ParapetProfileProposal[]>? design=null,Func<string,bool,CatalogProfile[]>? browse=null)
    {
        this.changed = changed;this.design=design;this.browse=browse;
        DesignCommand=new(FindProfiles,()=>design is not null);
        UseProfileCommand=new(()=>{if(SelectedProposal is { } proposal)Load(proposal.Section);},()=>SelectedProposal is not null);
        foreach (var (key, label, value) in new[] {
            ("d","Diametro esterno D [mm]","48.3"),("b","Larghezza b [mm]","40"),("h","Altezza sezione h [mm]","40"),("t","Spessore t [mm]","4"),
            ("A","Area A [cm²]","12"),("Iy","Inerzia Iy [cm⁴]","110"),("Iz","Inerzia Iz [cm⁴]","110"),
            ("Py","Wpl,y facoltativo [cm³]",""),("Pz","Wpl,z facoltativo [cm³]",""),
            ("Wy","Modulo Wel,y [cm³]","27.5"),("Wz","Modulo Wel,z [cm³]","27.5"),("AvY","Area taglio asse y [cm²]","5"),("AvZ","Area taglio asse z [cm²]","5") })
            fields[key] = new(label, value, () =>
            {
                if(key is "b" or "h") ResetFlatClass();
                Notify();
            });
    }
    // La dichiarazione si riferisce a quella geometria, asse e acciaio. Non applicarla al profilo modificato.
    public void ResetFlatClass()
    {
        if(!loading && flatClass!=FlatClasses[0]) Set(ref flatClass,FlatClasses[0],nameof(FlatClass));
    }
    private void Notify() { if (!loading) { Changed(nameof(Preview));Changed(nameof(RadiusNote));changed(); } }
    public IReadOnlyList<ParapetChoice> Families { get; } = [new("SHS","SHS · quadrato cavo"),new("RHS","RHS · rettangolare cavo"),new("CHS","CHS · circolare cavo"),new("FLAT","Piatto rettangolare pieno"),new("H","Ad H: HEA / HEB / HEM"),new("CUSTOM","Personalizzata: proprietà")];
    public string Family { get => family; set { if (Set(ref family,value)) { ResetFlatClass(); Changed(nameof(VisibleFields)); Changed(nameof(IsH)); Changed(nameof(IsCustom)); Changed(nameof(IsFlat)); Changed(nameof(NeedsRestraint)); Changed(nameof(RadiusNote)); Notify(); } } }
    public string[] Profiles { get; } = ProfileCatalog.All.Where(p => p.Family.StartsWith("HE",StringComparison.Ordinal)).Select(p=>p.Id).ToArray();
    public string ProfileId { get => profileId; set { if(Set(ref profileId,value)) Notify(); } }
    public string[] Axes { get; } = ["y","z"];
    public string Axis { get => axis; set { if(Set(ref axis,value)) { ResetFlatClass(); Notify(); } } }
    public bool IsH => Family == "H";
    public bool IsCustom => Family == "CUSTOM";
    public bool IsFlat => Family == "FLAT";
    public bool NeedsRestraint => IsH || IsCustom || IsFlat;
    public string Name { get => name; set { if(Set(ref name,value)) Notify(); } }
    public string[] Classes { get; } = ["1","2","3","4"];
    public string SectionClass { get => sectionClass; set { if(Set(ref sectionClass,value)) { Changed(nameof(IsClassFour)); Changed(nameof(VisibleFields)); Notify(); } } }
    public bool IsClassFour => SectionClass=="4";
    public bool Effective { get => effective; set { if(Set(ref effective,value)) Notify(); } }
    public bool Restrained { get => restrained; set { if(Set(ref restrained,value)) Notify(); } }
    public IReadOnlyList<ParapetField> VisibleFields => (Family switch {
        "SHS" => new[]{"h","t"}, "CHS" => ["d","t"], "RHS" => ["b","h","t"], "FLAT" => ["b","h"], "CUSTOM" when IsClassFour => ["A","Iy","Iz","Wy","Wz","AvY","AvZ"],
        "CUSTOM" => ["A","Iy","Iz","Wy","Wz","Py","Pz","AvY","AvZ"], _ => []
    }).Select(k=>fields[k]).ToArray();
    public SectionInput? Preview { get { try { return Build(); } catch(ArgumentException) { return null; } } }
    public ParapetField Field(string key) => fields[key];
    public SectionInput Build()
    {
        var s = new SectionInput { Family=Family, ProfileId=ProfileId, Axis=Axis, Name=Name,
            UsePlasticModulus=UsePlastic, FlatClass=IsFlat && int.TryParse(FlatClass,out int fc)?fc:null,
            SectionClass=int.TryParse(SectionClass,out int c)?c:0, EffectiveProperties=Effective, LaterallyRestrained=Restrained };
        double N(string k) => fields[k].Number();
        if (Family is "RHS" or "SHS") s = s with { B=Family=="SHS"?N("h"):N("b"), H=N("h"), T=N("t"), Radius=ParapetSections.CornerRadius(N("t")) };
        if (Family=="CHS") s=s with {Diameter=N("d"),B=N("d"),H=N("d"),T=N("t"),Radius=N("d")/2};
        if (IsFlat) s=s with {B=N("b"),H=N("h"),T=Math.Min(N("b"),N("h")),Radius=0};
        // Un campo vuoto lascia l'asse privo di modulo plastico, senza inventare proprietà.
        double? OptionalW(string k) => IsClassFour || string.IsNullOrWhiteSpace(fields[k].Text) ? null : N(k)*1000;
        if (IsCustom) s=s with { WplY=OptionalW("Py"),WplZ=OptionalW("Pz"),Area=N("A")*100,Iy=N("Iy")*10000,Iz=N("Iz")*10000,Wy=N("Wy")*1000,Wz=N("Wz")*1000,AvY=N("AvY")*100,AvZ=N("AvZ")*100 };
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
    public IReadOnlyList<ParapetProposalRow> Proposals {get=>proposals;private set=>Set(ref proposals,value);}
    public ParapetProposalRow? SelectedProposal {get=>selectedProposal;set{if(Set(ref selectedProposal,value))UseProfileCommand.Refresh();}}
    public string DesignStatus {get=>designStatus;private set=>Set(ref designStatus,value);}
    /// <summary>Le proposte non restano applicabili dopo una modifica dei dati o dell'altro componente.</summary>
    public void ClearProposals()
    {
        Catalog?.Reset();
        Catalog=null;Proposals=[];SelectedProposal=null;DesignStatus="";
    }
    private void FindProfiles()
    {
        ClearProposals();
        try {
            // Ogni riga descrive la propria sezione, indipendentemente da quella aperta nell'editor.
            Proposals=design!(SameFamily).Select(p=>new ParapetProposalRow(p)).ToArray();
            SelectedProposal=Proposals.FirstOrDefault();
            // Il sagomario si affianca alle sei alternative anche quando nessuna ha superato la verifica.
            if(browse is not null)Catalog=new(Build(),browse,Load);
            DesignStatus=Proposals.Count switch
            {
                0 => "Nessun profilo verificato con i dati e i vincoli selezionati.",
                1 => "Un profilo verificato.",
                _ => $"{Proposals.Count} profili verificati, ordinati per massa."
            };
            if(Proposals.Count>0)DesignStatus+=" I C.S. si riferiscono al modulo in uso. Verificare la disponibilità commerciale.";
            if(!Restrained)DesignStatus+=" Per gli H e i piatti sull’asse forte occorre dichiarare il ritegno.";
        }catch(ArgumentException ex){DesignStatus=ex.Message;}
    }
    public void Load(SectionInput s)
    {
        loading=true;
        try {
            Family=s.Family; ProfileId=s.ProfileId; Axis=s.Axis; Name=s.Name; SectionClass=s.SectionClass.ToString(CultureInfo.InvariantCulture);
            UsePlastic=s.UsePlasticModulus;
            FlatClass=s.FlatClass?.ToString(CultureInfo.InvariantCulture)??FlatClasses[0];
            fields["Py"].Text=(s.WplY/1000)?.ToString("G12",CultureInfo.InvariantCulture)??"";
            fields["Pz"].Text=(s.WplZ/1000)?.ToString("G12",CultureInfo.InvariantCulture)??"";
            Effective=s.EffectiveProperties; Restrained=s.LaterallyRestrained;
            foreach(var (k,v) in new[]{("d",s.Diameter),("b",s.B),("h",s.H),("t",s.T),("A",s.Area/100),("Iy",s.Iy/10000),("Iz",s.Iz/10000),("Wy",s.Wy/1000),("Wz",s.Wz/1000),("AvY",s.AvY/100),("AvZ",s.AvZ/100)})
                fields[k].Text=v.ToString("G12",CultureInfo.InvariantCulture);
        } finally { loading=false; }
        Notify();
    }
}

/// <summary>La classe stabilisce i moduli ammessi. Il metodo usato per i C.S. considera anche
/// la spunta dell’utente. Entrambe le informazioni derivano dal calcolo della singola proposta.</summary>
public sealed record ParapetProposalRow(ParapetProfileProposal Proposal)
{
    public SectionInput Section => Proposal.Section;
    private SectionAnalysis Analysis => Proposal.Properties.Analysis;
    public string Allowed => Analysis.Method switch
    {
        BendingMethod.Unavailable => "—",
        BendingMethod.Effective => "Solo efficace",
        _ => Analysis.CanUsePlastic ? "Elastico e plastico" : "Solo elastico"
    };
    public string Adopted => Analysis.Method switch
    {
        BendingMethod.Plastic => "Plastico",
        BendingMethod.Elastic => "Elastico",
        BendingMethod.Effective => "Efficace",
        _ => "—"
    };
    public bool PlasticUsed => Analysis.Method == BendingMethod.Plastic;
    public string Detail => Analysis.Reason + (PlasticUsed && Proposal.Checks.Any(c=>c.ElasticMRd<c.MEd)
        ? " Con il solo modulo elastico la verifica a flessione non è soddisfatta." : "");
}
