using System.Globalization;
using STA.Calcolo.Desktop.Infrastructure;
using STA.Parapetti.Core;

namespace STA.Calcolo.Desktop.ViewModels;

/// <summary>Una matrice commerciale alla volta, separata dalla selezione della graduatoria per massa.
/// Le righe sono dimensioni esterne e le colonne sono gli spessori, tutti in mm.</summary>
public sealed class ParapetCatalogViewModel : ObservableObject
{
    private readonly Func<string,bool,CatalogProfile[]> browse;
    private readonly SectionInput current;
    private CatalogCellViewModel? selected;
    private CatalogMatrix? matrix;
    private bool longSideOnB, onlyImmediate=true, showAvailability, active=true;
    private string family="";
    public RelayCommand ShowChs { get; }
    public RelayCommand ShowShs { get; }
    public RelayCommand ShowRhs { get; }
    public RelayCommand Apply { get; }
    public string Family => family;
    public bool IsRhs => Family=="RHS";
    public bool IsOpen => Matrix!=null;
    public bool LongSideOnB { get=>longSideOnB; set { if(Set(ref longSideOnB,value)&&IsRhs)Refresh(); } }
    public bool OnlyImmediate
    {
        get=>onlyImmediate;
        set
        {
            if(!Set(ref onlyImmediate,value))return;
            Changed(nameof(EmptyCellNote));
            // Il filtro commerciale non cambia le azioni né l’orientamento della sezione selezionata.
            Refresh(selected?.Profile);
        }
    }
    /// <summary>Cambia solo lo sfondo delle celle, senza ricalcolare i profili né spostare la selezione.</summary>
    public bool ShowAvailability
    {
        get=>showAvailability;
        set
        {
            if(!Set(ref showAvailability,value))return;
            Changed(nameof(Detail));
            if(Matrix is null)return;
            foreach(var cell in Matrix.Rows.SelectMany(row=>row.Cells))
                cell?.SetAvailabilityColors(value);
        }
    }
    public string EmptyCellNote => OnlyImmediate ? "Cella vuota  fuori catalogo o non immediata" : "Cella vuota  fuori catalogo";
    public CatalogMatrix? Matrix { get=>matrix; private set { if(Set(ref matrix,value))Changed(nameof(IsOpen)); } }
    public string Heading => $"{Family}   ·   EN {(Family=="CHS"?"10210":"10219")}   ·   asse {current.Axis}   ·   {Matrix?.Rows.Length} dimensioni";
    public string Selection => selected?.Caption??"Seleziona un C.S. per vedere i dettagli del profilo.";
    public string Detail => selected?.Info??(ShowAvailability
        ? "Lo sfondo indica la disponibilità da sagomario. Il colore del C.S. indica l’esito della verifica."
        : "Il C.S. è il minimo delle verifiche attive. Lo sfondo indica se il profilo è verificato.");
    public CatalogCellViewModel? Selected => selected;

    public ParapetCatalogViewModel(SectionInput current,Func<string,bool,CatalogProfile[]> browse,Action<SectionInput> apply)
    {
        this.current=current;
        this.browse=browse;
        longSideOnB=current.B==current.H ? current.Axis=="z" : current.B>current.H;
        ShowChs=new(()=>Show("CHS"));ShowShs=new(()=>Show("SHS"));ShowRhs=new(()=>Show("RHS"));
        Apply=new(()=>apply(selected!.Profile.Proposal!.Section),()=>active&&selected?.Profile.Passed==true);
        if(current.Family is "CHS" or "SHS" or "RHS")Show(current.Family);
    }

    private void Show(string name)
    {
        if(!active)return;
        family=Family==name?"":name;
        Changed(nameof(Family));Changed(nameof(IsRhs));
        Refresh();
    }

    private void Refresh(CatalogProfile? previous=null)
    {
        Select(null);
        if(!active||Family.Length==0){Matrix=null;return;}
        var profiles=browse(Family,LongSideOnB).Where(p=>!OnlyImmediate||p.Supply==SupplyTime.Immediate).ToArray();
        // L'insieme degli spessori è l'unione delle pagine: celle assenti nel PDF sempre vuote.
        var thicknesses=profiles.Select(p=>p.Thickness).Distinct().Order().ToArray();
        var rows=profiles.GroupBy(p=>(p.Major,p.Minor)).Select(group=>
        {
            var size=group.Key;
            string label=IsRhs?$"{N(size.Major)} × {N(size.Minor)}":N(size.Major);
            var cells=group.ToDictionary(p=>p.Thickness,p=>new CatalogCellViewModel(p,Select,ShowAvailability));
            return new CatalogRow(label,thicknesses.Select(t=>cells.GetValueOrDefault(t)).ToArray());
        }).ToArray();
        string dimension=Family switch {"CHS"=>"Ø","SHS"=>"Lato",_=>LongSideOnB?"b × h":"h × b"};
        if(previous!=null)
            Select(rows.SelectMany(r=>r.Cells).FirstOrDefault(c=>c!=null&&c.Profile.Major==previous.Major&&
                c.Profile.Minor==previous.Minor&&c.Profile.Thickness==previous.Thickness));
        Matrix=new(dimension,thicknesses.Select(N).ToArray(),rows);
        Changed(nameof(Heading));
    }

