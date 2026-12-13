using System.IO;
using System.Windows;
using STA.Calcolo.Desktop.Controls;
using STA.Calcolo.Reporting;
using STA.Parapetti.Core;
namespace STA.Calcolo.Desktop.Services;

public interface IParapetReportService { byte[] Word(ParapetProject input,ParapetResult result); }

/// <summary>Stampa unica sul template aziendale: immagini dei controlli reali a 192 dpi e formule native OMML.</summary>
public sealed class ParapetReportService : IParapetReportService
{
    public static byte[] Render(FrameworkElement element,double width,double height)
    {
        using var bitmap=new System.Drawing.Bitmap((int)(width*2),(int)(height*2),System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        bitmap.SetResolution(192,192);
        using(var graphics=System.Drawing.Graphics.FromImage(bitmap))
        {
            graphics.Clear(System.Drawing.Color.White);graphics.ScaleTransform(2,2);
            graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            graphics.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            var canvas=new ParapetRasterCanvas(graphics);
            if(element is ParapetDrawing scheme)scheme.Draw(canvas,new Size(width,height));
            else if(element is ParapetSectionDrawing section)section.Draw(canvas,new Size(width,height));
            else throw new ArgumentException("Tipo di figura non supportato.");
        }
        // Un'immagine vuota non deve entrare nella relazione, anche in caso di problemi del sottosistema grafico.
        var data=bitmap.LockBits(new System.Drawing.Rectangle(0,0,bitmap.Width,bitmap.Height),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        bool hasInk;
        try {
            var pixels=new byte[data.Stride*bitmap.Height];System.Runtime.InteropServices.Marshal.Copy(data.Scan0,pixels,0,pixels.Length);
            hasInk=Enumerable.Range(0,pixels.Length/4).Any(i=>pixels[4*i+3]>0&&pixels[4*i]<240);
        } finally {bitmap.UnlockBits(data);}
        if(!hasInk)throw new InvalidOperationException("Figura della relazione vuota: esportazione interrotta.");
        using var output=new MemoryStream();bitmap.Save(output,System.Drawing.Imaging.ImageFormat.Png);return output.ToArray();
    }

    public byte[] Word(ParapetProject input,ParapetResult result)
    {
        var scheme=Render(new ParapetDrawing {Project=input,Result=result,ShowOverallDimension=false},900,390);
        var diagram=Render(new ParapetDrawing {Project=input,Result=result,Diagram=true},900,320);
        var post=Render(new ParapetSectionDrawing {Section=input.Post},420,240);
        byte[]? rail=input.HandrailEnabled?Render(new ParapetSectionDrawing {Section=input.Handrail},420,240):null;
        return ParapetTemplateWriter.Write(input,ParapetReportBuilder.Build(input,result,scheme,diagram,post,rail));
    }
}
