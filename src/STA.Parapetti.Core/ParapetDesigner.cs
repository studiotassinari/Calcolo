using STA.Profilati.Core;
namespace STA.Parapetti.Core;

public enum ParapetMember { Post, Handrail }

/// <summary>Alternativa verificata per il solo componente scelto; massa in kg/m e coefficienti di sicurezza adimensionali.</summary>
public sealed record ParapetProfileProposal(SectionInput Section, SectionProperties Properties, MemberCheck[] Checks)
{
    public string Name => Properties.Name;
    public double Mass => ParapetWeights.PerMetre(Properties.Area);
    public double BendingSafetyFactor => Checks.Min(c=>c.BendingSafetyFactor);
    public double ShearSafetyFactor => Checks.Min(c=>c.ShearSafetyFactor);
    public double? DeflectionSafetyFactor => Checks.Any(c=>c.DeflectionSafetyFactor is not null)?Checks.Min(c=>c.DeflectionSafetyFactor):null;
    public double Utilization => Checks.Max(c=>Math.Max(Math.Max(c.ShearRatio,c.BendingRatio),c.DeflectionRatio??0));
}

/// <summary>Ricerca di dimensioni nominali o profili H da sagomario, senza cambiare automaticamente la scelta dell'utente.
/// Le azioni della trave prismatica sono indipendenti dall'EI uniforme: vengono risolte una volta sola per ogni ricerca.</summary>
public static class ParapetDesigner
{
    public static ParapetProfileProposal[] Find(ParapetProject project,ParapetMember member,bool sameFamily=false,int count=6)
    {
        if(member==ParapetMember.Handrail&&!project.HandrailEnabled)throw new ArgumentException("Attivare il mancorrente prima di progettarne il profilo.");
        if(count<3||count>20)throw new ArgumentException("Richiedere da 3 a 20 alternative.");
        var reference=ParapetCalculator.Calculate(project);
        var current=member==ParapetMember.Post?project.Post:project.Handrail;
        if(sameFamily&&current.Family=="CUSTOM")throw new ArgumentException("Per proprietà personalizzate scegliere la ricerca in tutte le famiglie.");
        var alternatives=new List<ParapetProfileProposal>();
        foreach(var section in Candidates(current).Where(s=>!sameFamily||s.Family==current.Family))
        {
            try
            {
                var proposal=Evaluate(project,reference,member,section);
                if(proposal.Checks.All(c=>c.Passed))alternatives.Add(proposal);
            }
            catch(ArgumentException){continue;}
        }
        // Alternative distinte, ordinate per massa; l'applicazione resta un comando esplicito.
        return alternatives.OrderBy(p=>p.Mass).ThenBy(p=>p.Name,StringComparer.Ordinal).Take(count).ToArray();
    }

    /// <summary>Stessa verifica per il sagomario e la graduatoria. Per ogni famiglia si risolve la trave
    /// una sola volta. A parità di carico lo spostamento della mensola varia come l’inverso di I.</summary>
    internal static ParapetProfileProposal Evaluate(ParapetProject project, ParapetResult reference,
        ParapetMember member, SectionInput section)
    {
        var properties=ParapetSections.Calculate(section,project.Fy);
        MemberCheck[] checks=member==ParapetMember.Post
            ? reference.Posts.Select(c=>ParapetCalculator.Check(c.Name,c.VEd,c.MEd,properties,project,
                c.Deflection*reference.PostSection.I/properties.I)).ToArray()
            : [ParapetCalculator.Check("Mancorrente",reference.Handrail!.VEd,reference.Handrail.MEd,properties,project,null)];
        return new(section,properties,checks);
    }

    private static IEnumerable<SectionInput> Candidates(SectionInput current)
    {
        double[] sides=[20,25,30,35,40,45,50,60,70,80,90,100,120,140,150,160,180,200,220,250,300];
        double[] thicknesses=[2,2.5,3,4,5,6,8,10,12.5];
        foreach(double side in sides)foreach(double t in thicknesses)
            if(2*ParapetSections.CornerRadius(t)<side)
                yield return current with{Family="SHS",B=side,H=side,T=t,Radius=ParapetSections.CornerRadius(t)};
        (double B,double H)[] rectangles=[(20,40),(30,40),(30,50),(40,60),(40,80),(50,80),(50,100),(60,100),
            (40,120),(60,120),(80,120),(80,140),(100,150),(80,160),(100,200),(150,200),(100,250),(150,250),(150,300),(200,300)];
        foreach(var (b,h) in rectangles)foreach(double t in thicknesses)
            if(2*ParapetSections.CornerRadius(t)<b)
            {
                yield return current with{Family="RHS",B=b,H=h,T=t,Radius=ParapetSections.CornerRadius(t)};
                yield return current with{Family="RHS",B=h,H=b,T=t,Radius=ParapetSections.CornerRadius(t)};
            }
        // Diametri nominali usuali; la disponibilità commerciale delle coppie D/t va riscontrata.
        double[] diameters=[21.3,26.9,33.7,42.4,48.3,60.3,76.1,88.9,101.6,114.3,139.7,168.3,193.7,219.1,244.5,273,323.9];
        foreach(double diameter in diameters)foreach(double t in thicknesses)
            if(2*t<diameter)yield return current with{Family="CHS",Diameter=diameter,B=diameter,H=diameter,T=t,Radius=diameter/2};
        double[] flatThicknesses=[4,5,6,8,10,12,15,20,25,30,40];
        foreach(double width in sides)foreach(double t in flatThicknesses)
            if(width>=2*t)
            {
                // Per i piatti si conserva la posa scelta; dalle altre famiglie si adotta la posa in piano.
                bool onEdge=current.Family=="FLAT"&&current.H>current.B;
                // La classe dichiarata per un piatto non si trasferisce a un’altra geometria.
                yield return current with{Family="FLAT",FlatClass=null,B=onEdge?t:width,H=onEdge?width:t,T=t,Radius=0};
            }
        foreach(var profile in ProfileCatalog.All.Where(p=>p.Family.StartsWith("HE",StringComparison.Ordinal)))
            yield return current with{Family="H",ProfileId=profile.Id};
    }
}
