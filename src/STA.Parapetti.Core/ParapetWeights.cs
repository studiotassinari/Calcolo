namespace STA.Parapetti.Core;

/// <summary>Stima nominale della massa dei soli profili: kg, kg/m e lunghezze in m.
/// Il termine «peso» nell'interfaccia indica la massa; non aggiunge carichi alle verifiche strutturali.</summary>
public sealed record ParapetWeightEstimate(double SinglePost,double? AllPosts,double? Handrail,double? Total,
    double? PerMetre,int? PostCount,double? HandrailLength,double? SpanLength,string Note);

public static class ParapetWeights
{
    public const double SteelDensity=7850; // kg/m³; conversione dell'area da mm² a m².
    public static double PerMetre(double area)=>area*SteelDensity/1e6;
    public static ParapetWeightEstimate Calculate(ParapetProject p,ParapetResult r)
    {
        double single=PerMetre(r.PostSection.Area)*p.Height;
        string note="Stima dei soli profili con densità 7.850 kg/m³. Esclusi piastre, fissaggi, saldature e tamponamenti. Altezza del singolo montante = h.";
        if(p.Post.Family=="CUSTOM"||p.HandrailEnabled&&p.Handrail.Family=="CUSTOM")note+=" Per proprietà manuali si usa l'area A dichiarata.";
        if(!p.HandrailEnabled)return new(single,null,null,null,null,null,null,null,note+" Per i pesi complessivi occorre lo schema completo con numero di appoggi e luci.");
        double length=ParapetDimensions.SpanSum(p),railLength=ParapetDimensions.OverallLength(p)??length;
        int count=p.Spans.Length+1;double posts=single*count,rail=PerMetre(r.HandrailSection!.Area)*railLength,total=posts+rail;
        note+=ParapetDimensions.PostWidth(p.Post) is null?" Mancorrente stimato sulla somma delle campate: larghezza esterna del montante non disponibile.":" Lunghezza mancorrente = ingombro fuori tutto.";
        return new(single,posts,rail,total,total/length,count,railLength,length,note);
    }
}
