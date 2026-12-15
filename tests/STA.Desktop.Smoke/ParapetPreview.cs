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
            // Stesso acciaio e ingombro, pareti di spessore diverso: confronto senza simulare la UI.
            double width=window.Width;
            window.Width=1450;
            var editor=Find<ParapetSectionView>(window)!;
            var details=(FrameworkElement)editor.FindName("SectionDetails");
            var rhs=project with{Fy=275,SteelGrade="S275",Post=new(){Family="RHS",B=80,H=100,T=2.5}};
            vm.Load(rhs);window.UpdateLayout();
            Check(vm.Result?.PostSection.Analysis.Method==BendingMethod.Plastic,"Modulo plastico non applicato");
            Check(vm.Post.Analysis?.ModulusRatio=="1,182"&&vm.Post.Analysis.MomentRatio=="1,182","Rapporti di classe 1");
            Capture(details,"montante-plastico");
            Capture((FrameworkElement)editor.FindName("ResistancePanel"),"rapporti-classe1");
            vm.Post.Field("t").Text="2";window.UpdateLayout();
            Check(vm.Post.UsePlastic&&vm.Result?.PostSection.Analysis is {Class:3,Method:BendingMethod.Elastic},"Mancato passaggio a Wel");
            Capture(details,"montante-elastico");
            // Il caso di classe 3 conserva Wpl/Wel ma non attribuisce una resistenza plastica al profilo.
            Check(vm.Post.Analysis?.ModulusRatio=="1,175"&&vm.Post.Analysis.MomentRatio=="—","Rapporti di classe 3");
            var resistance=(FrameworkElement)editor.FindName("ResistancePanel");
            Capture(resistance,"rapporti-classe3");
            var design=(FrameworkElement)editor.FindName("DesignPanel");
            vm.Post.DesignCommand.Execute(null);window.UpdateLayout();
            design.BringIntoView();window.UpdateLayout();
            // La griglia deve leggere l'analisi di ogni candidato, anche con una sezione attiva di classe 3.
            var rows=vm.Post.Proposals;
            Check(rows.Any(x=>x.Proposal.Properties.Analysis.Class==3&&x.Allowed=="Solo elastico"&&x.Adopted=="Elastico")&&
                rows.Any(x=>x.Proposal.Properties.Analysis.Class is 1 or 2&&x.Allowed=="Elastico e plastico"&&x.Adopted=="Plastico"),
                "Moduli delle alternative non coerenti con le rispettive classi");
            // Le matrici sono quelle del controllo interattivo. Si inquadra una zona con C.S. sia sotto sia sopra 1.
            var catalog=vm.Post.Catalog!;
            var panel=(FrameworkElement)editor.FindName("CatalogPanel");
            var grid=(ParapetCatalogGrid)editor.FindName("SupplyGrid");
            void ShowCatalog(string family,double major,double minor,int count)
            {
                window.UpdateLayout();
                var matrix=catalog.Matrix!;
                Check(catalog.Family==family&&matrix.Rows.Length==count,"righe di catalogo "+family);
                var rows=matrix.Rows;
                var cell=rows.SelectMany(r=>r.Cells).First(c=>c?.Profile is {Thickness:4} p&&p.Major==major&&p.Minor==minor)!;
                int index=Array.FindIndex(rows,r=>r.Cells.Contains(cell));
                cell.Select.Execute(null);
                panel.BringIntoView();window.UpdateLayout();
                // Completare prima lo scorrimento iniziale automatico della nuova famiglia.
                window.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);
                grid.ScrollIntoView(rows[Math.Min(index+4,rows.Length-1)],grid.Columns[1]);
                window.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);
                window.UpdateLayout();
                Check(grid.ItemContainerGenerator.ContainerFromItem(rows[index]) is DataGridRow,"Sezione selezionata fuori campo "+family);
                Capture(panel,"sagomario-"+family);
                Console.WriteLine(family+" "+catalog.Selection+" "+catalog.Detail);
            }
            // La prova generale usa tutte le colonne. Per il confronto SHS si parte invece dalla vista iniziale.
            Check(catalog.OnlyImmediate&&!catalog.ShowAvailability,"filtri di apertura sagomario");
            catalog.OnlyImmediate=false;
            ShowCatalog("RHS",100,60,60);
            catalog.ShowShs.Execute(null);ShowCatalog("SHS",80,80,28);
            catalog.OnlyImmediate=true;
            void CaptureShs(string name)
            {
                window.UpdateLayout();
                window.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);
                grid.ScrollIntoView(catalog.Matrix!.Rows[0],grid.Columns[1]);
                window.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);
                window.UpdateLayout();
                Capture(panel,name);
            }
            CaptureShs("shs-verifiche");
            catalog.OnlyImmediate=false;
            catalog.ShowAvailability=true;
            CaptureShs("shs-disponibilita");
            catalog.ShowAvailability=false;
            catalog.ShowChs.Execute(null);ShowCatalog("CHS",88.9,88.9,39);
            Capture(design,"sagomario-e-proposte");
            catalog.OnlyImmediate=true;window.UpdateLayout();
            window.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);
            Check(catalog.Selected?.Profile is {Major:88.9,Thickness:4,Supply:SupplyTime.Immediate},"selezione persa con filtro");
            Capture(panel,"sagomario-immediata");
            catalog.ShowChs.Execute(null);window.UpdateLayout();
            Capture(design,"proposte-moduli");
            vm.Post.UsePlastic=false;
            vm.Post.DesignCommand.Execute(null);window.UpdateLayout();
            Check(vm.Post.Proposals.All(x=>x.Adopted=="Elastico")&&vm.Post.Proposals.Any(x=>x.Allowed=="Elastico e plastico"),
                "La spunta modifica erroneamente i moduli ammessi");
            vm.Post.Catalog!.ShowRhs.Execute(null);window.UpdateLayout();
            Capture(design,"proposte-elastico");
            vm.Post.UsePlastic=true;
            // Con lo stesso profilo l’acciaio S235 consente di riprodurre anche la classe 2.
            vm.SteelGrade="S235";window.UpdateLayout();
            Check(vm.Result?.PostSection.Analysis is {Class:2,Method:BendingMethod.Plastic},"Mancato aggiornamento con fy");
            Capture(details,"montante-classe2");
            window.Width=width;
            vm.Load(project);window.UpdateLayout();
            Capture(editor,"chs-montante");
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
        // Intercettiamo il dialogo di sistema prima di mostrarlo e lo annulliamo, senza creare file in commessa.
        Directory.CreateDirectory("artifacts/preview");
        string? initial=null;
        var vm=new ParapetViewModel(new FileService(dialog=>{initial=dialog.InitialDirectory;return false;}));
        var window=new ParapetWindow{DataContext=vm,WindowStartupLocation=WindowStartupLocation.Manual,Left=-16000,Top=-16000};
        try
        {
            window.Show();vm.Job.Text="C26048";
            // Il comando parte dal dispatcher come un vero clic, anche senza Application.Run nel collaudo.
            void RunCommand(Func<Task> action)
            {
                Task task=Task.CompletedTask;
                window.Dispatcher.Invoke(()=>task=action());
                if(!task.IsCompleted)
                {
                    var dispatcher=window.Dispatcher;var frame=new System.Windows.Threading.DispatcherFrame();
                    _=task.ContinueWith(_=>dispatcher.BeginInvoke(new Action(()=>frame.Continue=false)));
                    System.Windows.Threading.Dispatcher.PushFrame(frame);
                }
                task.GetAwaiter().GetResult();
            }
            RunCommand(vm.ImportJobAsync);
            Check(vm.ImportStatus=="Commessa C26048 importata.",vm.ImportStatus);
            window.UpdateLayout();Capture((FrameworkElement)window.FindName("FrontMatterPanel"),"tageco-importato");
            RunCommand(vm.SaveAsync);
            Check(initial!=null&&Path.GetFileName(initial)=="00_LAVORO"&&Directory.GetParent(initial)?.Name.StartsWith("C26048")==true,
                "Destinazione di Salva inattesa: "+initial);
            Console.WriteLine("PASS importazione reale e dialogo Salva annullato in "+initial);
            initial=null;
            vm.Load(ParapetFiles.Read(ParapetFiles.Write(vm.Build())));
            RunCommand(vm.SaveAsync);
            Check(initial!=null&&Path.GetFileName(initial)=="00_LAVORO"&&Directory.GetParent(initial)?.Name.StartsWith("C26048")==true,
                "Cartella persa alla riapertura: "+initial);
            Console.WriteLine("PASS destinazione dopo riapertura JSON");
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
        // Questo RHS supera la verifica plastica, ma non quella elastica originaria.
        Check(vm.Post.UsePlastic&&vm.Post.Checks[0].Ratio<1,"Riserva plastica non considerata");
        vm.Post.UsePlastic=false;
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
