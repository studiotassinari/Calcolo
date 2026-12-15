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
    public static readonly DependencyProperty CriticalPostProperty=DependencyProperty.Register(nameof(CriticalPost),typeof(bool),typeof(ParapetDrawing),new FrameworkPropertyMetadata(false,FrameworkPropertyMetadataOptions.AffectsRender));
    // L'ingombro resta nel programma; il servizio di stampa disattiva solo questa quota.
    public static readonly DependencyProperty ShowOverallDimensionProperty=DependencyProperty.Register(nameof(ShowOverallDimension),typeof(bool),typeof(ParapetDrawing),new FrameworkPropertyMetadata(true,FrameworkPropertyMetadataOptions.AffectsRender));
    public bool ShowOverallDimension {get=>(bool)GetValue(ShowOverallDimensionProperty);set=>SetValue(ShowOverallDimensionProperty,value);}
    public bool CriticalPost {get=>(bool)GetValue(CriticalPostProperty);set=>SetValue(CriticalPostProperty,value);}
    public ParapetProject? Project {get=>(ParapetProject?)GetValue(ProjectProperty);set=>SetValue(ProjectProperty,value);}
    public ParapetResult? Result {get=>(ParapetResult?)GetValue(ResultProperty);set=>SetValue(ResultProperty,value);}
    public bool Diagram {get=>(bool)GetValue(DiagramProperty);set=>SetValue(DiagramProperty,value);}
    internal static readonly Brush Ink=new SolidColorBrush(Color.FromRgb(25,40,69)),Teal=new SolidColorBrush(Color.FromRgb(19,95,110));
    internal static void Text(ParapetCanvas dc,string text,double x,double y,double size=13,Brush? brush=null)=>
        dc.Text(text,x,y,size,brush??Ink);
    internal static void Line(ParapetCanvas dc,double x1,double y1,double x2,double y2,Brush? brush=null,double thickness=1.5)=>
        dc.DrawLine(new Pen(brush??Ink,thickness),new Point(x1,y1),new Point(x2,y2));
    internal static void Arrow(ParapetCanvas dc,double x,double y,double xx,double yy,Brush? color=null)
    {
        color??=Teal;Line(dc,x,y,xx,yy,color,2);double a=Math.Atan2(yy-y,xx-x);
        Line(dc,xx,yy,xx-7*Math.Cos(a-.45),yy-7*Math.Sin(a-.45),color,2);Line(dc,xx,yy,xx-7*Math.Cos(a+.45),yy-7*Math.Sin(a+.45),color,2);
    }
    protected override void OnRender(DrawingContext dc) { base.OnRender(dc);Draw(new WpfParapetCanvas(dc),RenderSize); }
    /// <summary>Disegno immediato condiviso con la stampa: non dipende dal ciclo di layout di una finestra.</summary>
    public void Draw(ParapetCanvas dc,Size size)
    {
        dc.DrawRectangle(Brushes.White,null,new Rect(size));
        var p=Project;if(p is null||size.Width<100||size.Height<100)return;
        if(CriticalPost){DrawCriticalPost(dc,p,size);return;}
        if(Diagram){DrawDiagram(dc,p,size);return;}
        double width=size.Width,y=160,bottom=size.Height-(p.HandrailEnabled?(ShowOverallDimension?112:70):40),left=85,right=width-35;
        Text(dc,$"Carico lineare distribuito Hk = {p.Hk:0.###} kN/m",12,8,14,Teal);
        Text(dc,"Vista in pianta: spinta orizzontale normale al parapetto",12,30,10);
        var orange=new SolidColorBrush(Color.FromRgb(218,128,24));
        // Pettine di frecce uniforme e linea superiore: il carico agisce lungo l'intero bordo, non in punti isolati.
        double loadTop=53,loadBottom=88;Line(dc,left,loadTop,right,loadTop,orange,2);
        int arrows=Math.Max(8,(int)((right-left)/22));
        for(int i=0;i<=arrows;i++){double x=left+(right-left)*i/arrows;Arrow(dc,x,loadTop,x,loadBottom,orange);}
        Line(dc,left,loadBottom+4,right,loadBottom+4,Ink,4);
        Text(dc,p.HandrailEnabled?$"Prospetto: {p.Spans.Length+1} appoggi, {p.Spans.Length} campate":"Prospetto: montante e fascia tributaria",12,119,12);
        if(!p.HandrailEnabled)
        {
            double x=(left+right)/2;Line(dc,x,y,x,bottom,Teal,5);Base(dc,x,bottom);
            Text(dc,$"i = {p.Spacing:0.###} m",x+15,y+20,11);
            Text(dc,$"h = {p.Height:0.###} m",5,(y+bottom)/2,11);
            Text(dc,"Fk = Hk · i",x+15,y+45,11);return;
        }
        double total=ParapetDimensions.SpanSum(p);if(total<=0||p.Spans.Any(v=>v<=0))return;
        int critical=Result is null?-1:Array.IndexOf(Result.Posts,Result.Posts.MaxBy(c=>c.MEd)!);
        // Le luci sono fra assi; la larghezza b dei montanti determina gli estremi esterni.
        double? postWidth=ParapetDimensions.PostWidth(p.Post);
        double postPixels=postWidth is double b?(right-left)*b/1000/total:3;
        Line(dc,left,y,right,y,Ink,4);double sum=0;
        for(int i=0;i<=p.Spans.Length;i++)
        {
            double x=left+(right-left)*sum/total;var color=i==critical?Teal:Ink;
            Line(dc,x,y,x,bottom,color,Math.Max(3,postPixels));Base(dc,x,bottom);
            Text(dc,$"A{i+1}",x-8,bottom+12,10,color);
            Line(dc,x,loadBottom+7,x,loadBottom+15,Ink,2);
            if(i<p.Spans.Length)
            {
                double next=x+(right-left)*p.Spans[i]/total;
                if(p.Spans.Length<=6)Text(dc,$"{ParapetDimensions.SpanLabel(i+1)}={p.Spans[i]:0.##} m",(x+next)/2-24,y+18,10);
                sum+=p.Spans[i];
            }
        }
        Line(dc,left-22,y,left-22,bottom);Line(dc,left-27,y,left-17,y);Line(dc,left-27,bottom,left-17,bottom);
        Text(dc,$"h={p.Height:0.##} m",5,(y+bottom)/2,10);
        var culture=CultureInfo.GetCultureInfo("it-IT");
        Dimension(dc,left,right,bottom+45,$"Somma campate = {total.ToString("0.000",culture)} m",bottom+28);
        if(!ShowOverallDimension)return;
        if(ParapetDimensions.OverallLength(p) is double overall)
        {
            double half=postPixels/2;
            Dimension(dc,left-half,right+half,bottom+81,$"Ingombro totale = {overall.ToString("0.000",culture)} m",bottom+68);
            Text(dc,$"{(postWidth!.Value/2).ToString("0.##",culture)} mm + {total.ToString("0.000",culture)} m + {(postWidth.Value/2).ToString("0.##",culture)} mm",(left+right)/2-80,bottom+95,10);
        }
        else Text(dc,"Ingombro totale: larghezza del montante da definire",left,bottom+72,11);
    }
    /// <summary>Quota orizzontale fra i punti indicati; il testo rimane centrato e le tacche indicano gli estremi.</summary>
    private static void Dimension(ParapetCanvas dc,double left,double right,double y,string label,double extensionTop)
    {
        Line(dc,left,extensionTop,left,y+5);Line(dc,right,extensionTop,right,y+5);Line(dc,left,y,right,y);
        foreach(double x in new[]{left,right})Line(dc,x-4,y+4,x+4,y-4);
        // Stima conservativa dell'ingombro per le etichette tecniche in Arial 11.
        Text(dc,label,(left+right)/2-label.Length*2.7,y-17,11);
    }

    /// <summary>Mensola critica: il carico puntuale è la reazione inviluppata del mancorrente, in kN, non Hk in kN/m.</summary>
    private void DrawCriticalPost(ParapetCanvas dc,ParapetProject p,Size size)
    {
        if(Result is null){Text(dc,"Completare i dati per vedere il montante critico.",12,20,11);return;}
        var post=Result.Posts.MaxBy(c=>c.MEd)!;int index=Array.IndexOf(Result.Posts,post)+1;
        Text(dc,$"Montante più sollecitato · A{index}",12,8,14,Teal);
        Text(dc,$"Fk = {post.VEd/p.GammaQ:0.###} kN   |   FEd = {post.VEd:0.###} kN",12,33,12);
        double w=size.Width,top=95,bottom=size.Height-65,x=Math.Max(85,w*.24),axis=w*.62;
        // Un'unica scala include domanda e resistenza: MRd non viene mai collocato fuori dal riquadro.
        double scale=(w-22-axis)/Math.Max(Math.Max(post.MEd,post.MRd),1e-9);
        double end=axis+post.MEd*scale,capacity=axis+post.MRd*scale;
        var yellow=new SolidColorBrush(Color.FromRgb(230,189,0));
        Line(dc,x,top,x,bottom,Ink,8);Base(dc,x,bottom);Arrow(dc,x+5,top,x+60,top);
        Text(dc,$"FEd={post.VEd:0.###} kN",x+8,top-20,10,Teal);
        Line(dc,x-30,top,x-30,bottom);Line(dc,x-35,top,x-25,top);Line(dc,x-35,bottom,x-25,bottom);
        Text(dc,$"h={p.Height:0.##} m",8,(top+bottom)/2,11);
        Text(dc,"M [kNm]",axis-7,top-18,12);Text(dc,"0",axis-12,top,11);
        // Se manca il modulo efficace, una linea a zero suggerirebbe una resistenza calcolata.
        if(post.HasBendingResistance) Line(dc,w-184,63,w-175,63,yellow,3);
        dc.BoldText(post.HasBendingResistance ? $"MRd = {post.MRd:0.###} kNm" : "MRd da determinare",w-170,55,12,Ink);
        // Il momento della mensola è lineare: nullo in testa e massimo all'incastro.
        Line(dc,axis,top,axis,bottom);Line(dc,axis,top,end,bottom,Teal,2);Line(dc,axis,bottom,end,bottom,Teal,2);
        for(int i=1;i<=9;i++){double ratio=i/10d;Line(dc,axis,top+(bottom-top)*ratio,axis+(end-axis)*ratio,top+(bottom-top)*ratio,new SolidColorBrush(Color.FromRgb(169,203,207)),1);}
        // La verticale gialla rappresenta il momento resistente della sezione, in kNm.
        if(post.HasBendingResistance) Line(dc,capacity,top-5,capacity,bottom+12,yellow,3);
        Text(dc,$"{post.MEd:0.###}",axis,bottom+10,13,Teal);
        Text(dc,$"MEd,max = {post.MEd:0.###} kNm",12,size.Height-24,12);
    }
    private static void Base(ParapetCanvas dc,double x,double y)
    {Line(dc,x-13,y,x+13,y,Ink,2);for(int i=-12;i<=12;i+=6)Line(dc,x+i,y,x+i-5,y+7);}
    private void DrawDiagram(ParapetCanvas dc,ParapetProject p,Size size)
    {
        if(Result is null){Text(dc,"Completare i dati per visualizzare i diagrammi.",15,20);return;}
        double w=size.Width,h=size.Height;
        DrawCriticalPost(dc,p,new Size(Result.Beam is null?w:Math.Max(350,w*.46),h));
        if(Result.Beam is not { } b)return;
        double start=Math.Max(390,w*.52),end=w-30,total=p.Spans.Sum()*1000,axis=(h+25)/2,scale=(h-125)/2/(Math.Max(b.Uniform.Spans.Max(s=>Math.Max(Math.Abs(s.M0),Math.Abs(s.Moment(s.Length)))),b.MaxMoment)*p.GammaQ+1);
        Text(dc,"Mancorrente · MEd [kNm]",start,8,12);Text(dc,"Tutte le campate caricate",start,28,11);Line(dc,start,axis,end,axis);
        double offset=0;var labels=new List<(double X,double M)>();
        foreach(var s in b.Uniform.Spans)
        {
            double xs=start+(end-start)*offset/total;Line(dc,xs,axis-8,xs,axis+8);
            labels.Add((offset,s.M0));
            // Estremo analitico della parabola: il valore stampato non deriva dal campionamento grafico.
            if(s.Q!=0){double xm=s.V0/s.Q;if(xm>0&&xm<s.Length)labels.Add((offset+xm,s.Moment(xm)));}
            for(int j=1;j<=60;j++)
            {
                double a=s.Length*(j-1)/60,bb=s.Length*j/60;
                Line(dc,start+(end-start)*(offset+a)/total,axis+s.Moment(a)*p.GammaQ*scale,
                    start+(end-start)*(offset+bb)/total,axis+s.Moment(bb)*p.GammaQ*scale,Teal,2);
            }
            offset+=s.Length;
        }
        labels.Add((total,b.Uniform.Spans[^1].Moment(b.Uniform.Spans[^1].Length)));
        IEnumerable<(double X,double M)> selected=labels;
        if(p.Spans.Length>6)
        {
            selected=new[]{labels.First(),labels.MinBy(l=>l.M),labels.MaxBy(l=>l.M),labels.Last()}.Distinct();
            Text(dc,"Etichette: estremi globali",start,46,10);
        }
        foreach(var point in selected)
        {
            double moment=point.M*p.GammaQ/1e6;if(Math.Abs(moment)<1e-8)moment=0;
            double xx=start+(end-start)*point.X/total,yy=axis+point.M*p.GammaQ*scale;
            Text(dc,$"{moment:0.###}",Math.Clamp(xx-14,start-8,end-30),yy+(moment<0?-20:8),11,Teal);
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
        if(s.Family=="CHS")b=h=s.Diameter;
        if(s.Family=="H")
        {
            var p=ProfileCatalog.All.FirstOrDefault(p=>p.Id==s.ProfileId);if(p is null)return;b=p.B;h=p.H;t=p.Tw;tf=p.Tf;
        }
        if(b<=0||h<=0||t<=0||!double.IsFinite(b+h+t))return;
        // Il margine destro ospita il richiamo dello spessore, vicino al profilo e completo di unità.
        double scale=Math.Min((size.Width-150)/b,(size.Height-110)/h);if(scale<=0)return;
        double ww=b*scale,hh=h*scale,cx=(size.Width-36)/2,cy=(size.Height-30)/2,x=cx-ww/2,y=cy-hh/2;
        var pen=new Pen(ParapetDrawing.Ink,1.5);var fill=new SolidColorBrush(Color.FromRgb(217,229,231));
        if(s.Family=="H")
        {
            dc.DrawRectangle(fill,pen,new Rect(x,y,ww,tf*scale));dc.DrawRectangle(fill,pen,new Rect(x,y+hh-tf*scale,ww,tf*scale));
            dc.DrawRectangle(fill,pen,new Rect(cx-t*scale/2,y+tf*scale,t*scale,Math.Max(0,hh-2*tf*scale)));
        }
        else if(s.Family=="FLAT")dc.DrawRectangle(fill,pen,new Rect(x,y,ww,hh));
        else
        {
            double nominalRadius=s.Family=="CHS"?s.Diameter/2:s.Family is "SHS" or "RHS"?ParapetSections.CornerRadius(s.T):0;
            double r=Math.Clamp(nominalRadius*scale,0,Math.Min(ww,hh)/2);
            dc.DrawRoundedRectangle(fill,pen,new Rect(x,y,ww,hh),r,r);
            if(s.Family!="CUSTOM"&&ww>2*t*scale&&hh>2*t*scale)
                dc.DrawRoundedRectangle(Brushes.White,pen,new Rect(x+t*scale,y+t*scale,ww-2*t*scale,hh-2*t*scale),Math.Max(0,r-t*scale),Math.Max(0,r-t*scale));
        }
        ParapetDrawing.Line(dc,cx,cy,cx+ww/2+17,cy);ParapetDrawing.Text(dc,"y",cx+ww/2+19,cy-10,11);
        ParapetDrawing.Line(dc,cx,cy,cx,cy-hh/2-17);ParapetDrawing.Text(dc,"z",cx+5,cy-hh/2-25,11);
        if(s.Family!="CUSTOM")
        {
            // Quote esterne in mm: linee di estensione, linea di quota e tacche a 45 gradi.
            double dimensionY=y+hh+20,dimensionX=x-20;
            ParapetDrawing.Line(dc,x,y+hh,x,dimensionY+5);ParapetDrawing.Line(dc,x+ww,y+hh,x+ww,dimensionY+5);
            ParapetDrawing.Line(dc,x,dimensionY,x+ww,dimensionY);
            foreach(double xx in new[]{x,x+ww})ParapetDrawing.Line(dc,xx-3,dimensionY+3,xx+3,dimensionY-3);
            ParapetDrawing.Text(dc,s.Family=="CHS"?$"D={b:0.##} mm":$"b={b:0.##} mm",cx-25,dimensionY+4,10);
            if(s.Family!="CHS")
            {
            ParapetDrawing.Line(dc,dimensionX-5,y,x,y);ParapetDrawing.Line(dc,dimensionX-5,y+hh,x,y+hh);
            ParapetDrawing.Line(dc,dimensionX,y,dimensionX,y+hh);
            foreach(double yy in new[]{y,y+hh})ParapetDrawing.Line(dc,dimensionX-3,yy+3,dimensionX+3,yy-3);
            ParapetDrawing.Text(dc,$"h={h:0.##}",Math.Max(2,dimensionX-38),cy-7,10);
            }
            string thickness=s.Family=="CHS"?$"d={s.Diameter-2*t:0.##} mm; t={t:0.##} mm":s.Family=="H"?$"tw={t:0.##} mm; tf={tf:0.##} mm":s.Family=="FLAT"?"Quote in mm":$"t={t:0.##} mm; r={ParapetSections.CornerRadius(t):0.##} mm automatico";
            ParapetDrawing.Text(dc,thickness,8,size.Height-16,10);
            if(s.Family is "SHS" or "RHS" or "CHS")
            {
                double px=x+ww-t*scale/2,py=cy+hh*.2;
                // Sul tubo circolare il richiamo raggiunge la parete lungo un raggio inclinato.
                if(s.Family=="CHS"){double radial=ww/2-t*scale/2;px=cx+radial*Math.Cos(Math.PI/6);py=cy+radial*Math.Sin(Math.PI/6);}
                // Il richiamo segue il bordo della sezione, senza allungarsi con la finestra.
                double labelX=x+ww+12;
                ParapetDrawing.Line(dc,px,py,labelX+50,py+18,ParapetDrawing.Teal,1);
                ParapetDrawing.Text(dc,$"t = {t:0.##} mm",labelX,py+20,10,ParapetDrawing.Teal);
            }
        }
        else ParapetDrawing.Text(dc,"Schema indicativo: proprietà manuali",8,size.Height-16,10);
        ParapetDrawing.Text(dc,$"Flessione attorno a {s.Axis}",8,4,11,ParapetDrawing.Teal);
    }
}
