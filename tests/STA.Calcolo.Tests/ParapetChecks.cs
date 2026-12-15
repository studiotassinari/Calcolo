using STA.Parapetti.Core;
using STA.Profilati.Core;

/// <summary>Confronti analitici e inviluppi indipendenti, senza riutilizzare le formule d'inviluppo da verificare.</summary>
internal static class ParapetChecks
{
    private static void Near(double actual,double expected,double tolerance=1e-8)
    {if(Math.Abs(actual-expected)>tolerance*Math.Max(1,Math.Abs(expected)))throw new Exception($"Parapetti: {actual} != {expected}");}
    private static void Check(bool ok,string message){if(!ok)throw new Exception("Parapetti: "+message);}
    private static void Reject(Action action){try{action();}catch(ArgumentException){return;}throw new Exception("Parapetti: dato errato accettato");}
    /// <summary>Le soglie includono l'estremo superiore. Il confronto numerico usa le larghezze
    /// di strisce orizzontali e non la formula analitica dei quattro spigoli.</summary>
    private static double IntegratePlastic(double b,double h,double radius)
    {
        const int n=50000;
        double dz=h/(2*n),sum=0;
        for(int i=0;i<n;i++)
        {
            double z=(i+.5)*dz,d=Math.Max(0,z-h/2+radius);
            sum+=2*dz*z*(b-2*radius+2*Math.Sqrt(radius*radius-d*d));
        }
        return sum;
    }

