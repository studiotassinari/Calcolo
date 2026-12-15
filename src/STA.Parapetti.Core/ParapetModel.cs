using System.Text.Json;
namespace STA.Parapetti.Core;

/// <summary>Progetto locale: m e kN/m per geometria e carico; MPa per il materiale. Nessun risultato viene serializzato.</summary>
public sealed record ParapetProject
{
    public int Version { get; init; } = 1;
    public string Module { get; init; } = "parapetti";
    public string Title { get; init; } = "Parapetto in acciaio";
    public string JobCode { get; init; } = "";
    public string ProjectName { get; init; } = "";
    public string Client { get; init; } = "";
    public string DocumentCode { get; init; } = "REL01";
    public double Height { get; init; } = 1.1;
    public double Spacing { get; init; } = 1.2;
    public double Hk { get; init; } = 3;
    public double GammaQ { get; init; } = 1.5;
    public double GammaM { get; init; } = 1.05;
    public double Fy { get; init; } = 275;
    // Scelta dell'interfaccia; null identifica i file pregressi, il cui fy deve essere conservato.
    public string? SteelGrade { get; init; }
    public double E { get; init; } = 210000;
    public bool HandrailEnabled { get; init; } = true;
    public double[] Spans { get; init; } = [1.2];
    public bool EqualSpans { get; init; } = true;
    public bool PatternLoading { get; init; } = true;
    public bool CheckTopDeflection { get; init; }
    public double DeflectionLimit { get; init; } = 10;
    public SectionInput Post { get; init; } = new();
    public SectionInput Handrail { get; init; } = new() { Family = "FLAT", B = 40, H = 10, T = 10, Radius = 0, Axis = "z" };
}

/// <summary>Sezione parametrica in mm oppure proprietà manuali in mm², mm³, mm⁴. Asse y: inerzia b·h³/12; asse z: h·b³/12.</summary>
public sealed record SectionInput
{
    public string Family { get; init; } = "SHS";
    public string ProfileId { get; init; } = "HEA 100";
    public double B { get; init; } = 40;
    public double H { get; init; } = 40;
    public double T { get; init; } = 4;
    public double Diameter { get; init; } = 48.3;
    public double Radius { get; init; } = 8;
    public string Axis { get; init; } = "y";
    public string Name { get; init; } = "SEZ-01";
    public double Area { get; init; } = 1200;
    public double Iy { get; init; } = 1100000;
    public double Iz { get; init; } = 1100000;
    public double Wy { get; init; } = 27500;
    public double Wz { get; init; } = 27500;
    // La preferenza è indipendente per ogni componente. Wpl manuali facoltativi in mm³.
    public bool UsePlasticModulus { get; init; } = true;
    public double? WplY { get; init; }
    public double? WplZ { get; init; }
    public int? FlatClass { get; init; }
    public double AvY { get; init; } = 500;
    public double AvZ { get; init; } = 500;
    public int SectionClass { get; init; } = 3;
    public bool EffectiveProperties { get; init; }
    public bool LaterallyRestrained { get; init; }
}

/// <summary>Caratteristiche resistenti dell'asse scelto e limiti di applicabilità dichiarati.</summary>
public sealed record SectionProperties(string Name, double Area, double Iy, double Iz, double Wy, double Wz,
    double AvY, double AvZ, string Axis, SectionAnalysis Analysis, bool StabilityValid, string Note)
{
    public bool LocalValid => Analysis.Method != BendingMethod.Unavailable;
    public double I => Axis == "y" ? Iy : Iz;
    // W rimane il modulo elastico di riferimento (efficace per il caso manuale di classe 4).
    public double W => Axis == "y" ? Wy : Wz;
    public double? PlasticW => Axis == "y" ? Analysis.WplY : Analysis.WplZ;
    public double? ShapeFactor => Analysis.Method == BendingMethod.Effective ? null : PlasticW / W;
    public double Av => Axis == "y" ? AvY : AvZ;
}

/// <summary>Verifica della sezione con il modulo applicabile alla classe; forze kN, momenti kNm, spostamenti mm. L'esito riguarda i soli controlli elencati.</summary>
public sealed record MemberCheck(string Name, double VEd, double MEd, double VRd, double MRd, double ShearRatio,
    double BendingRatio, double? Deflection, double? DeflectionRatio, bool Applicable, bool HasBendingResistance, double ElasticMRd, double? PlasticMRd)
{
    /// <summary>Coefficienti resistenza/azione: una verifica è soddisfatta per C.S. ≥ 1.</summary>
    public double BendingSafetyFactor => MEd>0?MRd/MEd:MRd>0?double.PositiveInfinity:0;
    public double ShearSafetyFactor => VEd>0?VRd/VEd:VRd>0?double.PositiveInfinity:0;
    public double? DeflectionSafetyFactor => DeflectionRatio is null?null:DeflectionRatio>0?1/DeflectionRatio:double.PositiveInfinity;
    public bool Passed => Applicable && ShearRatio <= 1 && BendingRatio <= 1 && (DeflectionRatio is null or <= 1);
}
public sealed record ParapetResult(SectionProperties PostSection, SectionProperties? HandrailSection,
    MemberCheck[] Posts, MemberCheck? Handrail, BeamEnvelope? Beam, string[] Notes)
{
    public bool Passed => Posts.All(p => p.Passed) && (Handrail?.Passed ?? true);
}

/// <summary>Formato JSON autonomo; il caricamento valida prima di sostituire i campi dell'interfaccia.</summary>
public static class ParapetFiles
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    public static string Write(ParapetProject p) { ParapetCalculator.Calculate(p); return JsonSerializer.Serialize(p, Options); }
    public static ParapetProject Read(string json)
    {
        var p = JsonSerializer.Deserialize<ParapetProject>(json, Options) ?? throw new ArgumentException("Progetto vuoto.");
        if (p.Module != "parapetti" || p.Version != 1) throw new ArgumentException("Formato o versione del progetto parapetti non riconosciuti.");
        // Prima di questa opzione i progetti erano elastici. Non cambiare resistenza alla riapertura.
        using var document = JsonDocument.Parse(json);
        SectionInput Restore(string key, SectionInput input)
        {
            ArgumentNullException.ThrowIfNull(input);
            return document.RootElement.TryGetProperty(key, out var section) &&
                section.TryGetProperty(nameof(SectionInput.UsePlasticModulus), out _) ? input : input with { UsePlasticModulus = false };
        }
        p = p with { Post = Restore(nameof(p.Post), p.Post), Handrail = Restore(nameof(p.Handrail), p.Handrail) };
        ParapetCalculator.Calculate(p);
        // Le geometrie pregresse a luci diverse hanno precedenza sul nuovo valore iniziale dell'opzione.
        if(p.EqualSpans&&p.Spans.Distinct().Count()>1)p=p with{EqualSpans=false};
        return p;
    }
}
