using STA.Muratura.Core;
using STA.Profilati.Core;

/// <summary>Controlli indipendenti per sezioni composte, persistenza e ricerca dei profili.</summary>
internal static class FrameSectionChecks
{
    public static void Run()
    {
        void Near(double x,double y){if(!double.IsFinite(x)||Math.Abs(x-y)>1e-9*Math.Max(1,Math.Abs(y)))throw new Exception($"Sezione composta: {x} != {y}");}
        void Check(bool ok){if(!ok)throw new Exception("Sezione composta: controllo fallito");}
        void Reject(Action action){try{action();}catch(ArgumentException){return;}throw new Exception("Sezione composta: input non valido accettato");}
        var p=ProfileCatalog.All.Single(p=>p.Id=="HEB 160");
        // Due HEB 160: A=54,25 cm², centri ±8 cm, c=16 cm; tre: centri −16,0,+16 cm, c=24 cm.
        Near(p.Area,54.25);Near(p.B,160);Near(p.Tw,8);Near(p.Tf,13);
        var pair=FrameSection.Calculate(p,2,true);Near(pair.J,11928);Near(pair.W,745.5);Near(pair.TransportJ,6944);
        var triple=FrameSection.Calculate(p,3,true);Near(triple.J,35252);Near(triple.W,35252d/24);Near(triple.OverallDepthMm,480);
        var project=MasonryFiles.Example();var before=MasonryCalculator.Total(project.Before);var after=MasonryCalculator.Total(project.After);
        var input=project.Frame with{Enabled=true,Profile=p.Id,NProfiles=2,H=260,SideBySide=true};
        var result=FrameCalculator.Calculate(input,before,after)!;
        Near(result.K,2*12*21000000d*11928/Math.Pow(260,3));Near(result.V,4*275*10*745.5/(1.05*260*100));
        var open=FrameCalculator.Calculate(input with{Portal="open"},before,after)!;Near(open.K,result.K/4);Near(open.V,result.V);
        var independent=FrameCalculator.Calculate(input with{SideBySide=false},before,after)!;
        Check(result.K>independent.K&&result.V>independent.V);
        foreach(var profile in ProfileCatalog.All)
        {
            Check(profile.Area>0&&profile.B>profile.Tw&&profile.H>2*profile.Tf&&profile.R>0);
            // Il singolo mantiene il Wx originale; la somma esplicita controlla il trasporto per n pari e dispari.
            Near(FrameSection.Calculate(profile,1,true).W,profile.Wx);
            foreach(int n in new[]{2,3,4,20})
            {
                double sum=0;for(int i=0;i<n;i++){double d=(i-(n-1)/2d)*profile.H/10;sum+=profile.Jx+profile.Area*d*d;}
                var section=FrameSection.Calculate(profile,n,true);Near(section.J,sum);Near(section.W,sum/(n*profile.H/20));
                Near(FrameSection.Calculate(profile,n,false).W,n*profile.Wx);
            }
        }
        Reject(()=>FrameSection.Calculate(p,0,true));Reject(()=>FrameSection.Calculate(p,-2,false));Reject(()=>FrameSection.Calculate(p,21,true));
        var compound=project with{Frame=input,AdditionalFrames=[input with{NProfiles=3}]};
        var copy=MasonryFiles.Read(MasonryFiles.Write(compound));Check(copy.Version==4&&copy.AllFrames.All(f=>f.SideBySide));
        Near(FrameGroupCalculator.Calculate(copy.AllFrames,before,after).K,result.K+FrameCalculator.Calculate(input with{NProfiles=3},before,after)!.K);
        Reject(()=>MasonryFiles.Read(MasonryFiles.Write(compound).Replace("\"sideBySide\": true,","")));
        Check(!MasonryFiles.Read(MasonryFiles.Write(project).Replace("\"sideBySide\": false,","")).Frame.SideBySide);
        // Il progettista automatico deve valutare ogni candidato con la propria area e profondità.
        foreach(var proposal in FrameCalculator.Design(input,before,after))
        {
            var valid=ProfileCatalog.All.Where(x=>x.Family==proposal.Family).OrderBy(x=>x.Size).Where(x=>
            {
                double j=2*x.Jx+2*x.Area*Math.Pow(x.H/20,2),w=j/(x.H/10);
                double k=2*12*21000000d*j/Math.Pow(260,3),v=4*275*10*w/(1.05*260*100);
                return Math.Abs(((after.K+k)/before.K-1)*100)<=15&&after.Vt+Math.Min(v,v*after.Du/(10000*v/k))>before.Vt;
            }).ToArray();
            Check(proposal.ValidCount==valid.Length&&proposal.Candidate?.Profile.Id==valid.FirstOrDefault()?.Id);
        }
        Console.WriteLine("PASS sezioni affiancate: doppio/triplo, 66 profili, K/V, portali, ricerca, JSON 4 e compatibilità");
    }
}
