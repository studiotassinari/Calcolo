using STA.Parapetti.Core;
using STA.Profilati.Core;

/// <summary>Confronti analitici e inviluppi indipendenti, senza riutilizzare le formule d'inviluppo da verificare.</summary>
internal static class ParapetChecks
{
    private static void Near(double actual,double expected,double tolerance=1e-8)
    {if(Math.Abs(actual-expected)>tolerance*Math.Max(1,Math.Abs(expected)))throw new Exception($"Parapetti: {actual} != {expected}");}
    private static void Check(bool ok,string message){if(!ok)throw new Exception("Parapetti: "+message);}
    private static void Reject(Action action){try{action();}catch(ArgumentException){return;}throw new Exception("Parapetti: dato errato accettato");}
    public static void Run()
    {
        var p=new ParapetProject();var r=ParapetCalculator.Calculate(p);
        Near(r.Posts[0].VEd,2.7);Near(r.Posts[0].MEd,2.97);Near(r.Handrail!.MEd,.81);Near(r.Handrail.VEd,2.7);
        Check(r.Posts.All(x=>x.Deflection is null),"deformazione attiva di default");
        var uniform=ContinuousBeam.Envelope([1200,1200],3,false);
        Near(uniform.ReactionsMax[1],4500);Near(uniform.ReactionsMin[1],4500);
        var three=ContinuousBeam.Solve([1200,1200],[3,3]);
        Near(three.Reactions[0],1350);Near(three.Reactions[1],4500);Near(three.Reactions[2],1350);
        Near(three.Spans[0].Moment(1200),-540000);Near(three.Spans[1].M0,-540000);
        // Trave su due appoggi: 5qL^4/(384EI) non entra nel limite richiesto della sommità; si controlla la sola mensola.
        var d=ParapetCalculator.Calculate(p with {CheckTopDeflection=true});
        Near(d.Posts[0].Deflection!.Value,1800*Math.Pow(1100,3)/(3*210000*r.PostSection.I));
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
        var props=r.PostSection;Near(props.Area,80*80-72*72-(4-Math.PI)*(8*8-4*4));Near(props.Iy,props.Iz);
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
        Reject(()=>ParapetSections.Calculate(new(){Radius=0},275));
        Reject(()=>ParapetFiles.Read(ParapetFiles.Write(p).Replace("\"Version\": 1","\"Version\": 99")));
        var restored=ParapetFiles.Read(ParapetFiles.Write(p with{Spans=[.9,1.3,1.1],CheckTopDeflection=true}));
        Check(restored.Spans.SequenceEqual(new[]{.9,1.3,1.1})&&restored.CheckTopDeflection,"round trip");
        var max=ParapetCalculator.Calculate(p with{Spans=Enumerable.Repeat(1.2,19).ToArray()});
        Check(max.Posts.Length==20,"20 appoggi");
        Console.WriteLine("PASS parapetti: casi analitici, equilibrio, continuità, inviluppi contro enumerazione, sezioni, SLE opzionale, validazione e JSON");
    }
}
