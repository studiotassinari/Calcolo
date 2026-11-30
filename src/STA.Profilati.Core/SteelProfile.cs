namespace STA.Profilati.Core;
/// <summary>Sezione laminata: dimensioni in mm, area in cm², Jx in cm⁴ e Wx in cm³.</summary>
public sealed record SteelProfile(string Id, string Family, int Size, double H, double Jx, double Wx, string Source)
{
    public double B {get;init;}
    public double Tw {get;init;}
    public double Tf {get;init;}
    public double R {get;init;}
    public double Area {get;init;}
}