    private static void PlasticChecks()
    {
        var box=new SectionInput{Family="RHS",H=100,B=80,T=2.5};
        var a=ParapetSections.Calculate(box,275);
        Near(a.Analysis.WplY!.Value,IntegratePlastic(80,100,5)-IntegratePlastic(75,95,2.5),1e-6);
        Near(a.Analysis.WplZ!.Value,IntegratePlastic(100,80,5)-IntegratePlastic(95,75,2.5),1e-6);
        Near(a.ShapeFactor!.Value,a.Analysis.WplY.Value/a.Wy);
        var square=ParapetSections.Calculate(new(),275);
        Near(square.Analysis.WplY!.Value,square.Analysis.WplZ!.Value);
        Check(a.Analysis is {Class:1,Method:BendingMethod.Plastic},"RHS plastico iniziale");

        // Con fy = 235 MPa le soglie diventano intere e si possono provare entrambi i lati del confine.
        foreach(var (limit,k) in new[]{(33,1),(38,2),(42,3)})
        {
            var edge=box with{B=limit+4,H=60,T=1};
            Check(ParapetSections.Calculate(edge,235).Analysis.Class==k,"limite parete compressa");
            Check(ParapetSections.Calculate(edge with{B=edge.B+.001},235).Analysis.Class==k+1,"oltre limite parete compressa");
        }
        foreach(var (limit,k) in new[]{(72,1),(83,2),(124,3)})
        {
            var edge=box with{B=30,H=limit+4,T=1};
            Check(ParapetSections.Calculate(edge,235).Analysis.Class==k,"limite anima inflessa");
            Check(ParapetSections.Calculate(edge with{H=edge.H+.001},235).Analysis.Class==k+1,"oltre limite anima inflessa");
        }
        foreach(var (limit,k) in new[]{(50,1),(70,2),(90,3)})
        {
            var chs=new SectionInput{Family="CHS",Diameter=limit,T=1};
            var ring=ParapetSections.Calculate(chs,235);
            Near(ring.Analysis.WplY!.Value,(Math.Pow(limit,3)-Math.Pow(limit-2,3))/6);
            Check(ring.Analysis.Class==k&&ring.Analysis.CanUsePlastic==(k<3),"classe CHS");
            Check(ParapetSections.Calculate(chs with{Diameter=limit+.001},235).Analysis.Class==k+1,"oltre limite CHS");
        }
        var thin=box with{T=2};
        Check(ParapetSections.Calculate(thin,235).Analysis is {Class:2,Method:BendingMethod.Plastic},"classe 2 plastica");
        Check(ParapetSections.Calculate(thin,275).Analysis is {Class:3,Method:BendingMethod.Elastic},"classe 3 elastica");
        Check(ParapetSections.Calculate(thin with{Axis="z"},235).Analysis.Class==4,"rotazione classe 4");
        var blocked=ParapetCalculator.Calculate(new(){Post=thin,Fy=355});
        Check(!blocked.Posts[0].HasBendingResistance&&!blocked.Posts[0].Passed,"classe 4 lorda con MRd");
        var h=ParapetSections.Calculate(new(){Family="H",ProfileId="HEA 100"},235);
        Near(h.Analysis.WplY!.Value,83013.1,1e-5);Near(h.Analysis.WplZ!.Value,41140.35,1e-5);
        var flat=new SectionInput{Family="FLAT",B=40,H=10,Axis="z"};
        var bar=ParapetSections.Calculate(flat,275);
        Near(bar.ShapeFactor!.Value,1.5);Near(bar.Analysis.WplZ!.Value,4000);
        Check(!bar.Analysis.CanUsePlastic&&ParapetSections.Calculate(flat with{FlatClass=2},275).Analysis.CanUsePlastic,
            "classe del piatto non dichiarata");
        var manual=new SectionInput{Family="CUSTOM",SectionClass=2,LaterallyRestrained=true};
        Check(!ParapetSections.Calculate(manual,275).Analysis.CanUsePlastic,"Wpl manuale inventato");
        Reject(()=>ParapetSections.Calculate(manual with{WplY=500},275));
        Near(ParapetSections.Calculate(manual with{WplY=32000},275).Analysis.Modulus,32000);
        var effective=ParapetSections.Calculate(manual with{SectionClass=4,EffectiveProperties=true,WplY=32000},275);
        Check(effective.Analysis.Method==BendingMethod.Effective&&effective.ShapeFactor is null,"classe 4 con Weff");
        Near(effective.Analysis.Modulus,manual.Wy);

        var p=new ParapetProject{Post=box,Handrail=box with{UsePlasticModulus=false},CheckTopDeflection=true};
        var result=ParapetCalculator.Calculate(p);
        var plastic=result.Posts[0];
        Near(plastic.MRd,a.Analysis.WplY.Value*p.Fy/p.GammaM/1e6);
        Near(plastic.ElasticMRd,a.Wy*p.Fy/p.GammaM/1e6);
        Near(plastic.MRd/plastic.ElasticMRd,a.ShapeFactor.Value);
        Near(result.Handrail!.MRd,plastic.ElasticMRd);
        var elastic=ParapetCalculator.Calculate(p with{Post=box with{UsePlasticModulus=false}}).Posts[0];
        Near(elastic.MRd,plastic.ElasticMRd);Near(elastic.MEd,plastic.MEd);Near(elastic.Deflection!.Value,plastic.Deflection!.Value);
        // Taglio elevato: a VEd/VRd = 0,75 entrambe le resistenze sono ridotte del 25%.
        var high=ParapetCalculator.Calculate(p with{HandrailEnabled=false,Spacing=1,Hk=.75*plastic.VRd/p.GammaQ}).Posts[0];
        Near(high.MRd,.75*plastic.MRd);Near(high.ElasticMRd,.75*plastic.ElasticMRd);
        var saved=ParapetFiles.Read(ParapetFiles.Write(p));
        Check(saved.Post.UsePlasticModulus&&!saved.Handrail.UsePlasticModulus,"preferenze indipendenti perse");
        var old=ParapetFiles.Read("""{"Post":{"Family":"SHS"},"Handrail":{"Family":"CHS"}}""");
        Check(!old.Post.UsePlasticModulus&&!old.Handrail.UsePlasticModulus,"progetto storico convertito in plastico");
    }

