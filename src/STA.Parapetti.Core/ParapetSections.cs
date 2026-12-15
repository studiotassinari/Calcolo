using STA.Profilati.Core;
namespace STA.Parapetti.Core;

/// <summary>Sezioni cave con raccordi concentrici, H da sagomario e proprietà manuali; classe e moduli resistenti in flessione semplice.</summary>
public static class ParapetSections
{
    /// <summary>Raggio nominale esterno per scatolari formati a freddo, EN 10219-2:2019 A.3.
    /// Il valore del vecchio JSON è conservato per compatibilità, ma le nuove verifiche usano sempre questo raggio.</summary>
    public static double CornerRadius(double t)
    { Positive(t, "Spessore"); return (t <= 6 ? 2 : t <= 10 ? 2.5 : 3) * t; }

    public static void Positive(double v, string name)
    { if (!double.IsFinite(v) || v <= 0) throw new ArgumentException($"{name}: inserire un numero positivo finito."); }

    /// <summary>Rettangolo raccordato: sottrazione analitica dei quattro spigoli alla figura piena.</summary>
    private static (double A, double I) Rounded(double b, double h, double r)
    {
        double c = h / 2 - r;
        return (b * h - (4 - Math.PI) * r * r,
            b * Math.Pow(h, 3) / 12 - (4 - Math.PI) * r * r * c * c - 4.0 / 3 * c * Math.Pow(r, 3) - (4.0 / 3 - Math.PI / 4) * Math.Pow(r, 4));
    }

    /// <summary>Integrale di |z| dA (mm³) rispetto all’asse baricentrico y.
    /// A ciascuno dei quattro angoli si sottrae il momento statico del quadrato meno il quarto di cerchio.</summary>
    private static double RoundedPlastic(double b, double h, double r) =>
        b * h * h / 4 - (4 - Math.PI) * r * r * (h / 2 - r) - 2 * r * r * r / 3;

