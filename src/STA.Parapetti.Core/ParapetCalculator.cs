namespace STA.Parapetti.Core;

/// <summary>Verifiche locali della spinta Hk al bordo superiore (NTC 2018 §3.1.4.3).
/// Montanti a mensola; mancorrente opzionale con azioni inviluppate e reazioni trasferite ai singoli montanti.</summary>
public static class ParapetCalculator
{
    public static ParapetResult Calculate(ParapetProject p)
    {
        ArgumentNullException.ThrowIfNull(p);
        foreach (var (v, label) in new[] { (p.Height,"Altezza"),(p.Spacing,"Interasse"),(p.Hk,"Hk"),(p.GammaQ,"γQ"),(p.GammaM,"γM0"),(p.Fy,"fy"),(p.E,"E") })
            ParapetSections.Positive(v, label);
        if (p.Height > 20 || p.Spacing > 100 || p.Hk > 1000 || p.Fy > 460 || p.Fy < 235 || p.GammaM < 1 || p.GammaQ < 1)
            throw new ArgumentException("Dati fuori campo: h ≤ 20 m, i ≤ 100 m, Hk ≤ 1000 kN/m, 235 ≤ fy ≤ 460 MPa, coefficienti ≥ 1.");
        if (p.CheckTopDeflection) ParapetSections.Positive(p.DeflectionLimit, "Limite della deformazione");
        var post = ParapetSections.Calculate(p.Post, p.Fy);
        SectionProperties? rail = null; BeamEnvelope? beam = null; MemberCheck? railCheck = null;
        double[] forces = [p.Hk * p.Spacing];
        if (p.HandrailEnabled)
        {
            if (p.Spans is null || p.Spans.Length is < 1 or > 19 || p.Spans.Any(l => !double.IsFinite(l) || l <= 0 || l > 100))
                throw new ArgumentException("Inserire da 1 a 19 campate, ciascuna con luce positiva non superiore a 100 m.");
            rail = ParapetSections.Calculate(p.Handrail, p.Fy);
            // 1 kN/m = 1 N/mm. Le luci vengono convertite da m a mm.
            beam = ContinuousBeam.Envelope(p.Spans.Select(l => l * 1000).ToArray(), p.Hk, p.PatternLoading);
            forces = beam.ReactionsMax.Zip(beam.ReactionsMin, (a, b) => Math.Max(Math.Abs(a), Math.Abs(b)) / 1000).ToArray();
            railCheck = Check("Mancorrente", beam.MaxShear / 1000 * p.GammaQ, beam.MaxMoment / 1e6 * p.GammaQ, rail, p, null);
        }
        var checks = forces.Select((f, i) => Check($"Montante {i + 1}", f * p.GammaQ, f * p.GammaQ * p.Height, post, p,
            p.CheckTopDeflection ? f * 1000 * Math.Pow(p.Height * 1000, 3) / (3 * p.E * post.I) : null)).ToArray();
        var notes = new List<string>
        {
            "Verifiche locali delle sezioni per flessione e taglio nel piano principale scelto. Spinta orizzontale applicata al bordo superiore.",
            "Ancoraggi, piastre, saldature, tamponamenti, torsione e carichi diversi da Hk richiedono verifiche separate.",
            p.HandrailEnabled ? "Mancorrente prismatico su appoggi ideali a traslazione impedita e rotazione libera; modello del mancorrente separato da quello dei montanti." :
                "Mancorrente disattivato: forza sul montante determinata mediante larghezza tributaria pari all'interasse.",
            "fy è il valore caratteristico effettivo per prodotto e spessore; verificarlo nel certificato del materiale."
        };
        if(p.CheckTopDeflection)notes.Add("Deformazione: spostamento della sommità dei montanti sotto Hk caratteristico; limite scelto dal progettista. Non comprende la freccia relativa del mancorrente.");
        foreach (var (s, label) in new[] { (post, "Montante"), (rail, "Mancorrente") })
        {
            if (s is null) continue;
            if (!s.LocalValid) notes.Add(label + ": " + s.Analysis.Reason);
            if (!s.StabilityValid) notes.Add(label + ": verifica di stabilità flesso-torsionale da completare; non è stato dichiarato un ritegno efficace.");
        }
        return new(post, rail, checks, railCheck, beam, notes.ToArray());
    }

    /// <summary>Resistenza di sezione W·fy/γM0 secondo classe e opzione (NTC 2018 §4.2.4.1.2.3) e taglio Av·fy/(√3·γM0).
    /// Oltre metà resistenza a taglio si riduce cautelativamente l'intera resistenza flessionale con 1−ρ.</summary>
    internal static MemberCheck Check(string name, double v, double m, SectionProperties s, ParapetProject p, double? delta)
    {
        double vr = s.Av * p.Fy / (Math.Sqrt(3) * p.GammaM) / 1000, ratio = v / vr;
        double rho = ratio <= .5 ? 0 : Math.Min(1, Math.Pow(2 * ratio - 1, 2));
        // Il confronto elastico e quello plastico usano la stessa riduzione e le stesse unità (mm³ → kNm).
        double Resistance(double w) => w * p.Fy / p.GammaM / 1e6 * (1 - rho);
        double mr = Resistance(s.Analysis.Modulus);
        double? plastic = s.Analysis.CanUsePlastic && s.PlasticW is double wp ? Resistance(wp) : null;
        return new(name, v, m, vr, mr, ratio, mr > 0 ? m / mr : double.PositiveInfinity,
            delta, delta / p.DeflectionLimit, s.LocalValid && s.StabilityValid, s.LocalValid, Resistance(s.W), plastic);
    }
}
