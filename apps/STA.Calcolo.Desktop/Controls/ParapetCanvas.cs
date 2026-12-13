using System.Globalization;
using System.Windows;
using System.Windows.Media;
namespace STA.Calcolo.Desktop.Controls;

/// <summary>Primitive grafiche comuni alla vista WPF e alla rasterizzazione della stampa, indipendente dalla sessione video.</summary>
public abstract class ParapetCanvas
{
    public abstract void DrawLine(Pen pen,Point from,Point to);
    public abstract void DrawRectangle(Brush brush,Pen? pen,Rect rect);
    public abstract void DrawRoundedRectangle(Brush brush,Pen? pen,Rect rect,double rx,double ry);
    public abstract void Text(string text,double x,double y,double size,Brush brush);
    public virtual void BoldText(string text,double x,double y,double size,Brush brush)=>Text(text,x,y,size,brush);
}
/// <summary>Adattatore della vista: il disegno rimane vettoriale durante il ridimensionamento.</summary>
public sealed class WpfParapetCanvas(DrawingContext context):ParapetCanvas
{
    public override void DrawLine(Pen pen,Point from,Point to)=>context.DrawLine(pen,from,to);
    public override void DrawRectangle(Brush brush,Pen? pen,Rect rect)=>context.DrawRectangle(brush,pen,rect);
    public override void DrawRoundedRectangle(Brush brush,Pen? pen,Rect rect,double rx,double ry)=>context.DrawRoundedRectangle(brush,pen,rect,rx,ry);
    public override void BoldText(string text,double x,double y,double size,Brush brush)=>
        context.DrawText(new FormattedText(text,CultureInfo.GetCultureInfo("it-IT"),FlowDirection.LeftToRight,new Typeface(new FontFamily("Arial"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),size,brush,1),new Point(x,y));
    public override void Text(string text,double x,double y,double size,Brush brush)=>
        context.DrawText(new FormattedText(text,CultureInfo.GetCultureInfo("it-IT"),FlowDirection.LeftToRight,new Typeface("Arial"),size,brush,1),new Point(x,y));
}