    /// <summary>Confronto con celle dei tre sagomari e con un calcolo ordinario a parità di sezione.</summary>
    private static void CatalogChecks()
    {
        var project=new ParapetProject { Spans=[1,1,1,1],Height=1.15,CheckTopDeflection=true,DeflectionLimit=1 };
        foreach(var (family,rows,total,green) in new[]{("CHS",39,935,347),("SHS",28,374,145),("RHS",60,651,234)})
        {
            var cells=ParapetCatalog.Evaluate(project,ParapetMember.Post,family,false);
            var sizes=cells.GroupBy(c=>(c.Major,c.Minor)).ToArray();
            Check(sizes.Length==rows&&cells.Length==total&&cells.Count(c=>c.Supply==SupplyTime.Immediate)==green,"dimensioni sagomario "+family);
            Check(sizes.All(g=>g.Any(c=>c.Supply==SupplyTime.Immediate)&&g.Select(c=>c.Thickness).Distinct().Count()==g.Count()),
                "righe senza disponibilità immediata o spessori ripetuti");
            Check(cells.All(c=>c.Passed==(c.Safety>=1)),"esito catalogo e C.S. discordanti");
            foreach(var cell in cells.Where(c=>c.Proposal!=null&&c.Safety!=null).Where((_,i)=>i%17==0))
            {
                var applied=ParapetCalculator.Calculate(project with{Post=cell.Proposal!.Section});
                double governing=applied.Posts.Min(c=>Math.Min(Math.Min(c.BendingSafetyFactor,c.ShearSafetyFactor),c.DeflectionSafetyFactor!.Value));
                Near(cell.Safety!.Value,governing);
            }
            if(family=="CHS")
            {
                Check(!cells.Any(c=>c.Major==17.2),"verde chiaro interpretato come disponibilità immediata");
                var d=cells.Where(c=>c.Major==21.3).ToDictionary(c=>c.Thickness,c=>c.Supply);
                Check(d[2.6]==SupplyTime.Immediate&&d[2.3]==SupplyTime.Short&&d[2]==SupplyTime.Medium&&d[5]==SupplyTime.Medium&&d[5.6]==SupplyTime.Order,
                    "legenda CHS o posizione delle colonne errata");
            }
            if(family=="SHS")
            {
                Check(cells.Single(c=>c.Major==40&&c.Thickness==4).Supply==SupplyTime.Immediate,"SHS 40x4");
                Check(cells.Single(c=>c.Major==40&&c.Thickness==8) is {Safety:null,Passed:false,Warning:not null},"raggio fuori campo");
            }
        }
        // Un mancorrente con lato lungo orizzontale usa b maggiore, flessione su z e preferenza elastica.
        project=project with{Handrail=project.Handrail with{UsePlasticModulus=false}};
        var rail=ParapetCatalog.Evaluate(project,ParapetMember.Handrail,"RHS",true)
            .Single(c=>c.Major==80&&c.Minor==40&&c.Thickness==4);
        var candidate=rail.Proposal!;
        Check(candidate.Section is {B:80,H:40,Axis:"z",UsePlasticModulus:false}&&candidate.Properties.Analysis.Method==BendingMethod.Elastic,
            "orientamento RHS o metodo del mancorrente");
        var check=ParapetCalculator.Calculate(project with{Handrail=candidate.Section}).Handrail!;
        Near(rail.Safety!.Value,Math.Min(check.BendingSafetyFactor,check.ShearSafetyFactor));
    }

