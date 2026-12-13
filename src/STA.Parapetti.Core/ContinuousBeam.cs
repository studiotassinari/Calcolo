namespace STA.Parapetti.Core;

/// <summary>Azioni di una campata: mm, N, Nmm; q è positivo nella direzione del carico.</summary>
public sealed record BeamSpan(double Length, double Q, double M0, double V0)
{
    public double Moment(double x) => M0 + V0 * x - Q * x * x / 2;
    public double Shear(double x) => V0 - Q * x;
}
public sealed record BeamSolution(double[] Reactions, BeamSpan[] Spans);
/// <summary>Inviluppo delle disposizioni indipendenti di Hk sulle campate; il caso uniforme rimane disponibile per i diagrammi e l'equilibrio.</summary>
public sealed record BeamEnvelope(double[] ReactionsMax, double[] ReactionsMin, double MaxMoment, double MaxShear, BeamSolution Uniform);

/// <summary>Trave di Eulero-Bernoulli prismatica, continua su appoggi ideali indeformabili, rotazioni libere, nessuno sbalzo.
/// EI costante si semplifica nel calcolo delle azioni. La sovrapposizione delle risposte unitarie evita enumerazioni esponenziali.</summary>
public static class ContinuousBeam
{
    public static BeamSolution Solve(double[] lengths, double[] loads)
    {
        if (lengths.Length is < 1 or > 19 || loads.Length != lengths.Length) throw new ArgumentException("Occorrono da 2 a 20 appoggi e un carico per campata.");
        foreach (double l in lengths) ParapetSections.Positive(l, "Luce della campata");
        if (loads.Any(q => !double.IsFinite(q))) throw new ArgumentException("Carico non finito.");
        int n = lengths.Length + 1;
        var k = new double[n, n]; var f = new double[n];
        for (int e = 0; e < n - 1; e++)
        {
            double l = lengths[e], q = loads[e];
            k[e, e] += 4 / l; k[e + 1, e + 1] += 4 / l; k[e, e + 1] += 2 / l; k[e + 1, e] += 2 / l;
            f[e] += q * l * l / 12; f[e + 1] -= q * l * l / 12;
        }
        // Eliminazione senza pivot: matrice simmetrica definita positiva delle sole rotazioni.
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                double factor = k[j, i] / k[i, i];
                for (int c = i; c < n; c++) k[j, c] -= factor * k[i, c];
                f[j] -= factor * f[i];
            }
        var theta = new double[n];
        for (int i = n - 1; i >= 0; i--)
        {
            double rhs = f[i]; for (int j = i + 1; j < n; j++) rhs -= k[i, j] * theta[j];
            theta[i] = rhs / k[i, i];
        }
        var reactions = new double[n]; var spans = new BeamSpan[n - 1];
        for (int e = 0; e < n - 1; e++)
        {
            double l = lengths[e], q = loads[e];
            double v = q * l / 2 - 6 * (theta[e] + theta[e + 1]) / (l * l);
            double m = (4 * theta[e] + 2 * theta[e + 1]) / l - q * l * l / 12;
            reactions[e] += v; reactions[e + 1] += q * l - v;
            spans[e] = new(l, q, m, v);
        }
        return new(reactions, spans);
    }

    /// <summary>Massimi esatti delle parabole d'inviluppo: suddivisione in corrispondenza degli zeri delle funzioni d'influenza,
    /// poi ricerca degli estremi stazionari in ogni intervallo. Non si campiona il momento per stimarne il massimo.</summary>
    public static BeamEnvelope Envelope(double[] lengths, double q, bool patterns)
    {
        var uniform = Solve(lengths, Enumerable.Repeat(q, lengths.Length).ToArray());
        var cases = patterns ? Enumerable.Range(0, lengths.Length).Select(i =>
            Solve(lengths, Enumerable.Range(0, lengths.Length).Select(j => i == j ? q : 0).ToArray())).ToArray() : [uniform];
        int n = lengths.Length + 1;
        var hi = new double[n]; var lo = new double[n];
        for (int i = 0; i < n; i++)
        {
            hi[i] = patterns ? cases.Sum(c => Math.Max(0, c.Reactions[i])) : uniform.Reactions[i];
            lo[i] = patterns ? cases.Sum(c => Math.Min(0, c.Reactions[i])) : uniform.Reactions[i];
        }
        double moment = 0, shear = 0;
        for (int e = 0; e < n - 1; e++)
        {
            var pieces = cases.Select(c => c.Spans[e]).ToArray(); double l = lengths[e];
            var split = new List<double> { 0, l };
            foreach (var s in pieces)
            {
                double a = -s.Q / 2, b = s.V0, c = s.M0;
                if (Math.Abs(a) < 1e-14)
                { if (Math.Abs(b) > 1e-14) Add(-c / b); }
                else
                {
                    double disc = b * b - 4 * a * c;
                    if (disc >= 0) { Add((-b + Math.Sqrt(disc)) / (2 * a)); Add((-b - Math.Sqrt(disc)) / (2 * a)); }
                }
            }
            void Add(double x) { if (x > 0 && x < l) split.Add(x); }
            split.Sort();
            void Evaluate(double x)
            {
                double pos = pieces.Sum(s => Math.Max(0, s.Moment(x))), neg = pieces.Sum(s => Math.Min(0, s.Moment(x)));
                moment = Math.Max(moment, Math.Max(pos, -neg));
            }
            for (int j = 0; j < split.Count; j++) Evaluate(split[j]);
            for (int j = 1; j < split.Count; j++)
            {
                double mid = (split[j - 1] + split[j]) / 2;
                foreach (bool positive in new[] { true, false })
                {
                    var active = pieces.Where(s => positive ? s.Moment(mid) > 0 : s.Moment(mid) < 0).ToArray();
                    double sumQ = active.Sum(s => s.Q);
                    if (Math.Abs(sumQ) > 1e-14)
                    {
                        double x = active.Sum(s => s.V0) / sumQ;
                        if (x > split[j - 1] && x < split[j]) Evaluate(x);
                    }
                }
            }
            foreach (double x in new[] { 0d, l })
                shear = Math.Max(shear, Math.Max(pieces.Sum(s => Math.Max(0, s.Shear(x))), -pieces.Sum(s => Math.Min(0, s.Shear(x)))));
        }
        return new(hi, lo, moment, shear, uniform);
    }
}
