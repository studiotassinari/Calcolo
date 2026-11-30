using System.Globalization;
using System.Windows;
using System.Windows.Media;
using STA.Calcolo.Desktop.ViewModels;

namespace STA.Calcolo.Desktop.Controls;

/// <summary>
/// Sola sezione, ispirata all'anteprima inferiore di Cerchiatura pyRevitSTA.
/// h è orizzontale, b verticale; muratura grafica b + 10 mm (5 mm per lato).
/// Le dimensioni rimangono proporzionate: nessuna modifica ai maschi murari del progetto.
/// </summary>
public sealed class FrameSectionDrawing : FrameworkElement
{
    public static readonly DependencyProperty PreviewProperty=DependencyProperty.Register(nameof(Preview),typeof(FramePreview),
        typeof(FrameSectionDrawing),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender));
    public FramePreview? Preview {get=>(FramePreview?)GetValue(PreviewProperty);set=>SetValue(PreviewProperty,value);}
    private static readonly Brush Ink=new SolidColorBrush(Color.FromRgb(0x19,0x28,0x45));
    private static readonly Brush Steel=new SolidColorBrush(Color.FromRgb(0x82,0xB2,0xBA));
    private static readonly Pen Outline=new(Ink,1.1);
    private static readonly Pen Hatch=new(Brushes.LightGray,.7);

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if(Preview is not {} data || ActualWidth<150 || ActualHeight<120)return;
        var p=data.Profile;int n=data.SideBySide?data.Count:1;
        double wall=data.WallThicknessMm,wallLength=p.H*.8,total=wallLength+n*p.H;
        double scale=Math.Min((ActualWidth-86)/total,(ActualHeight-90)/wall);
        double left=52+(ActualWidth-86-total*scale)/2,cy=ActualHeight/2-8;
        double top=cy-wall*scale/2,contact=left+wallLength*scale;
        var masonry=new Rect(left,top,wallLength*scale,wall*scale);
        dc.DrawRectangle(Brushes.WhiteSmoke,Outline,masonry);
        dc.PushClip(new RectangleGeometry(masonry));
        for(double x=left-30;x<contact+30;x+=15)dc.DrawLine(Hatch,new(x,top+wall*scale),new(x+30,top));
        dc.Pop();
        // Contorno laminato con raccordi, nelle stesse coordinate h/b dell'anteprima pyRevit.
        for(int i=0;i<n;i++)
        {
            double u=(p.B-p.Tw)/2,l=(p.B+p.Tw)/2;
            string F(double x)=>x.ToString("R",CultureInfo.InvariantCulture);
            string path=$"M 0,0 L {F(p.Tf)},0 L {F(p.Tf)},{F(u-p.R)} A {F(p.R)},{F(p.R)} 0 0 0 {F(p.Tf+p.R)},{F(u)} L {F(p.H-p.Tf-p.R)},{F(u)} A {F(p.R)},{F(p.R)} 0 0 0 {F(p.H-p.Tf)},{F(u-p.R)} L {F(p.H-p.Tf)},0 L {F(p.H)},0 L {F(p.H)},{F(p.B)} L {F(p.H-p.Tf)},{F(p.B)} L {F(p.H-p.Tf)},{F(l+p.R)} A {F(p.R)},{F(p.R)} 0 0 0 {F(p.H-p.Tf-p.R)},{F(l)} L {F(p.Tf+p.R)},{F(l)} A {F(p.R)},{F(p.R)} 0 0 0 {F(p.Tf)},{F(l+p.R)} L {F(p.Tf)},{F(p.B)} L 0,{F(p.B)} Z";
            // Parse restituisce una geometria congelata: la copia consente la trasformazione in pixel.
            var shape=Geometry.Parse(path).Clone();
            shape.Transform=new MatrixTransform(scale,0,0,scale,contact+i*p.H*scale,cy-p.B*scale/2);
            dc.DrawGeometry(Steel,Outline,shape);
        }
        // Quote esterne all'ingombro, con testo sempre leggibile anche per tre o più elementi.
        double dx=left-13,bottom=top+wall*scale;
        dc.DrawLine(Outline,new(dx,top),new(dx,bottom));
        foreach(double y in new[]{top,bottom})dc.DrawLine(Outline,new(dx-4,y),new(dx+4,y));
        dc.PushTransform(new RotateTransform(-90,dx-8,cy));
        Text(dc,$"Sp. {wall/10:0.#} cm",dx-8,cy,true);dc.Pop();
        double end=contact+n*p.H*scale,qy=bottom+23;
        dc.DrawLine(Outline,new(contact,qy),new(end,qy));
        foreach(double x in new[]{contact,end})dc.DrawLine(Outline,new(x,qy-4),new(x,qy+4));
        Text(dc,$"{n*p.H/10:0.#} cm",(contact+end)/2,qy+12,true);
    }
    private void Text(DrawingContext dc,string value,double x,double y,bool centered)
    {
        var text=new FormattedText(value,CultureInfo.GetCultureInfo("it-IT"),FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),12,Ink,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(text,new(x-(centered?text.Width/2:0),y-text.Height/2));
    }
}