    private void Select(CatalogCellViewModel? cell)
    {
        if(selected!=null)selected.IsSelected=false;
        selected=cell;
        if(selected!=null)selected.IsSelected=true;
        Changed(nameof(Selection));Changed(nameof(Detail));Changed(nameof(Selected));Apply.Refresh();
    }

    // Una modifica del progetto rende inutilizzabile anche una selezione fatta prima del ricalcolo.
    public void Reset(){active=false;Select(null);Matrix=null;}
    internal static string N(double value)=>value.ToString("0.###",CultureInfo.GetCultureInfo("it-IT"));
}

public sealed record CatalogMatrix(string Dimension,string[] Thicknesses,CatalogRow[] Rows);
public sealed record CatalogRow(string Size,CatalogCellViewModel?[] Cells);

/// <summary>Il testo indica sempre l'esito strutturale prima degli arrotondamenti.
/// Lo sfondo può indicare l'esito o una delle quattro classi commerciali del sagomario.</summary>
public sealed class CatalogCellViewModel : ObservableObject
{
    private bool selected;
    public bool IsSelected { get=>selected; set=>Set(ref selected,value); }
    public CatalogProfile Profile { get; }
    public RelayCommand Select { get; }
    public string Caption { get; }
    public string Info { get; }
    public string Hint => Caption+Environment.NewLine+Info;
    public string Value { get; }
    public string Foreground => Profile.Safety is null?"#475463":Profile.Passed?"#103F32":"#8A181B";
    // La legenda della vista usa gli stessi colori. Il trattino è una verifica sospesa, non un esito negativo.
    public const string VerifiedColor="#9AE8BC", FailedColor="#FFCCCC", PendingColor="#E4EAEE";
    public const string ImmediateColor="#58D897", ShortColor="#BBE38A", MediumColor="#FFED80", OrderColor="#FFBE8C";
    private bool availabilityColors;
    public string Background => !availabilityColors
        ? Profile.Safety is null ? PendingColor : Profile.Passed ? VerifiedColor : FailedColor
        : Profile.Supply switch
    {
        SupplyTime.Immediate=>ImmediateColor, SupplyTime.Short=>ShortColor,
        SupplyTime.Medium=>MediumColor, _=>OrderColor
    };

    internal void SetAvailabilityColors(bool enabled)
    {
        availabilityColors=enabled;
        Changed(nameof(Background));
    }

    public CatalogCellViewModel(CatalogProfile profile,Action<CatalogCellViewModel> select,bool showAvailability)
    {
        availabilityColors=showAvailability;
        Profile=profile;Select=new(()=>select(this));
        var it=CultureInfo.GetCultureInfo("it-IT");
        // Evitare che la stampa a tre decimali trasformi 0,9999 in una falsa verifica positiva.
        static string Cs(double v)=>v is >=0.9995 and <1?"<1":v.ToString("0.000",CultureInfo.GetCultureInfo("it-IT"));
        Value=profile.Safety is double cs ? Cs(cs) : "—";
        string supply=profile.Supply switch
        {
            SupplyTime.Immediate=>"Disponibilità immediata",SupplyTime.Short=>"Tempi brevi",
            SupplyTime.Medium=>"Tempi medi",_=>"Su ordinazione"
        };
        var p=profile.Proposal;
        string size=profile.Major==profile.Minor?profile.Major.ToString(it):$"{profile.Major.ToString(it)} × {profile.Minor.ToString(it)}";
        // Il sagomario usa la virgola decimale anche per diametri e raggi frazionari.
        string name=p?.Name.Replace('.',',')??$"{size} × {profile.Thickness.ToString(it)} mm";
        Caption=$"{name}   ·   {supply}   ·   "+(profile.Safety is null?"Da completare":profile.Passed?"Verificato":"Non verificato");
        if(profile.Warning!=null||p==null){Info=profile.Warning??"Verifica non disponibile.";return;}
        var row=new ParapetProposalRow(p);
        Info=$"Classe {p.Properties.Analysis.Class}   ·   {row.Adopted}   ·   C.S.ₘ {Cs(p.BendingSafetyFactor)}   ·   C.S.ᵥ {Cs(p.ShearSafetyFactor)}"+
            (p.DeflectionSafetyFactor is double d?$"   ·   C.S. SLE {Cs(d)}":"")+$"   ·   {p.Mass.ToString("0.00",it)} kg/m";
    }
}
