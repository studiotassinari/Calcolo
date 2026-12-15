using System.Globalization;
using STA.Parapetti.Core;
namespace STA.Calcolo.Reporting;

/// <summary>Relazione unica, con derivazioni native Word e sole verifiche attive. Figure fornite dal servizio grafico desktop.</summary>
public static class ParapetReportBuilder
{
    private static string N(double n)=>double.IsFinite(n)?n.ToString("0.###",CultureInfo.GetCultureInfo("it-IT")):"∞";
    public static ReportChapter Build(ParapetProject p,ParapetResult r,byte[] scheme,byte[] diagram,byte[] postFigure,byte[]? railFigure)
    {
        var b=new List<ChapterBlock>();
        b.Add(new ChapterParagraph(p.HandrailEnabled
            ?"Verifica locale dei montanti del parapetto e del mancorrente in acciaio soggetti alla spinta orizzontale al bordo superiore."
            :"Verifica locale dei montanti del parapetto in acciaio soggetti alla spinta orizzontale al bordo superiore. Il mancorrente non è oggetto del calcolo."));
        b.Add(new ChapterParagraph(r.Passed?"Le verifiche elencate risultano soddisfatte, entro le ipotesi e il campo di applicabilità riportati nella relazione."
            :"Una o più verifiche non sono soddisfatte oppure richiedono completamento. Consultare gli esiti e le condizioni di applicabilità."));
        b.Add(new ChapterHeading(2,"Dati, carichi e modello di calcolo"));
        b.Add(new ChapterTable("Dati generali",["Parametro","Valore"],[
            ["Altezza del parapetto h [m]",N(p.Height)],["Spinta caratteristica Hk [kN/m]",N(p.Hk)],
            ["Coefficiente parziale γQ",N(p.GammaQ)],["Coefficiente parziale γM0",N(p.GammaM)],
            ["Snervamento effettivo fy [MPa]",N(p.Fy)],["Modulo elastico E [MPa]",N(p.E)],
            ..(p.CheckTopDeflection?new string[][]{["Deformazione in sommità","Attiva"]}:[])
        ],[2,1]));
        b.Add(new ChapterParagraph("Riferimenti: D.M. 17 gennaio 2018, NTC 2018, §3.1.4.3 e Tab. 3.1.II per la spinta orizzontale; §4.2.3 e §4.2.4.1.2 per le verifiche di resistenza."));
        b.Add(new ChapterFormula(@"H_{d} = γ_{Q} H_{k}",$"Hd = {N(p.GammaQ)} × {N(p.Hk)} = {N(p.GammaQ*p.Hk)} kN/m."));
        b.Add(new ChapterFigure(scheme,"Carico lineare distribuito Hk lungo il bordo superiore; direzione orizzontale normale al parapetto."));
        // Le due note generali restano nel programma, ma sono escluse dalla relazione richiesta.
        foreach(string note in r.Notes)
            if(note is not ("Ancoraggi, piastre, saldature, tamponamenti, torsione e carichi diversi da Hk richiedono verifiche separate."
                or "Mancorrente prismatico su appoggi ideali a traslazione impedita e rotazione libera; modello del mancorrente separato da quello dei montanti."))
                b.Add(new ChapterParagraph(note));
        if(p.HandrailEnabled)
        {
            b.Add(new ChapterTable("Schema del mancorrente",["Campata","Luce [m]"],
                p.Spans.Select((l,i)=>new[]{ParapetDimensions.SpanLabel(i+1),N(l)}).ToArray(),[1,1]));
            b.Add(new ChapterParagraph($"Numero di appoggi: {p.Spans.Length+1}. "+
                (p.PatternLoading?"Inviluppo delle disposizioni indipendenti di carico sulle campate: per ogni azione si sommano i contributi unitari sfavorevoli.":
                "Carico contemporaneo su tutte le campate; non sono inviluppate disposizioni parziali.")));
            b.Add(new ChapterFormula(@"K θ = f", "Metodo degli spostamenti per trave prismatica di Eulero-Bernoulli, con traslazioni nulle agli appoggi e rotazioni libere."));
            b.Add(new ChapterFormula(@"K_{ii}^{(e)} = \frac{4 E I}{L_{e}} ;  K_{ij}^{(e)} = \frac{2 E I}{L_{e}} ; f_{i}^{(e)} = \frac{H_{k} L_{e}^{2}}{12} ; f_{j}^{(e)} = -\frac{H_{k} L_{e}^{2}}{12}"));
            b.Add(new ChapterFormula(@"M_{e}(x) = M_{e,0} + V_{e,0} x - \frac{H_{k} x^{2}}{2} ; V_{e}(x) = V_{e,0} - H_{k} x"));
            b.Add(new ChapterFormula(@"R_{i,max} = ∑ max(0,R_{i,j}) ; R_{i,min} = ∑ min(0,R_{i,j})",
                "Ri,j è la reazione all'appoggio i prodotta dal carico sulla sola campata j. Si considera il massimo valore assoluto. Con inviluppo disattivato si usa il solo caso uniforme."));
            if(p.Spans.Length==1)b.Add(new ChapterFormula(@"R_{k} = \frac{H_{k} L}{2} ; M_{k,max} = \frac{H_{k} L^{2}}{8}",
                $"Caso su due appoggi: Rk = {N(p.Hk*p.Spans[0]/2)} kN; MEd,max = {N(p.GammaQ*p.Hk*p.Spans[0]*p.Spans[0]/8)} kNm."));
            b.Add(new ChapterTable("Reazioni caratteristiche ai montanti",["Appoggio","Rk,max [kN]","Rk,min [kN]"],
                r.Beam!.ReactionsMax.Select((v,i)=>new[]{$"A{i+1}",N(v/1000),N(r.Beam.ReactionsMin[i]/1000)}).ToArray(),[1,1,1]));
        }
        else b.Add(new ChapterFormula(@"F_{k} = H_{k} i",$"Interasse tributario i = {N(p.Spacing)} m; Fk = {N(p.Hk*p.Spacing)} kN."));
        b.Add(new ChapterHeading(2,"Sezioni dei componenti"));
        Section("Montante",p.Post,r.PostSection,postFigure,r.Posts.MaxBy(c=>c.VEd)!);
        if(r.HandrailSection is not null)Section("Mancorrente",p.Handrail,r.HandrailSection,railFigure!,r.Handrail!);
        b.Add(new ChapterHeading(2,"Formule delle verifiche"));
        b.Add(new ChapterFormula(@"M_{Ed,i} = γ_{Q} F_{k,i} h ; V_{Ed,i} = γ_{Q} F_{k,i}","Fk,i è il massimo valore assoluto della reazione caratteristica, oppure Hk·i senza mancorrente. Il momento massimo del montante è all'incastro."));
        b.Add(new ChapterFormula(@"V_{Rd} = \frac{A_{v} f_{y}}{\sqrt{3} γ_{M0}}",
            "Unità interne N e mm. I risultati sono espressi in kN e kNm."));
        b.Add(new ChapterFormula(@"ρ = max(0,2 \frac{V_{Ed}}{V_{Rd}}-1)^{2} ; M_{Rd} = (1-min(1,ρ)) M_{Rd,0}",
            "Per VEd ≤ 0,5 VRd non si riduce la resistenza a flessione. Oltre tale valore si riduce cautelativamente l'intera resistenza flessionale. I massimi di momento e taglio sono combinati cautelativamente anche se non concomitanti."));
        b.Add(new ChapterFormula(@"C.S._{m} = \frac{M_{Rd}}{M_{Ed}} ≥ 1 ; C.S._{v} = \frac{V_{Rd}}{V_{Ed}} ≥ 1"));
        if(p.CheckTopDeflection)
        {
            b.Add(new ChapterFormula(@"δ_{i} = \frac{F_{k,i} h^{3}}{3 E I} ; C.S._{δ} = \frac{δ_{amm}}{δ_{i}} ≥ 1",
                $"Limite scelto dal progettista: δamm = {N(p.DeflectionLimit)} mm. Spostamento dei montanti, senza freccia relativa del mancorrente."));
        }
        b.Add(new ChapterFigure(diagram,"Momento del montante più sollecitato e, se attivo, diagramma del mancorrente nel caso uniforme. I valori tabellati sono quelli di inviluppo."));
        b.Add(new ChapterHeading(2,"Risultati dei montanti"));
        b.Add(new ChapterTable("Altezza e forza in testa ai montanti",["Montante","h [m]","Fk testa [kN]","FEd testa [kN]"],
            r.Posts.Select(c=>new[]{c.Name,N(p.Height),N(c.VEd/p.GammaQ),N(c.VEd)}).ToArray(),[1.4,1,1,1]));
        Results(r.Posts);
        if(p.CheckTopDeflection)b.Add(new ChapterTable("Deformazione della sommità sotto Hk",["Montante","δ [mm]","δlim [mm]","C.S."],
            r.Posts.Select(c=>new[]{c.Name,N(c.Deflection!.Value),N(p.DeflectionLimit),N(c.DeflectionSafetyFactor!.Value)}).ToArray(),[1.4,1,1,1]));
        if(r.Handrail is not null)
        {
            b.Add(new ChapterHeading(2,"Risultati del mancorrente"));
            Results([r.Handrail]);
        }
        // La stima dei pesi è disponibile soltanto nei risultati del programma.
        return new(p.Title,b);

        void Section(string title,SectionInput input,SectionProperties s,byte[] png,MemberCheck critical)
        {
            b.Add(new ChapterHeading(3,title+": "+s.Name));
            b.Add(new ChapterFigure(png,$"Sezione del {title.ToLowerInvariant()}; asse di flessione {s.Axis}.",.45));
            var a=s.Analysis;
            string reference=a.Method==BendingMethod.Effective?"eff":"el";
            b.Add(new ChapterTable("Proprietà della sezione",["A [cm²]","Iy [cm⁴]","Iz [cm⁴]",$"W{reference},y [cm³]",$"W{reference},z [cm³]","Av [cm²]"],
                [new[]{N(s.Area/100),N(s.Iy/10000),N(s.Iz/10000),N(s.Wy/1000),N(s.Wz/1000),N(s.Av/100)}],null,0));
            if(input.Family=="CHS")
            {
                // Le espressioni geometriche e il limite locale sono equazioni OMML, senza duplicati testuali.
                b.Add(new ChapterFormula(@"d = D - 2t ; A = \frac{π (D^{2} - d^{2})}{4}","Diametri e spessore in mm; area in mm²."));
                b.Add(new ChapterFormula(@"I_{y} = I_{z} = \frac{π (D^{4} - d^{4})}{64} ; W_{el} = \frac{2I}{D} ; A_{v} = \frac{2A}{π}","Inerzia in mm⁴ e modulo elastico in mm³; valori tabellati convertiti in cm. Area di taglio secondo NTC 2018 [4.2.23]."));
                b.Add(new ChapterFormula(@"W_{pl} = \frac{D^{3} - d^{3}}{6}",
                    "Modulo plastico geometrico in mm³. Proprietà identiche attorno a y e z."));
            }
            else b.Add(new ChapterParagraph(s.Note));
            // Le tabelle espongono i limiti già moltiplicati per ε o ε² e la classe peggiore.
            if(a.Parts.Length>0)
            {
                b.Add(new ChapterFormula(@"ε = \sqrt{\frac{235}{f_{y}}} = "+N(a.Epsilon),
                    "Classificazione in flessione semplice secondo NTC 2018 §4.2.3.1, con fy in MPa."));
                b.Add(new ChapterTable("Classificazione delle parti",["Parte",input.Family=="CHS"?"D/t":"c/t","Lim. 1","Lim. 2","Lim. 3","Classe"],
                    a.Parts.Select(x=>new[]{x.Name,N(x.Ratio),N(x.Limit1),N(x.Limit2),N(x.Limit3),x.Class.ToString()}).ToArray(),[2,1,1,1,1,1]));
            }
            string classification=a.Class is int k ? $"Classe {k}"+(a.Parts.Length==0?" dichiarata":"") : "Classe non dichiarata";
            b.Add(new ChapterParagraph($"{classification}. {a.Reason}"));
            // Si mantiene il riferimento elastico anche scegliendo Wpl. La classe 4 con Weff non fornisce Wel lordo.
            if(s.ShapeFactor is double shape)
                b.Add(new ChapterFormula(@"\frac{W_{pl}}{W_{el}} = "+N(shape),$"Rapporto geometrico per l’asse {s.Axis}."));
            if(s.LocalValid)
            {
                string sub=a.Method==BendingMethod.Plastic?"pl":reference;
                b.Add(new ChapterFormula(@"M_{Rd,0} = \frac{W_{"+sub+@"} f_{y}}{γ_{M0}}",
                    $"Resistenza prima della riduzione per taglio secondo NTC 2018 §4.2.4.1.2.3. Modulo adottato per l’asse {s.Axis} in cm³."));
            }
            b.Add(new ChapterTable($"Flessione attorno a {s.Axis} per il taglio massimo",
                [$"W{reference} [cm³]","Wpl [cm³]",$"M{reference},Rd [kNm]","Mpl,Rd [kNm]","In uso"],
                [new[]{N(s.W/1000),s.PlasticW is double wp?N(wp/1000):"—",s.LocalValid?N(critical.ElasticMRd):"—",
                    critical.PlasticMRd is double mp?N(mp):"—",a.Symbol}],null,0));
            b.Add(new ChapterParagraph("Applicabilità locale: "+(s.LocalValid?"ammessa.":"fuori dai limiti geometrici locali.")+
                " Stabilità fuori piano: "+(s.StabilityValid?"ipotesi del modello da riscontrare; nessuna verifica globale eseguita.":"da completare; ritegno efficace non dichiarato.")));
        }
        void Results(MemberCheck[] rows)
        {
            b.Add(new ChapterTable("Azioni e resistenze di progetto",["Elemento","MEd [kNm]","MRd [kNm]","VEd [kN]","VRd [kN]"],
                rows.Select(c=>new[]{c.Name,N(c.MEd),c.HasBendingResistance?N(c.MRd):"—",N(c.VEd),N(c.VRd)}).ToArray(),[1.4,1,1,1,1]));
            b.Add(new ChapterTable("Coefficienti di sicurezza (C.S. ≥ 1)",["Elemento","C.S.ₘ","C.S.ᵥ","Esito"],
                rows.Select(c=>new[]{c.Name,c.HasBendingResistance?N(c.BendingSafetyFactor):"—",N(c.ShearSafetyFactor),!c.Applicable?"Da completare":c.Passed?"Soddisfatta":"Non soddisfatta"}).ToArray(),[1.4,1,1,1.4],1));
        }
    }
}
