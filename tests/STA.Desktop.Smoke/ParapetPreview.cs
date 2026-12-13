using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using STA.Calcolo.Desktop.Controls;
using STA.Calcolo.Desktop.Services;
using STA.Calcolo.Desktop.ViewModels;
using STA.Calcolo.Desktop.Views;
using STA.Parapetti.Core;

/// <summary>Anteprima riproducibile dei controlli reali, con le quattro luci da 1 m dell'esempio utente.
/// Il rendering usa i dati calcolati: i valori nei disegni e nei coefficienti non sono dimostrativi fissi.</summary>
internal static class ParapetPreview
{
    private static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    private static T? Find<T>(DependencyObject root) where T:DependencyObject
    {
        if(root is T target)return target;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var found=Find<T>(VisualTreeHelper.GetChild(root,i));if(found is not null)return found;}
        return null;
    }
    private static void Capture(FrameworkElement content,string name)
    {
        content.UpdateLayout();
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth*1.5),(int)Math.Ceiling(content.ActualHeight*1.5),144,144,PixelFormats.Pbgra32);
        var drawing=new DrawingVisual();using(var dc=drawing.RenderOpen()){var bounds=new Rect(0,0,content.ActualWidth,content.ActualHeight);dc.DrawRectangle(Brushes.White,null,bounds);dc.DrawRectangle(new VisualBrush(content),null,bounds);}
        bitmap.Render(drawing);using var file=File.Create("artifacts/preview/"+name+".png");
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));encoder.Save(file);
    }
    /// <summary>Anteprima CHS e pesi, ricavata dagli stessi controlli e calcoli della finestra.</summary>
    public static void RunChs()
    {
        Directory.CreateDirectory("artifacts/preview");
        var project=new ParapetProject{Height=1.15,Spans=[1,1,1,1],Fy=355,SteelGrade="S355",
            Post=new(){Family="CHS",Diameter=88.9,T=4},Handrail=new(){Family="CHS",Diameter=48.3,T=3.2}};
        var vm=new ParapetViewModel(new MemoryFileService());vm.Load(project);
        var window=new ParapetWindow{DataContext=vm,WindowStartupLocation=WindowStartupLocation.Manual,Left=-16000,Top=-16000};
        try
        {
            window.Show();window.UpdateLayout();
            Capture(Find<ParapetSectionView>(window)!,"chs-montante");
            Capture((FrameworkElement)window.FindName("FrontMatterPanel"),"tageco-importazione");
            File.WriteAllBytes("artifacts/preview/schema-relazione.png",ParapetReportService.Render(new ParapetDrawing{Project=project,Result=vm.Result,ShowOverallDimension=false},900,390));
            File.WriteAllBytes("artifacts/preview/chs-sezione.png",ParapetReportService.Render(new ParapetSectionDrawing{Section=project.Post},520,330));
            ((TabControl)window.FindName("MainTabs")).SelectedIndex=1;window.UpdateLayout();
            Capture((FrameworkElement)window.FindName("WeightPanel"),"chs-pesi");
            File.WriteAllBytes("artifacts/preview/chs-relazione.docx",new ParapetReportService().Word(project,vm.Result!));
            Console.WriteLine("PASS anteprima CHS e stima pesi: "+string.Join("; ",vm.WeightRows.Select(v=>v.Label+" = "+v.Value)));
        }
        finally{window.Close();}
    }
    /// <summary>Prova esplicita di rete, esclusa dai test ordinari: usa il servizio reale e mostra solo il frontespizio.</summary>
    public static void RunTaGeco()
    {
        var vm=new ParapetViewModel(new MemoryFileService());
        var window=new ParapetWindow{DataContext=vm,WindowStartupLocation=WindowStartupLocation.Manual,Left=-16000,Top=-16000};
        try
        {
            window.Show();vm.Job.Text="C26048";
            // Il comando parte dal dispatcher come un vero clic, anche senza Application.Run nel collaudo.
            Task task=Task.CompletedTask;
            window.Dispatcher.Invoke(()=>task=vm.ImportJobAsync());
            if(!task.IsCompleted)
            {
                var dispatcher=window.Dispatcher;var frame=new System.Windows.Threading.DispatcherFrame();
                _=task.ContinueWith(_=>dispatcher.BeginInvoke(new Action(()=>frame.Continue=false)));
                System.Windows.Threading.Dispatcher.PushFrame(frame);
            }
            task.GetAwaiter().GetResult();
            Check(vm.ImportStatus=="Commessa C26048 importata.",vm.ImportStatus);
            window.UpdateLayout();Capture((FrameworkElement)window.FindName("FrontMatterPanel"),"tageco-importato");
            Console.WriteLine("PASS importazione reale: "+vm.Job.Text+"; "+vm.ProjectName.Text+"; "+vm.Client.Text);
        }
        finally{window.Close();}
    }
    public static void Run()
    {
        Directory.CreateDirectory("artifacts/preview");
        var project=new ParapetProject{Height=1.15,Spans=[1,1,1,1],Post=new(){Family="RHS",B=40,H=80,T=5,Axis="y"}};
        var vm=new ParapetViewModel(new MemoryFileService());vm.Load(project);
        Check(Math.Abs(ParapetDimensions.OverallLength(project)!.Value-4.04)<1e-10,"Ingombro totale errato");
        Check(ParapetDimensions.PostWidth(project.Post with{Family="CUSTOM"}) is null,"Larghezza manuale inventata");
        Check(vm.Post.Checks.Count==2&&vm.Post.Checks[0].Ratio>1&&vm.Post.Checks[0].SafetyBackground=="#F8DAD7","C.S. flessione non coerente con esito negativo");
        Check(vm.Post.Checks[1].Ratio<1&&vm.Post.Checks[1].SafetyBackground=="#DCF1DF","C.S. taglio non coerente");
        vm.Hk.Text="";Check(vm.Post.Checks.Count==0&&vm.Handrail.Checks.Count==0,"Coefficienti obsoleti con dati incompleti");vm.Hk.Text="3";
        vm.CheckDeflection=true;Check(vm.Post.Checks.Count==3,"SLE attiva non mostrata");vm.CheckDeflection=false;
        Check(vm.Post.Checks.Count==2,"SLE disattivata ancora mostrata");
        vm.HandrailEnabled=false;Check(vm.Handrail.Checks.Count==0,"Verifiche mancorrente spento");vm.HandrailEnabled=true;
        vm.Hk.Text="0,2";Check(vm.Handrail.Checks[0].Ratio<1&&vm.Handrail.Checks[0].SafetyBackground=="#F8DAD7","Mancato ritegno mostrato come soddisfatto");vm.Hk.Text="3";
        var window=new ParapetWindow{DataContext=vm,WindowStartupLocation=WindowStartupLocation.Manual,Left=-16000,Top=-16000};
        try
        {
            window.Show();window.UpdateLayout();
            Console.WriteLine($"Finestra effettiva: {window.ActualWidth} x {window.ActualHeight}; area lavoro: {SystemParameters.WorkArea}");
            Capture((FrameworkElement)window.Content,"finestra");
            Capture((FrameworkElement)((FrameworkElement)window.FindName("SchemeDrawing")).Parent is Border border?(FrameworkElement)border.Parent:throw new Exception("Contenitore schema"),"schema-e-momento");
            var editor=Find<ParapetSectionView>(window)!;Capture(editor,"verifiche-montante");Capture((FrameworkElement)editor.FindName("VerificationPanel"),"coefficienti-sicurezza");
            var critical=new ParapetDrawing{Project=vm.Build(),Result=vm.Result,CriticalPost=true};
            File.WriteAllBytes("artifacts/preview/momento-resistente.png",ParapetReportService.Render(critical,560,390));
            File.WriteAllBytes("artifacts/preview/relazione.docx",new ParapetReportService().Word(vm.Build(),vm.Result!));
            // Le schermate mostrano i controlli reali nei due modi del materiale e la tabella completa.
            ((TabControl)window.FindName("MainTabs")).SelectedIndex=1;window.UpdateLayout();
            Capture((FrameworkElement)window.FindName("ResultsGrid"),"risultati-separatori");
            vm.SteelGrade="S355";window.UpdateLayout();Capture((FrameworkElement)window.FindName("SteelPanel"),"acciaio-S355");
            vm.SteelGrade="Personalizzato";vm.Fy.Text="315,5";window.UpdateLayout();Capture((FrameworkElement)window.FindName("SteelPanel"),"acciaio-personalizzato");
            vm.SteelGrade="S275";window.UpdateLayout();
            // La medesima sezione resta leggibile anche con resistenza maggiore della domanda.
            vm.Hk.Text="1";critical.Project=vm.Build();critical.Result=vm.Result;
            File.WriteAllBytes("artifacts/preview/momento-resistente-verificato.png",ParapetReportService.Render(critical,560,390));
            Console.WriteLine("PASS anteprima: quote esterne, coefficienti aggiornati, condizioni incomplete e SLE opzionale");
        }
        finally{window.Close();}
    }
}
