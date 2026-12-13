using System.Globalization;
using System.Windows;
using System.Windows.Media;
using STA.Parapetti.Core;
using STA.Profilati.Core;
namespace STA.Calcolo.Desktop.Controls;

/// <summary>Disegni vettoriali degli schemi e dei diagrammi, condivisi dalla finestra e dalla relazione.</summary>
public sealed class ParapetDrawing : FrameworkElement
{
    public static readonly DependencyProperty ProjectProperty=DependencyProperty.Register(nameof(Project),typeof(ParapetProject),typeof(ParapetDrawing),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ResultProperty=DependencyProperty.Register(nameof(Result),typeof(ParapetResult),typeof(ParapetDrawing),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty DiagramProperty=DependencyProperty.Register(nameof(Diagram),typeof(bool),typeof(ParapetDrawing),new FrameworkPropertyMetadata(false,FrameworkPropertyMetadataOptions.AffectsRender));
    public ParapetProject? Project {get=>(ParapetProject?)GetValue(ProjectProperty);set=>SetValue(ProjectProperty,value);}
    public ParapetResult? Result {get=>(ParapetResult?)GetValue(ResultProperty);set=>SetValue(ResultProperty,value);}
    public bool Diagram {get=>(bool)GetValue(DiagramProperty);set=>SetValue(DiagramProperty,value);}
    internal static readonly Brush Ink=new SolidColorBrush(Color.FromRgb(25,40,69)),Teal=new SolidColorBrush(Color.FromRgb(19,95,110));
    internal static void Text(ParapetCanvas dc,string text,double x,double y,double size=13,Brush? brush=null)=>
        dc.Text(text,x,y,size,brush??Ink);
    internal static void Line(ParapetCanvas dc,double x1,double y1,double x2,double y2,Brush? brush=null,double thickness=1.5)=>
        dc.DrawLine(new Pen(brush??Ink,thickness),new Point(x1,y1),new Point(x2,y2));
    internal static void Arrow(ParapetCanvas dc,double x,double y,double xx,double yy)
    {
        Line(dc,x,y,xx,yy,Teal,2);double a=Math.Atan2(yy-y,xx-x);
        Line(dc,xx,yy,xx-7*Math.Cos(a-.45),yy-7*Math.Sin(a-.45),Teal,2);Line(dc,xx,yy,xx-7*Math.Cos(a+.45),yy-7*Math.Sin(a+.45),Teal,2);
    }
    protected override void OnRender(DrawingContext dc) { base.OnRender(dc);Draw(new WpfParapetCanvas(dc),RenderSize); }
    /// <summary>Disegno immediato condiviso con la stampa: non dipende dal ciclo di layout di una finestra.</summary>
    public void Draw(ParapetCanvas dc,Size size)
    {
        dc.DrawRectangle(Brushes.White,null,new Rect(size));
        var p=Project;if(p is null||size.Width<100||size.Height<100)return;
        if(Diagram){DrawDiagram(dc,p,size);return;}
        double width=size.Width, y=85, bottom=size.Height-45, left=85, right=width-45;
        Text(dc,$"Spinta al bordo superiore: Hk = {p.Hk:0.###} kN/m",14,10,15,Teal);
        if(!p.HandrailEnabled)
        {
            double x=width/2;Line(dc,x,y,x,bottom,Ink,6);Arrow(dc,x-65,y,x,y);
            Text(dc,$"i = {p.Spacing:0.###} m",x+20,y+20);Base(dc,x,bottom);
            Text(dc,$"h = {p.Height:0.###} m",x-105,(y+bottom)/2);
            Text(dc,"Montante a mensola; Fk = Hk · i",15,size.Height-25);return;
        }
        double total=p.Spans.Sum();if(total<=0||p.Spans.Any(v=>v<=0))return;
        Text(dc,$"Mancorrente: {p.Spans.Length+1} appoggi, {p.Spans.Length} campate",14,32,12);
        Line(dc,left,y,right,y,Ink,5);double sum=0;
        for(int i=0;i<=p.Spans.Length;i++)
        {
            double x=left+(right-left)*sum/total;Line(dc,x,y,x,bottom,Ink,4);Base(dc,x,bottom);
            Text(dc,$"A{i+1}",x-8,bottom+12,11);
            if(i<p.Spans.Length)
            {
                double next=x+(right-left)*p.Spans[i]/total;Arrow(dc,(x+next)/2-18,y-25,(x+next)/2,y-2);
                if(p.Spans.Length<=8)Text(dc,$"L{i+1}={p.Spans[i]:0.##} m",(x+next)/2-26,y+20,11);
                sum+=p.Spans[i];
            }
        }
        Line(dc,left-30,y,left-30,bottom);Line(dc,left-36,y,left-24,y);Line(dc,left-36,bottom,left-24,bottom);
        Text(dc,$"h={p.Height:0.##} m",5,(y+bottom)/2,11);
    }
    private static void Base(ParapetCanvas dc,double x,double y)
    {Line(dc,x-13,y,x+13,y,Ink,2);for(int i=-12;i<=12;i+=6)Line(dc,x+i,y,x+i-5,y+7);}
    private void DrawDiagram(ParapetCanvas dc,ParapetProject p,Size size)
    {
        if(Result is null){Text(dc,"Eseguire il calcolo per visualizzare i diagrammi.",15,20);return;}
        double w=size.Width,h=size.Height;var post=Result.Posts.MaxBy(r=>r.MEd)!;
        Text(dc,"Montante più sollecitato",12,8,14);double x=60,top=55,bot=h-45;
        Line(dc,x,top,x,bot,Ink,4);Base(dc,x,bot);Arrow(dc,x-35,top,x,top);
        Line(dc,x+30,top,x+30,bot);Line(dc,x+30,top,x+120,bot,Teal,2);Line(dc,x+30,bot,x+120,bot,Teal,2);
        Text(dc,$"MEd = {post.MEd:0.###} kNm",12,h-30,12);
        if(Result.Beam is not { } b)return;
        double start=Math.Max(230,w*.34),end=w-30,total=p.Spans.Sum()*1000,axis=(h+25)/2,scale=(h-125)/2/(Math.Max(b.Uniform.Spans.Max(s=>Math.Max(Math.Abs(s.M0),Math.Abs(s.Moment(s.Length)))),b.MaxMoment)*p.GammaQ+1);
        Text(dc,"Mancorrente: momento, tutte le campate caricate",start,8,12);Line(dc,start,axis,end,axis);
        double offset=0;
        foreach(var s in b.Uniform.Spans)
        {
            double xs=start+(end-start)*offset/total;Line(dc,xs,axis-8,xs,axis+8);
            for(int j=1;j<=60;j++)
            {
                double a=s.Length*(j-1)/60,bb=s.Length*j/60;
                Line(dc,start+(end-start)*(offset+a)/total,axis+s.Moment(a)*p.GammaQ*scale,
                    start+(end-start)*(offset+bb)/total,axis+s.Moment(bb)*p.GammaQ*scale,Teal,2);
            }
            offset+=s.Length;
        }
        Line(dc,end,axis-8,end,axis+8);Text(dc,$"Inviluppo |MEd|max = {b.MaxMoment*p.GammaQ/1e6:0.###} kNm",start,h-30,12);
    }
}

/// <summary>Sezione quotata con assi coerenti con il motore. Per proprietà manuali il simbolo è dichiaratamente schematico.</summary>
public sealed class ParapetSectionDrawing : FrameworkElement
{
    public static readonly DependencyProperty SectionProperty=DependencyProperty.Register(nameof(Section),typeof(SectionInput),typeof(ParapetSectionDrawing),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender));
    public SectionInput? Section {get=>(SectionInput?)GetValue(SectionProperty);set=>SetValue(SectionProperty,value);}
    protected override void OnRender(DrawingContext dc) { base.OnRender(dc);Draw(new WpfParapetCanvas(dc),RenderSize); }
    /// <summary>Disegno immediato condiviso con la stampa: non dipende dal ciclo di layout di una finestra.</summary>
    public void Draw(ParapetCanvas dc,Size size)
    {
        dc.DrawRectangle(Brushes.White,null,new Rect(size));var s=Section;if(s is null)return;
        double b=s.Family=="SHS"?s.H:s.B,h=s.H,t=s.T,tf=t;
        if(s.Family=="H")
        {
            var p=ProfileCatalog.All.FirstOrDefault(p=>p.Id==s.ProfileId);if(p is null)return;b=p.B;h=p.H;t=p.Tw;tf=p.Tf;
        }
        if(b<=0||h<=0||t<=0||!double.IsFinite(b+h+t))return;
        double scale=Math.Min((size.Width-75)/b,(size.Height-65)/h);if(scale<=0)return;
        double ww=b*scale,hh=h*scale,cx=size.Width/2,cy=size.Height/2,x=cx-ww/2,y=cy-hh/2;
        var pen=new Pen(ParapetDrawing.Ink,1.5);var fill=new SolidColorBrush(Color.FromRgb(217,229,231));
        if(s.Family=="H")
        {
            dc.DrawRectangle(fill,pen,new Rect(x,y,ww,tf*scale));dc.DrawRectangle(fill,pen,new Rect(x,y+hh-tf*scale,ww,tf*scale));
            dc.DrawRectangle(fill,pen,new Rect(cx-t*scale/2,y+tf*scale,t*scale,Math.Max(0,hh-2*tf*scale)));
        }
        else
        {
            double r=Math.Clamp(s.Radius*scale,0,Math.Min(ww,hh)/2);
            dc.DrawRoundedRectangle(fill,pen,new Rect(x,y,ww,hh),r,r);
            if(s.Family!="CUSTOM"&&ww>2*t*scale&&hh>2*t*scale)
                dc.DrawRoundedRectangle(Brushes.White,pen,new Rect(x+t*scale,y+t*scale,ww-2*t*scale,hh-2*t*scale),Math.Max(0,r-t*scale),Math.Max(0,r-t*scale));
        }
        ParapetDrawing.Line(dc,cx,cy,cx+ww/2+17,cy);ParapetDrawing.Text(dc,"y",cx+ww/2+19,cy-10,11);
        ParapetDrawing.Line(dc,cx,cy,cx,cy-hh/2-17);ParapetDrawing.Text(dc,"z",cx+5,cy-hh/2-25,11);
        ParapetDrawing.Text(dc,s.Family=="CUSTOM"?"Proprietà manuali":$"b={b:0.##}  h={h:0.##} mm",8,size.Height-20,11);
        ParapetDrawing.Text(dc,$"Flessione attorno a {s.Axis}",8,4,11,ParapetDrawing.Teal);
    }
}
