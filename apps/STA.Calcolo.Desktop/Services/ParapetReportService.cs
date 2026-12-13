using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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
        element.Measure(new Size(width,height));element.Arrange(new Rect(0,0,width,height));element.UpdateLayout();
        var bitmap=new RenderTargetBitmap((int)(width*2),(int)(height*2),192,192,PixelFormats.Pbgra32);bitmap.Render(element);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var output=new MemoryStream();encoder.Save(output);return output.ToArray();
    }
    public byte[] Word(ParapetProject input,ParapetResult result)
    {
        var scheme=Render(new ParapetDrawing {Project=input,Result=result},900,270);
        var diagram=Render(new ParapetDrawing {Project=input,Result=result,Diagram=true},900,250);
        var post=Render(new ParapetSectionDrawing {Section=input.Post},420,240);
        byte[]? rail=input.HandrailEnabled?Render(new ParapetSectionDrawing {Section=input.Handrail},420,240):null;
        return TemplateChapterWriter.Write(ParapetReportBuilder.Build(input,result,scheme,diagram,post,rail));
    }
}
