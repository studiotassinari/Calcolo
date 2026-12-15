namespace STA.Parapetti.Core;

/// <summary>Una parte della sezione in flessione semplice. Larghezza libera (o diametro) e spessore in mm.
/// Le soglie NTC 2018, tabelle 4.2.III–V, sono inclusive e si confrontano prima di arrotondare.</summary>
public sealed record SectionPart(string Name, double Width, double Thickness, double Limit1, double Limit2, double Limit3)
{
    public double Ratio => Width / Thickness;
    public int Class => Ratio <= Limit1 ? 1 : Ratio <= Limit2 ? 2 : Ratio <= Limit3 ? 3 : 4;
}

public enum BendingMethod { Unavailable, Elastic, Plastic, Effective }

/// <summary>Classificazione locale sul solo asse sollecitato. La stabilità dell'asta resta una condizione distinta.
/// Moduli in mm³. La scelta plastica riguarda la capacità della sezione, senza ridistribuzione delle azioni.</summary>
public sealed record SectionAnalysis(double Fy, SectionPart[] Parts, int? Class, double? WplY, double? WplZ,
    bool CanUsePlastic, BendingMethod Method, double Modulus, string Reason)
{
    public double Epsilon => Math.Sqrt(235 / Fy);
    public string Symbol => Method switch
    {
        BendingMethod.Plastic => "Wpl", BendingMethod.Effective => "Weff",
        BendingMethod.Elastic => "Wel", _ => "—"
    };

    internal static SectionAnalysis Select(SectionInput input, double fy, SectionPart[] parts,
        double elastic, double? py, double? pz, bool flatWithinLimit)
    {
        // Per i piatti pieni il controllo geometrico cautelativo non equivale a una classe normativa.
        int? sectionClass = parts.Length != 0 ? parts.Max(part => part.Class) :
            input.Family == "CUSTOM" ? input.SectionClass : input.FlatClass;
        double? plastic = input.Axis == "y" ? py : pz;
        SectionAnalysis Result(BendingMethod method, double w, string reason) =>
            new(fy, parts, sectionClass, py, pz, flatWithinLimit && (sectionClass is 1 or 2) && plastic.HasValue, method, w, reason);

        if (!flatWithinLimit)
            return Result(BendingMethod.Unavailable, 0, "Piatto oltre il limite geometrico cautelativo di 14ε.");
        if (sectionClass == 4)
        {
            if (input.Family == "CUSTOM" && input.EffectiveProperties)
                return Result(BendingMethod.Effective, elastic, "Classe 4 con proprietà efficaci dichiarate.");
            return Result(BendingMethod.Unavailable, 0, input.Family == "CHS"
                ? "Oltre il limite di classe 3. Occorre la verifica specifica secondo EN 1993-1-6."
                : "Servono le proprietà efficaci della sezione di classe 4.");
        }
        if (sectionClass == null)
            return Result(BendingMethod.Elastic, elastic, "Piatto pieno. Per usare Wpl occorre dichiarare la classe 1 o 2.");
        if (sectionClass == 3)
            return Result(BendingMethod.Elastic, elastic, "La classe 3 richiede il modulo elastico.");
        if (plastic is null)
            return Result(BendingMethod.Elastic, elastic, "Inserire Wpl per l’asse scelto per usare il modulo plastico.");
        if (!input.UsePlasticModulus)
            return Result(BendingMethod.Elastic, elastic, "Modulo elastico scelto dal progettista.");
        return Result(BendingMethod.Plastic, plastic.Value, "Modulo plastico ammesso per la classe della sezione.");
    }
}