    public static SectionProperties Calculate(SectionInput s, double fy)
    {
        ArgumentNullException.ThrowIfNull(s); Positive(fy, "fy");
        if (s.Axis is not ("y" or "z")) throw new ArgumentException("Asse di flessione non valido.");
        double a, iy, iz, wy, wz, avy, avz; string name, note; bool stability;
        double? py, pz;
        SectionPart[] parts = [];
        bool flatWithinLimit = true;
        double eps = Math.Sqrt(235 / fy);
        // Parti interne della tabella 4.2.III: compressione uniforme o pura flessione.
        SectionPart Compressed(string name, double c, double t) => new(name, c, t, 33 * eps, 38 * eps, 42 * eps);
        SectionPart Bent(string name, double c, double t) => new(name, c, t, 72 * eps, 83 * eps, 124 * eps);
        if (s.Family is "RHS" or "SHS")
        {
            double b = s.Family == "SHS" ? s.H : s.B, h = s.H, t = s.T, r = CornerRadius(s.T);
            Positive(b, "b"); Positive(h, "h"); Positive(t, "t");
            if (2 * t >= Math.Min(b, h) || !double.IsFinite(r) || r < t || 2 * r >= Math.Min(b, h))
                throw new ArgumentException("Scatolare: occorrono 2t < min(b,h) e t ≤ r < min(b,h)/2.");
            var outer = Rounded(b, h, r); var inner = Rounded(b - 2 * t, h - 2 * t, r - t);
            a = outer.A - inner.A; iy = outer.I - inner.I;
            iz = Rounded(h, b, r).I - Rounded(h - 2 * t, b - 2 * t, r - t).I;
            wy = 2 * iy / h; wz = 2 * iz / b;
            // Aree resistenti delle sole parti rettilinee delle due anime: scelta cautelativa rispetto all'intera area efficace a taglio.
            avy = 2 * t * (h - 2 * r); avz = 2 * t * (b - 2 * r);
            double flange = (s.Axis == "y" ? b : h) - 2 * r, web = (s.Axis == "y" ? h : b) - 2 * r;
            parts = [Compressed("Parete compressa", flange, t), Bent("Pareti inflesse", web, t)];
            py = RoundedPlastic(b, h, r) - RoundedPlastic(b - 2*t, h - 2*t, r - t);
            pz = RoundedPlastic(h, b, r) - RoundedPlastic(h - 2*t, b - 2*t, r - t);
            stability = true;
            name = $"{s.Family} {h:g} × {b:g} × {t:g} (r={r:g} mm)";
            note = "Scatolare formato a freddo: raggio esterno nominale automatico secondo EN 10219-2:2019 A.3. Riscontrare il prodotto.";
        }
        else if (s.Family == "CHS")
        {
            double diameter=s.Diameter,t=s.T;Positive(diameter,"Diametro esterno D");Positive(t,"Spessore t");
            if(2*t>=diameter)throw new ArgumentException("CHS: occorre 0 < 2t < D.");
            double inner=diameter-2*t;
            // Corona circolare in mm: EN 10219-2, A.2. Gli assi baricentrici hanno proprietà identiche.
            a=Math.PI*t*(diameter-t);iy=iz=Math.PI/64*(diameter*diameter-inner*inner)*(diameter*diameter+inner*inner);
            wy=wz=2*iy/diameter;avy=avz=2*a/Math.PI; // NTC 2018 [4.2.23].
            // Tabella 4.2.V: D/t con limiti proporzionali a ε². Fattorizzazione per tubi sottili.
            double eps2 = 235 / fy;
            parts = [new("Tubo circolare", diameter, t, 50 * eps2, 70 * eps2, 90 * eps2)];
            py = pz = t * (diameter*diameter + diameter*inner + inner*inner) / 3;
            stability=true;
            name=$"CHS {diameter:g} × {t:g}";
            note="Circolare cavo: d=D−2t; A=π(D²−d²)/4; I=π(D⁴−d⁴)/64; Wel=2I/D. Av=2A/π (NTC 2018 [4.2.23]). Proprietà identiche attorno a y e z.";
        }
        else if (s.Family == "FLAT")
        {
            double b=s.B,h=s.H; Positive(b,"Larghezza piatto");Positive(h,"Altezza piatto");
            a=b*h;iy=b*Math.Pow(h,3)/12;iz=h*Math.Pow(b,3)/12;wy=2*iy/h;wz=2*iz/b;
            // Per il rettangolo pieno si limita la tensione tangenziale massima elastica: tau_max = 1.5 V/A.
            avy=avz=2*a/3;
            // Limite geometrico cautelativo, senza attribuire una classe normativa a una piastra molto snella.
            if (s.FlatClass is < 1 or > 3) throw new ArgumentException("Classe del piatto non valida.");
            flatWithinLimit = Math.Max(b,h)/Math.Min(b,h) <= 14*eps;
            py = b*h*h/4; pz = h*b*b/4;
            double selected=s.Axis=="y"?iy:iz;
            stability=selected<=Math.Min(iy,iz)*(1+1e-12)||s.LaterallyRestrained;
            name=$"PIATTO {Math.Max(b,h):g} × {Math.Min(b,h):g} (b={b:g}, h={h:g} mm)";
            note="Rettangolo pieno: A=b·h, Iy=b·h³/12, Iz=h·b³/12; Av=2A/3 per il taglio elastico. Limite geometrico cautelativo lato maggiore/spessore ≤ 14ε. In flessione sull'asse forte occorre dichiarare un ritegno efficace contro l'instabilità flesso-torsionale.";
        }
        else if (s.Family == "H")
        {
            var p = ProfileCatalog.All.SingleOrDefault(p => p.Id == s.ProfileId && p.Family.StartsWith("HE", StringComparison.Ordinal))
                ?? throw new ArgumentException("Scegliere un profilo HEA, HEB o HEM del catalogo.");
            a = p.Area * 100; iy = p.Jx * 10000; wy = p.Wx * 1000;
            // Il sagomario conserva solo l'asse forte: per l'asse debole si trascurano cautelativamente i raccordi.
            iz = 2 * p.Tf * Math.Pow(p.B, 3) / 12 + (p.H - 2 * p.Tf) * Math.Pow(p.Tw, 3) / 12; wz = 2 * iz / p.B;
            avy = (p.H - 2 * p.Tf - 2 * p.R) * p.Tw; avz = 2 * p.B * p.Tf;
            // Sull'asse debole si assume cautelativamente compressione uniforme anche per l'anima.
            double clearWeb = p.H - 2*p.Tf - 2*p.R;
            parts = [new("Ala sporgente", (p.B - p.Tw - 2*p.R)/2, p.Tf, 9*eps, 10*eps, 14*eps),
                s.Axis == "y" ? Bent("Anima inflessa", clearWeb, p.Tw) : Compressed("Anima compressa", clearWeb, p.Tw)];
            // Momenti statici dei rettangoli dell'H e dei quattro raccordi concavi anima-ala.
            double fillets = (4 - Math.PI)*p.R*p.R, firstMoment = 2*Math.Pow(p.R,3)/3;
            py = (p.B*p.H*p.H - (p.B-p.Tw)*Math.Pow(p.H-2*p.Tf,2))/4
                + fillets*(p.H/2-p.Tf-p.R) + firstMoment;
            pz = (2*p.Tf*p.B*p.B + (p.H-2*p.Tf)*p.Tw*p.Tw)/4
                + fillets*(p.Tw/2+p.R) - firstMoment;
            stability = s.LaterallyRestrained; name = p.Id;
            note = "Asse y = asse forte del sagomario OPPO. Iz, Wel,z e area di taglio senza raccordi. Wpl include i raccordi. Per la classe sull’asse z si assume cautelativamente compressione uniforme. Richiesto ritegno efficace contro l'instabilità flesso-torsionale.";
        }
        else if (s.Family == "CUSTOM")
        {
            a = s.Area; iy = s.Iy; iz = s.Iz; wy = s.Wy; wz = s.Wz; avy = s.AvY; avz = s.AvZ;
            if (s.SectionClass is < 1 or > 4) throw new ArgumentException("Classe sezione: scegliere da 1 a 4.");
            // Il modulo plastico è opzionale. Non si può ricavarlo dalle sole inerzie.
            py = s.WplY; pz = s.WplZ;
            if (py < wy || pz < wz) throw new ArgumentException("Per ciascun asse Wpl deve essere almeno pari a Wel.");
            stability = s.LaterallyRestrained; name = string.IsNullOrWhiteSpace(s.Name) ? "Personalizzata" : s.Name;
            note = "Proprietà e classe dichiarate dal progettista; per classe 4 occorrono proprietà efficaci. Verifica nel piano principale scelto, senza torsione.";
        }
        else throw new ArgumentException("Famiglia della sezione non valida.");
        foreach (var (value, label) in new[] { (a,"A"),(iy,"Iy"),(iz,"Iz"),(wy,"Wy"),(wz,"Wz"),(avy,"Av,y"),(avz,"Av,z") }) Positive(value, label);
        if (avy > a * 1.00001 || avz > a * 1.00001) throw new ArgumentException("L'area di taglio non può superare l'area della sezione.");
        if (py.HasValue) Positive(py.Value, "Wpl,y");
        if (pz.HasValue) Positive(pz.Value, "Wpl,z");
        var analysis = SectionAnalysis.Select(s, fy, parts, s.Axis == "y" ? wy : wz, py, pz, flatWithinLimit);
        return new(name, a, iy, iz, wy, wz, avy, avz, s.Axis, analysis, stability, note);
    }
}
