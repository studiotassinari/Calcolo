using STA.Profilati.Core;
namespace STA.Muratura.Core;

/// <summary>Proprietà per colonna: inerzia e modulo elastico sull'asse forte, in cm⁴ e cm³.</summary>
public sealed record FrameSection(double J, double W, double TransportJ, double OverallDepthMm)
{
    /// <summary>
    /// Profili uguali a contatto lungo h, con piena collaborazione dei collegamenti.
    /// dᵢ = (i − (n−1)/2) h; Σdᵢ² = h² n(n²−1)/12. Il trasporto usa h in cm.
    /// Il modulo resistente composto è J/c con c = n h/2, non la somma dei Wx.
    /// </summary>
    public static FrameSection Calculate(SteelProfile profile, int count, bool sideBySide)
    {
        MasonryCalculator.Positive(count,profile.Jx,profile.Wx,profile.H);
        if(sideBySide && count>20)throw new ArgumentException("Impostare da 1 a 20 profili affiancati per colonna.");
        // Anche con l'opzione attiva, un solo elemento conserva Wx tabellato e i suoi arrotondamenti.
        if(!sideBySide || count==1)return new(count*profile.Jx,count*profile.Wx,0,profile.H);
        MasonryCalculator.Positive(profile.Area);
        double n=count, depth=n*profile.H;
        double transport=profile.Area*Math.Pow(profile.H/10,2)*n*(n*n-1)/12;
        double j=n*profile.Jx+transport,w=j/(depth/20);
        MasonryCalculator.Positive(j,w,transport,depth);
        return new(j,w,transport,depth);
    }
}
