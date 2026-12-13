using System.Drawing.Drawing2D;
using System.Windows;
using System.Windows.Media;
using STA.Calcolo.Desktop.Controls;
using Gdi=System.Drawing;
namespace STA.Calcolo.Desktop.Services;

/// <summary>Rasterizzazione GDI+ in memoria: produce figure anche con desktop remoto disconnesso o finestra non visibile.</summary>
internal sealed class ParapetRasterCanvas(Gdi.Graphics graphics):ParapetCanvas
{
    private static Gdi.Color Color(Brush brush)
    {
        var c=((SolidColorBrush)brush).Color;return Gdi.Color.FromArgb(c.A,c.R,c.G,c.B);
    }
    public override void DrawLine(Pen pen,Point from,Point to)
    {using var p=new Gdi.Pen(Color(pen.Brush),(float)pen.Thickness);graphics.DrawLine(p,(float)from.X,(float)from.Y,(float)to.X,(float)to.Y);}
    public override void DrawRectangle(Brush brush,Pen? pen,Rect rect)
    {
        using var fill=new Gdi.SolidBrush(Color(brush));graphics.FillRectangle(fill,(float)rect.X,(float)rect.Y,(float)rect.Width,(float)rect.Height);
        if(pen is not null){using var p=new Gdi.Pen(Color(pen.Brush),(float)pen.Thickness);graphics.DrawRectangle(p,(float)rect.X,(float)rect.Y,(float)rect.Width,(float)rect.Height);}
    }
    public override void DrawRoundedRectangle(Brush brush,Pen? pen,Rect rect,double rx,double ry)
    {
        float d=(float)(2*Math.Min(rx,ry));if(d<=0){DrawRectangle(brush,pen,rect);return;}
        float x=(float)rect.X,y=(float)rect.Y,w=(float)rect.Width,h=(float)rect.Height;
        using var path=new GraphicsPath();path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);path.CloseFigure();
        using var fill=new Gdi.SolidBrush(Color(brush));graphics.FillPath(fill,path);
        if(pen is not null){using var p=new Gdi.Pen(Color(pen.Brush),(float)pen.Thickness);graphics.DrawPath(p,path);}
    }
    public override void BoldText(string text,double x,double y,double size,Brush brush)
    {
        using var font=new Gdi.Font("Arial",(float)size,Gdi.FontStyle.Bold,Gdi.GraphicsUnit.Pixel);
        using var fill=new Gdi.SolidBrush(Color(brush));graphics.DrawString(text,font,fill,(float)x,(float)y,Gdi.StringFormat.GenericTypographic);
    }
    public override void Text(string text,double x,double y,double size,Brush brush)
    {
        using var font=new Gdi.Font("Arial",(float)size,Gdi.FontStyle.Regular,Gdi.GraphicsUnit.Pixel);
        using var fill=new Gdi.SolidBrush(Color(brush));graphics.DrawString(text,font,fill,(float)x,(float)y,Gdi.StringFormat.GenericTypographic);
    }
}
