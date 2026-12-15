using System.Text.Json;
namespace STA.Parapetti.Core;

/// <summary>Legenda commerciale della Fondazione Promozione Acciaio. Non rappresenta una giacenza in tempo reale.</summary>
public enum SupplyTime { Immediate, Short, Medium, Order }

/// <summary>Una cella colorata del catalogo, con dimensioni in mm. Si conserva anche la combinazione
/// non verificata o fuori campo, evitando di confondere la reperibilità con la sicurezza.</summary>
public sealed record CatalogProfile(double Major, double Minor, double Thickness, SupplyTime Supply,
    ParapetProfileProposal? Proposal, string? Warning)
{
    // Governa il minore dei coefficienti di tutti gli elementi e delle verifiche attive.
    public double? Safety => Proposal is { } p && p.Checks.All(c=>c.Applicable)
        ? Math.Min(Math.Min(p.BendingSafetyFactor,p.ShearSafetyFactor),p.DeflectionSafetyFactor??double.PositiveInfinity)
        : null;
    public bool Passed => Proposal is { } p && p.Checks.All(c=>c.Passed);
}

/// <summary>Dimensioni e disponibilità ricavate dai sagomari CHS EN 10210, SHS e RHS EN 10219.
/// Ogni riga ha almeno una casella a disponibilità immediata. Gli spessori associati a ciascun colore
/// sono quelli nominali dell’intestazione, senza aggiungere le varianti asteriscate.</summary>
public static class ParapetCatalog
{
    private sealed record Size(string Family,double Major,double Minor,double[] Immediate,double[] Short,
        double[] Medium,double[] Order);
    private static readonly Lazy<Size[]> Sizes = new(() =>
    {
        using var source=typeof(ParapetCatalog).Assembly.GetManifestResourceStream("ParapetCatalog.json")
            ?? throw new InvalidOperationException("Sagomario commerciale non disponibile.");
        return JsonSerializer.Deserialize<Size[]>(source)??throw new InvalidOperationException("Sagomario commerciale vuoto.");
    });

    public static CatalogProfile[] Evaluate(ParapetProject project,ParapetMember member,string family,bool longSideOnB)
    {
        if(family is not ("CHS" or "SHS" or "RHS"))throw new ArgumentException("Famiglia tubolare non riconosciuta.");
        if(member==ParapetMember.Handrail&&!project.HandrailEnabled)throw new ArgumentException("Attivare il mancorrente.");
        var reference=ParapetCalculator.Calculate(project);
        var current=member==ParapetMember.Post?project.Post:project.Handrail;
        var profiles=new List<CatalogProfile>();
        foreach(var size in Sizes.Value.Where(s=>s.Family==family&&s.Immediate.Length>0))
        {
            // Le dimensioni del catalogo restano in ordine maggiore × minore, la posa definisce b e h.
            double b=longSideOnB?size.Major:size.Minor, h=longSideOnB?size.Minor:size.Major;
            foreach(var (supply,thicknesses) in new[]{(SupplyTime.Immediate,size.Immediate),(SupplyTime.Short,size.Short),
                (SupplyTime.Medium,size.Medium),(SupplyTime.Order,size.Order)})
            foreach(double t in thicknesses)
            {
                var input=new SectionInput
                {
                    Family=family, B=b, H=h, T=t, Axis=current.Axis, UsePlasticModulus=current.UsePlasticModulus,
                    LaterallyRestrained=current.LaterallyRestrained,
                    Diameter=family=="CHS"?size.Major:current.Diameter,
                    Radius=family=="CHS"?size.Major/2:ParapetSections.CornerRadius(t)
                };
                try
                {
                    var p=ParapetDesigner.Evaluate(project,reference,member,input);
                    profiles.Add(new(size.Major,size.Minor,t,supply,p,p.Properties.LocalValid?null:p.Properties.Analysis.Reason));
                }
                catch(ArgumentException ex)
                {
                    // Alcuni spessori commerciali non sono compatibili con il modello di raccordo automatico.
                    profiles.Add(new(size.Major,size.Minor,t,supply,null,ex.Message));
                }
            }
        }
        return profiles.ToArray();
    }
}