    public static void Run()
    {
        PlasticChecks();
        CatalogChecks();
        var p=new ParapetProject();var r=ParapetCalculator.Calculate(p);
        Near(r.Posts[0].VEd,2.7);Near(r.Posts[0].MEd,2.97);Near(r.Handrail!.MEd,.81);Near(r.Handrail.VEd,2.7);
        Near(r.Posts[0].BendingSafetyFactor,r.Posts[0].MRd/r.Posts[0].MEd);Near(r.Handrail.ShearSafetyFactor,r.Handrail.VRd/r.Handrail.VEd);
        Check(r.Posts.All(x=>x.Deflection is null),"deformazione attiva di default");
        var uniform=ContinuousBeam.Envelope([1200,1200],3,false);
        Near(uniform.ReactionsMax[1],4500);Near(uniform.ReactionsMin[1],4500);
        var three=ContinuousBeam.Solve([1200,1200],[3,3]);
        Near(three.Reactions[0],1350);Near(three.Reactions[1],4500);Near(three.Reactions[2],1350);
        Near(three.Spans[0].Moment(1200),-540000);Near(three.Spans[1].M0,-540000);
        // Trave su due appoggi: 5qL^4/(384EI) non entra nel limite richiesto della sommità; si controlla la sola mensola.
        var d=ParapetCalculator.Calculate(p with {CheckTopDeflection=true});
        Near(d.Posts[0].Deflection!.Value,1800*Math.Pow(1100,3)/(3*210000*r.PostSection.I));
        Near(d.Posts[0].DeflectionSafetyFactor!.Value,p.DeflectionLimit/d.Posts[0].Deflection!.Value);
        var alone=ParapetCalculator.Calculate(p with {HandrailEnabled=false});
        Near(alone.Posts.Single().VEd,5.4);Near(alone.Posts.Single().MEd,5.94);
        Check(alone.Handrail is null&&alone.Beam is null,"mancorrente disattivato");
        // Raddoppiare Hk deve raddoppiare tutte le azioni.
        var doubled=ParapetCalculator.Calculate(p with{Hk=6});
        Near(doubled.Handrail!.MEd,2*r.Handrail.MEd);Near(doubled.Posts[0].VEd,2*r.Posts[0].VEd);

        // Confronto con enumerazione completa di tutte le disposizioni per luci diseguali.
        for(int spans=1;spans<=7;spans++)
        {
            double[] lengths=Enumerable.Range(0,spans).Select(i=>750d+137*i).ToArray();
            var env=ContinuousBeam.Envelope(lengths,2.3,true);double maxM=0,maxV=0;
            var maxR=new double[spans+1];var minR=new double[spans+1];
            for(int mask=0;mask<(1<<spans);mask++)
            {
                double[] qs=Enumerable.Range(0,spans).Select(i=>(mask&(1<<i))!=0?2.3:0).ToArray();
                var solution=ContinuousBeam.Solve(lengths,qs);
                Near(solution.Reactions.Sum(),lengths.Zip(qs,(l,q)=>l*q).Sum());
                double expectedMoment=0,position=0,actualMoment=0;
                for(int i=0;i<spans;i++){expectedMoment+=qs[i]*lengths[i]*(position+lengths[i]/2);position+=lengths[i];actualMoment+=solution.Reactions[i+1]*position;}
                Near(actualMoment,expectedMoment);
                for(int i=0;i<=spans;i++){maxR[i]=Math.Max(maxR[i],solution.Reactions[i]);minR[i]=Math.Min(minR[i],solution.Reactions[i]);}
                foreach(var s in solution.Spans)
                {
                    var x=new List<double>{0,s.Length};if(s.Q!=0&&s.V0/s.Q>0&&s.V0/s.Q<s.Length)x.Add(s.V0/s.Q);
                    maxM=Math.Max(maxM,x.Max(z=>Math.Abs(s.Moment(z))));
                    maxV=Math.Max(maxV,Math.Max(Math.Abs(s.V0),Math.Abs(s.Shear(s.Length))));
                }
                for(int i=1;i<spans;i++)Near(solution.Spans[i-1].Moment(lengths[i-1]),solution.Spans[i].M0);
            }
            Near(env.MaxMoment,maxM);Near(env.MaxShear,maxV);
            for(int i=0;i<=spans;i++){Near(env.ReactionsMax[i],maxR[i]);Near(env.ReactionsMin[i],minR[i]);}
        }
        // Area dello scatolare raccordato confrontata con sottrazione geometrica indipendente.
        var props=r.PostSection;Near(props.Area,40*40-32*32-(4-Math.PI)*(8*8-4*4));Near(props.Iy,props.Iz);
        var rhs=ParapetSections.Calculate(new(){Family="RHS",H=100,B=50,T=4,Radius=8},275);
        var rotated=ParapetSections.Calculate(new(){Family="RHS",H=100,B=50,T=4,Radius=8,Axis="z"},275);
        Check(rhs.I>rotated.I,"rotazione asse");
        var hp=ProfileCatalog.All.First(x=>x.Family=="HEA");
        var hs=ParapetSections.Calculate(new(){Family="H",ProfileId=hp.Id},275);
        Near(hs.Iy,hp.Jx*10000);Check(!hs.StabilityValid,"H senza ritegno dichiarato");
        var slender=ParapetCalculator.Calculate(p with{Post=new(){H=500,B=500,T=1,Radius=2}});
        Check(!slender.Passed&&!slender.PostSection.LocalValid,"classe 4 lorda");
        var custom=new SectionInput{Family="CUSTOM",SectionClass=4,EffectiveProperties=true,LaterallyRestrained=true};
        Check(ParapetSections.Calculate(custom,275).LocalValid,"proprietà efficaci");
        Reject(()=>ParapetCalculator.Calculate(p with{Height=double.NaN}));
        Reject(()=>ParapetCalculator.Calculate(p with{Spans=[1,0]}));
        Reject(()=>ParapetCalculator.Calculate(p with{CheckTopDeflection=true,DeflectionLimit=0}));
        Near(ParapetSections.Calculate(new(){Radius=0},275).Iy,props.Iy);
        Near(ParapetSections.CornerRadius(6),12);Near(ParapetSections.CornerRadius(8),20);Near(ParapetSections.CornerRadius(12),36);
        var flat=ParapetSections.Calculate(p.Handrail,275);
        Near(flat.Area,400);Near(flat.Iy,40*Math.Pow(10,3)/12);Near(flat.Iz,10*Math.Pow(40,3)/12);
        Near(flat.Wz,10*40*40/6d);Near(flat.Av,400*2/3d);
        Check(!flat.StabilityValid,"piatto forte senza ritegno");
        Check(ParapetSections.Calculate(p.Handrail with{Axis="y"},275).StabilityValid,"piatto asse debole");
        Check(ParapetSections.Calculate(p.Handrail with{LaterallyRestrained=true},275).StabilityValid,"piatto con ritegno");
        foreach(var member in new[]{ParapetMember.Post,ParapetMember.Handrail})foreach(bool sle in new[]{true,false})
        {
            var designProject=p with{CheckTopDeflection=sle};
            var candidates=ParapetDesigner.Find(designProject,member);
            Check(candidates.Length>=3,"meno di tre alternative per il caso di prova");
            Check(candidates.Select(c=>c.Name).Distinct().Count()==candidates.Length,"alternative duplicate");
            Check(candidates.Select(c=>c.Mass).SequenceEqual(candidates.Select(c=>c.Mass).Order()),"ordinamento per massa");
            foreach(var candidate in candidates)
            {
                var applied=member==ParapetMember.Post?designProject with{Post=candidate.Section}:designProject with{Handrail=candidate.Section};
                var actual=ParapetCalculator.Calculate(applied);
                var checks=member==ParapetMember.Post?actual.Posts:[actual.Handrail!];
                Check(checks.All(c=>c.Passed&&c.BendingSafetyFactor>=1&&c.ShearSafetyFactor>=1&&(c.DeflectionSafetyFactor is null or >=1)),"proposta non verificata dopo l'applicazione");
                for(int i=0;i<checks.Length;i++) {Near(checks[i].BendingRatio,candidate.Checks[i].BendingRatio);Near(checks[i].Deflection??0,candidate.Checks[i].Deflection??0);}
            }
        }
        var flatDesign=ParapetDesigner.Find(p with{Handrail=p.Handrail with{LaterallyRestrained=true}},ParapetMember.Handrail,true);
        Check(flatDesign.Length>=3&&flatDesign.All(c=>c.Section.Family=="FLAT"&&c.Checks.All(v=>v.Passed)),"progetto piatti");
        Check(ParapetDesigner.Find(p,ParapetMember.Handrail,true).Length==0,"piatti forti proposti senza ritegno");
        Check(ParapetDesigner.Find(p with{Height=20,Hk=1000,CheckTopDeflection=true,DeflectionLimit=.001},ParapetMember.Post).Length==0,"nessuna alternativa fittizia");
        Reject(()=>ParapetFiles.Read(ParapetFiles.Write(p).Replace("\"Version\": 1","\"Version\": 99")));
        var restored=ParapetFiles.Read(ParapetFiles.Write(p with{Spans=[.9,1.3,1.1],CheckTopDeflection=true}));
        Check(!restored.EqualSpans,"le luci storiche diverse devono rimanere indipendenti");
        Check(ParapetFiles.Read(ParapetFiles.Write(p)).EqualSpans,"opzione luci uguali persa");
        Check(restored.Spans.SequenceEqual(new[]{.9,1.3,1.1})&&restored.CheckTopDeflection,"round trip");
        var max=ParapetCalculator.Calculate(p with{Spans=Enumerable.Repeat(1.2,19).ToArray()});
        Check(max.Posts.Length==20,"20 appoggi");
        // Valori indipendenti tabellati CHS 48,3×3,2 (Eurocode Applied, arrotondamenti della tabella).
        var tube=new SectionInput{Family="CHS",Diameter=48.3,T=3.2};var chs=ParapetSections.Calculate(tube,235);
        Near(chs.Area,453,.002);Near(chs.Iy,115900,.001);Near(chs.Wy,4797,.001);Near(chs.AvY,288.64);
        Near(ParapetWeights.PerMetre(chs.Area),3.56,.002);Near(chs.Iy,chs.Iz);Near(chs.Wy,chs.Wz);
        Near(ParapetSections.Calculate(tube with{Axis="z"},235).W,chs.W);
        Check(ParapetSections.Calculate(tube with{Diameter=90,T=1},235).LocalValid,"CHS limite classe 3");
        Check(!ParapetSections.Calculate(tube with{Diameter=90.01,T=1},235).LocalValid,"CHS classe 4 ammessa");
        Check(!ParapetSections.Calculate(tube with{Diameter=60,T=1},355).LocalValid,"CHS classe non dipende da fy");
        Reject(()=>ParapetSections.Calculate(tube with{Diameter=6,T=3},275));Reject(()=>ParapetSections.Calculate(tube with{Diameter=double.NaN},275));
        var tubeProject=p with{Post=tube,Handrail=tube};
        Near(ParapetFiles.Read(ParapetFiles.Write(tubeProject)).Post.Diameter,48.3);
        foreach(var member in new[]{ParapetMember.Post,ParapetMember.Handrail})
        {
            var alternatives=ParapetDesigner.Find(tubeProject,member,true);
            Check(alternatives.Length>=3&&alternatives.All(c=>c.Section.Family=="CHS"&&c.Checks.All(v=>v.Passed)),"alternative CHS non verificate");
        }
        // Massa con geometria elementare: 5 montanti da 1,2 m, area 400 mm²; mancorrente 4,04 m.
        var massProject=p with{Height=1.2,Spans=[1,1,1,1],Post=new(){Family="FLAT",B=40,H=10,LaterallyRestrained=true},Handrail=p.Handrail with{LaterallyRestrained=true}};
        var mass=ParapetWeights.Calculate(massProject,ParapetCalculator.Calculate(massProject));
        Near(mass.SinglePost,3.768);Near(mass.AllPosts!.Value,18.84);Near(mass.Handrail!.Value,12.6856);Near(mass.Total!.Value,31.5256);Near(mass.PerMetre!.Value,7.8814);
        Check(mass.PostCount==5,"numero montanti nella stima");Near(mass.SpanLength!.Value,4);Near(mass.HandrailLength!.Value,4.04);
        Near(ParapetDimensions.OverallLength(tubeProject)!.Value,1.2483);
        var singleProject=massProject with{HandrailEnabled=false};var singleMass=ParapetWeights.Calculate(singleProject,ParapetCalculator.Calculate(singleProject));
        Near(singleMass.SinglePost,3.768);Check(singleMass.Total is null&&singleMass.PerMetre is null,"totali inventati senza schema completo");
        var manualProject=massProject with{Post=custom};var manualMass=ParapetWeights.Calculate(manualProject,ParapetCalculator.Calculate(manualProject));
        Near(manualMass.HandrailLength!.Value,4);Check(manualMass.Note.Contains("somma delle campate"),"lunghezza manuale non dichiarata");
        Console.WriteLine("PASS parapetti: casi analitici, equilibrio, continuità, inviluppi contro enumerazione, sezioni, SLE opzionale, validazione e JSON");
    }
}
