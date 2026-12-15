using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using STA.Calcolo.Desktop.Controls;
using STA.Calcolo.Desktop.Services;
using System.Xml.Linq;
using STA.Calcolo.Desktop.ViewModels;
using STA.Calcolo.Desktop.Views;
using STA.Parapetti.Core;

/// <summary>Collaudo del modulo reale: binding, invalidazione, profili indipendenti, supporti, salvataggio e relazione unica.</summary>
internal static class ParapetSmoke
{
    private sealed class BindingErrors:TraceListener
    {
        public List<string> Errors {get;}=[];
        public override void Write(string? message){if(message is not null)Errors.Add(message);}
        public override void WriteLine(string? message){if(message is not null)Errors.Add(message);}
    }
    private static T? Find<T>(DependencyObject root) where T:DependencyObject
    {
        if(root is T target)return target;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var found=Find<T>(VisualTreeHelper.GetChild(root,i));if(found is not null)return found;}
        return null;
    }
    private sealed class RecordedCanvas:ParapetCanvas
    {
        public List<string> Texts {get;}=[];
        public List<(Point A,Point B)> Lines {get;}=[];
        public override void DrawLine(Pen p,Point a,Point b)=>Lines.Add((a,b));
        public override void DrawRectangle(Brush b,Pen? p,Rect r){}
        public override void DrawRoundedRectangle(Brush b,Pen? p,Rect r,double x,double y){}
        public override void Text(string s,double x,double y,double size,Brush b)=>Texts.Add(s);
    }
    private static void Check(bool ok,string message){if(!ok)throw new Exception("Parapetti WPF: "+message);}
    public static void Run(Action<Window,string,double> render)
    {
        TaGecoImportSmoke.Run();
        var trace=new BindingErrors();var source=PresentationTraceSources.DataBindingSource;var old=source.Switch.Level;
        source.Switch.Level=SourceLevels.Error;source.Listeners.Add(trace);
        var files=new MemoryFileService();var vm=new ParapetViewModel(files);var window=new ParapetWindow{DataContext=vm,WindowStartupLocation=WindowStartupLocation.Manual,Left=-16000,Top=-16000};
        try
        {
            Check(vm.Result is not null&&!vm.CheckDeflection,"stato iniziale");
            // CHS su entrambi i componenti: proprietà, campi, stima in tempo reale e salvataggio del diametro.
            vm.Post.Family="CHS";vm.Post.Field("d").Text="88,9";vm.Post.Field("t").Text="4";
            vm.Handrail.Family="CHS";vm.Handrail.Field("d").Text="48,3";vm.Handrail.Field("t").Text="3,2";
            Check(vm.Result is not null&&vm.Post.VisibleFields.Count==2&&vm.Post.Properties[0].Inertia==vm.Post.Properties[1].Inertia,"CHS non aggiornato");
            Check(vm.WeightRows.Count==7&&vm.WeightRows[3].Value.Contains("kg"),"pesi non presenti");
            var weightBefore=vm.WeightRows[3].Value;vm.Post.Field("d").Text="101,6";Check(vm.WeightRows[3].Value!=weightBefore,"peso obsoleto dopo modifica");
            vm.Load(ParapetFiles.Read(ParapetFiles.Write(vm.Build())));Check(vm.Post.Field("d").Number()==101.6&&vm.Handrail.Field("d").Number()==48.3,"diametri persi nel JSON");
            vm.Post.Field("d").Text="";Check(vm.Result is null&&vm.WeightRows.Count==0,"peso obsoleto con dati incompleti");
            vm.Load(new());

            Check(vm.Post.Family=="SHS"&&vm.Post.Field("h").Text=="40"&&vm.Handrail.Family=="FLAT"&&vm.Handrail.Field("b").Text=="40"&&vm.Handrail.Field("h").Text=="10"&&vm.Handrail.Axis=="z","sezioni indipendenti");
            Check(vm.Post.Properties.Count==2&&vm.Handrail.Properties.Count==2,"proprietà geometriche mancanti");
            Check(vm.Handrail.Properties[1].ElasticModulus=="2,667"&&vm.Handrail.Properties[1].Inertia=="5,333","unità cm³/cm⁴ errate");
            // Le scelte dei due componenti sono indipendenti. La classe del piatto riguarda solo la posa dichiarata.
            Check(vm.Post.UsePlastic&&vm.Handrail.UsePlastic,"spunta plastica iniziale");
            vm.Handrail.FlatClass="2";
            Check(vm.Result?.HandrailSection?.Analysis.Method==BendingMethod.Plastic,"piatto con classe dichiarata");
            vm.Handrail.Axis="y";
            Check(vm.Result?.HandrailSection?.Analysis.Class is null,"classe manuale trasferita dopo la rotazione");
            vm.Load(new());
            render(window,"parapetti-impostazioni",1450);
            Check(((CheckBox)window.FindName("DeflectionCheck")).IsChecked==false,"checkbox SLE");
            Check(((TextBlock)window.FindName("JobCodePlaceholder")).FontStyle==FontStyles.Italic&&((TextBlock)window.FindName("JobCodePlaceholder")).Visibility==Visibility.Visible,"esempio codice non in corsivo o non visibile");
            Check(!((Button)window.FindName("ImportJobButton")).IsEnabled,"importazione attiva senza codice");
            vm.Job.Text="C26048";window.UpdateLayout();Check(((Button)window.FindName("ImportJobButton")).IsEnabled&&((TextBlock)window.FindName("JobCodePlaceholder")).Visibility==Visibility.Collapsed,"campo importazione non collegato");
            vm.Job.Text="";
            // I rapporti usano i valori non arrotondati. Non dividere per zero se il taglio annulla entrambe le resistenze.
            vm.Hk.Text="1000";
            Check(vm.Post.Analysis?.MomentRatio=="—"&&vm.Post.Analysis.ModulusRatio!="—","rapporto dei momenti con resistenza nulla");
            vm.Hk.Text="3";
            // Il sagomario è distinto dalla graduatoria. Verificare anche la selezione su un altro componente.
            vm.Post.DesignCommand.Execute(null);window.UpdateLayout();
            var catalog=vm.Post.Catalog!;
            Check(catalog.Family=="SHS"&&catalog.Matrix?.Rows.Length==28,"famiglia corrente non aperta");
            // Le spunte controllano separatamente filtro e colori. I dati strutturali non devono cambiare.
            var editor=Find<ParapetSectionView>(window)!;
            var immediateBox=(CheckBox)editor.FindName("ImmediateOnlyCheck");
            var availabilityBox=(CheckBox)editor.FindName("ShowAvailabilityCheck");
            var supplyLegend=(WrapPanel)editor.FindName("SupplyLegend");
            Check(immediateBox.IsChecked==true&&availabilityBox.IsChecked==false&&supplyLegend.Visibility==Visibility.Collapsed,
                "impostazioni iniziali del sagomario");
            var initialCells=catalog.Matrix!.Rows.SelectMany(row=>row.Cells).OfType<CatalogCellViewModel>().ToArray();
            Check(initialCells.Length==145&&initialCells.All(c=>c.Profile.Supply==SupplyTime.Immediate),"filtro iniziale SHS");
            Check(initialCells.Any(c=>c.Profile.Passed)&&initialCells.Any(c=>c.Profile.Safety!=null&&!c.Profile.Passed)&&
                initialCells.Any(c=>c.Profile.Safety==null),"esiti di prova insufficienti");
            Check(initialCells.All(c=>c.Background==(c.Profile.Safety==null ? CatalogCellViewModel.PendingColor :
                c.Profile.Passed ? CatalogCellViewModel.VerifiedColor : CatalogCellViewModel.FailedColor)),"sfondo per esito");
            var pick=initialCells.First(c=>c.Profile.Passed);
            pick.Select.Execute(null);
            var matrix=catalog.Matrix;
            availabilityBox.IsChecked=true;window.UpdateLayout();
            Check(catalog.ShowAvailability&&catalog.OnlyImmediate&&supplyLegend.Visibility==Visibility.Visible&&
                initialCells.All(c=>c.Background==CatalogCellViewModel.ImmediateColor),"disponibilità con filtro attivo");
            Check(catalog.Matrix==matrix&&catalog.Selected==pick&&catalog.Apply.CanExecute(null),"selezione cambiata con lo sfondo");
            immediateBox.IsChecked=false;window.UpdateLayout();
            var allCells=catalog.Matrix!.Rows.SelectMany(row=>row.Cells).OfType<CatalogCellViewModel>().ToArray();
            Check(allCells.Length==374&&allCells.Select(c=>c.Background).Distinct().Count()==4,"colori commerciali SHS");
            availabilityBox.IsChecked=false;window.UpdateLayout();
            Check(allCells.All(c=>c.Background==(c.Profile.Safety==null ? CatalogCellViewModel.PendingColor :
                c.Profile.Passed ? CatalogCellViewModel.VerifiedColor : CatalogCellViewModel.FailedColor)),"esiti senza filtro commerciale");
            immediateBox.IsChecked=true;window.UpdateLayout();
            catalog.ShowChs.Execute(null);window.UpdateLayout();
            var green=catalog.Matrix!.Rows.SelectMany(row=>row.Cells).OfType<CatalogCellViewModel>().ToArray();
            Check(green.Length==347&&green.All(c=>c.Profile.Supply==SupplyTime.Immediate),"filtro immediata CHS");
            green.First(c=>!c.Profile.Passed).Select.Execute(null);
            Check(!catalog.Apply.CanExecute(null),"profilo non verificato applicabile");
            var good=green.First(c=>c.Profile.Passed);
            good.Select.Execute(null);Check(catalog.Apply.CanExecute(null),"profilo verificato non selezionabile");
            catalog.Apply.Execute(null);
            Check(vm.Post.Family=="CHS"&&vm.Post.Catalog==null&&vm.Handrail.Family=="FLAT","applicazione CHS");
            Check(Math.Abs(vm.Result!.Posts.Min(c=>c.BendingSafetyFactor)-good.Profile.Proposal!.BendingSafetyFactor)<1e-8,"azioni diverse dopo l'applicazione");
            vm.Handrail.DesignCommand.Execute(null);
            var railCatalog=vm.Handrail.Catalog!;
            Check(railCatalog.OnlyImmediate&&!railCatalog.ShowAvailability,"filtri iniziali mancorrente");
            railCatalog.ShowRhs.Execute(null);railCatalog.LongSideOnB=false;
            Check(railCatalog.Matrix!.Dimension=="h × b","rotazione matrice RHS");
            var choice=railCatalog.Matrix.Rows.SelectMany(row=>row.Cells).First(c=>c?.Profile.Passed==true)!;
            choice.Select.Execute(null);
            vm.Hk.Text="2";
            Check(!railCatalog.Apply.CanExecute(null)&&!vm.Handrail.HasCatalog,"profilo commerciale obsoleto applicabile");
            vm.Load(new());window.UpdateLayout();
            // Il selettore vincola fy, ricalcola subito e conserva i materiali personalizzati nei file.
            var grade=(ComboBox)window.FindName("SteelGradeField");
            var fyEditor=Find<TextBox>((DependencyObject)window.FindName("FyField"))!;
            Check(vm.SteelGrade=="S275"&&!fyEditor.IsEnabled,"acciaio iniziale non vincolato");
            double originalResistance=vm.Result!.Posts[0].MRd;
            foreach(var (steel,fy) in new[]{("S235",235d),("S355",355d),("S275",275d)})
            {
                grade.SelectedItem=steel;window.UpdateLayout();
                Check(vm.Build().Fy==fy&&!fyEditor.IsEnabled&&Math.Abs(vm.Result!.Posts[0].MRd/originalResistance-fy/275)<1e-8,"selezione acciaio senza ricalcolo");
            }
            grade.SelectedItem="Personalizzato";window.UpdateLayout();Check(fyEditor.IsEnabled,"fy personalizzato bloccato");
            vm.Fy.Text="315,5";Check(vm.Result is not null&&vm.Build().Fy==315.5,"fy personalizzato non calcolato");
            vm.Fy.Text="";Check(vm.Result is null&&!vm.WordCommand.CanExecute(null),"fy incompleto mantiene risultati");
            vm.Fy.Text="355";vm.Load(ParapetFiles.Read(ParapetFiles.Write(vm.Build())));
            Check(vm.SteelGrade=="Personalizzato"&&vm.Fy.IsEditable&&vm.Fy.Number()==355,"scelta personalizzata persa alla riapertura");
            vm.Load(new(){Fy=265});Check(vm.SteelGrade=="Personalizzato"&&vm.Fy.Number()==265,"fy pregresso modificato");
            vm.Load(new(){Fy=235});Check(vm.SteelGrade=="S235"&&!vm.Fy.IsEditable,"acciaio pregresso non riconosciuto");
            vm.Load(new(){Fy=265,SteelGrade="S275"});Check(vm.SteelGrade=="Personalizzato"&&vm.Fy.Number()==265,"etichetta incoerente cambia fy");
            vm.Load(new());window.UpdateLayout();

            var diagramProject=new ParapetProject{Spans=[1,1,1]};
            var screenCanvas=new RecordedCanvas();new ParapetDrawing{Project=diagramProject}.Draw(screenCanvas,new Size(900,390));
            var reportCanvas=new RecordedCanvas();new ParapetDrawing{Project=diagramProject,ShowOverallDimension=false}.Draw(reportCanvas,new Size(900,390));
            Check(screenCanvas.Texts.Any(t=>t.StartsWith("Ingombro totale"))&&!reportCanvas.Texts.Any(t=>t.Contains("Ingombro")||t.Contains("mm +")),"quote di ingombro della stampa");
            Check(reportCanvas.Texts.Any(t=>t.StartsWith("Somma campate"))&&reportCanvas.Texts.Any(t=>t.StartsWith("L₁="))&&!reportCanvas.Texts.Any(t=>t.StartsWith("L1=")),"etichette delle campate");
            Check(ParapetDimensions.SpanLabel(19)=="L₁₉","indice a due cifre non in pedice");
            vm.SupportCount="3";Check(vm.Spans.Count==2&&vm.Result?.Posts.Length==3&&vm.WordCommand.CanExecute(null),"ricalcolo immediato appoggi");
            Check(vm.EqualSpans&&vm.Spans[0].IsEditable&&!vm.Spans[1].IsEditable,"luci uguali iniziali");
            render(window,"parapetti-luci-uguali",1450);
            vm.Spans[0].Text="1,35";Check(vm.Spans.All(x=>x.Text=="1,35")&&vm.Result is not null,"sincronizzazione luci");
            vm.Spans[0].Text="";Check(vm.Result is null&&!vm.WordCommand.CanExecute(null)&&vm.Spans[1].Text=="","L1 incompleta mantiene risultati");
            vm.Spans[0].Text="1,2";vm.EqualSpans=false;Check(vm.Spans.All(x=>x.IsEditable),"luci indipendenti bloccate");
            vm.Spans[0].Text="1,1";vm.Spans[1].Text="1,4";vm.CalculateCommand.Execute(null);
            Check(vm.Result?.Posts.Length==3,"calcolo tre appoggi: "+vm.Status);
            vm.Handrail.Field("b").Text="50";Check(vm.Post.Field("h").Text=="40","sezioni collegate");
            Check(vm.Result?.HandrailSection?.Name.Contains("50")==true,"sezione non ricalcolata in tempo reale");
            vm.Handrail.Restrained=true;
            vm.Post.DesignCommand.Execute(null);Check(vm.Post.Proposals.Count>=3,"tre alternative montante");
            window.UpdateLayout();editor=Find<ParapetSectionView>(window)!;((FrameworkElement)editor.FindName("DesignPanel")).BringIntoView();
            render(window,"parapetti-progetto-profili",1450);
            // Le cinque colonne del nuovo riepilogo, compreso Wpl/Wel, dividono la stessa larghezza.
            var headers=(System.Windows.Controls.Primitives.UniformGrid)editor.FindName("PropertyHeaders");
            Check(headers.Columns==5&&headers.Children.Cast<FrameworkElement>().All(c=>c.ActualWidth>0&&c.DesiredSize.Width<=headers.ActualWidth/5+1),"colonne proprietà illeggibili");
            Check(((TextBlock)editor.FindName("ElasticValue")).FontWeight==FontWeights.Normal&&
                ((TextBlock)editor.FindName("ElasticMoment")).FontWeight==FontWeights.Normal,"confronto elastico in grassetto");
            Check(((DataGrid)editor.FindName("ProposalsGrid")).Columns[0].ActualWidth>=300,"nome proposta troncato");
            var selected=vm.Post.Proposals[1];vm.Post.SelectedProposal=selected;vm.Post.UseProfileCommand.Execute(null);
            Check(vm.Post.Build()==selected.Section&&vm.Result!.Posts.All(c=>c.Passed),"applicazione proposta");
            // Il profilo caricato deve riprodurre sia la scelta del modulo sia il C.S. mostrato in tabella.
            Check(vm.Result!.PostSection.Analysis.Method==selected.Proposal.Properties.Analysis.Method&&
                Math.Abs(vm.Result.Posts.Min(c=>c.BendingSafetyFactor)-selected.Proposal.BendingSafetyFactor)<1e-8,
                "metodo o C.S. diversi dalla proposta applicata");
            vm.Handrail.DesignCommand.Execute(null);Check(vm.Handrail.Proposals.Count>=3,"tre alternative mancorrente");
            Check(vm.Handrail.Proposals.All(x=>x.PlasticUsed==x.Proposal.Properties.Analysis.CanUsePlastic),
                "modulo nelle proposte del mancorrente");
            vm.Hk.Text="2";Check(vm.Handrail.Proposals.Count==0&&vm.Result is not null,"proposte obsolete dopo modifica");vm.Hk.Text="3";
            Check(vm.Post.VisibleFields.All(f=>!f.Label.Contains("Raggio"))&&vm.Post.RadiusNote.Contains("automatico"),"raggio ancora modificabile");
            Check(vm.Rows.Take(3).All(row=>row.Height=="1,1"&&row.TopForceK!="—"&&row.TopForceEd!="—"),"altezza e forza mancanti nei risultati");
            Check(vm.Rows.Last().Height=="—"&&vm.Rows.Last().TopForceEd=="—","forza montante mostrata sul mancorrente");
            vm.CheckDeflection=true;vm.Limit.Text="12";vm.CalculateCommand.Execute(null);
            Check(vm.Result!.Posts.All(r=>r.Deflection is not null),"SLE attivo");
            vm.Job.Text="ESEMPIO";vm.ProjectName.Text="Parapetto dimostrativo";vm.Client.Text="Dati di prova";vm.CalculateCommand.Execute(null);
            files.NextSave="parapetti.json";vm.SaveCommand.Execute(null);Check(files.Content.ContainsKey(files.NextSave),"salvataggio");
            vm.Hk.Text="errato";vm.CalculateCommand.Execute(null);Check(vm.Result is null&&!vm.WordCommand.CanExecute(null),"numero errato mantiene risultati");
            files.NextOpen="parapetti.json";vm.OpenCommand.Execute(null);
            Check(vm.Result is not null&&!vm.EqualSpans&&vm.Spans[1].IsEditable&&vm.Spans[1].Text=="1.4"&&vm.CheckDeflection,"riapertura");
            vm.CheckDeflection=false;vm.CalculateCommand.Execute(null);
            files.NextSave="parapetti.docx";vm.WordCommand.Execute(null);
            Check(files.Binary.ContainsKey(files.NextSave),"Word: "+vm.Status);
            Check(files.OpenedDocuments.Last()==files.NextSave,"DOCX non aperto dopo il salvataggio");
            int opened=files.OpenedDocuments.Count;files.FailDocumentOpen=true;files.NextSave="apertura-fallita.docx";vm.WordCommand.Execute(null);
            Check(files.Binary.ContainsKey(files.NextSave)&&vm.Status.Contains("salvata")&&vm.Status.Contains("non riuscita"),"errore apertura perde il file o il messaggio");
            files.FailDocumentOpen=false;files.NextSave=null;vm.WordCommand.Execute(null);Check(files.OpenedDocuments.Count==opened,"annullamento apre un documento");files.NextSave="parapetti.docx";vm.CalculateCommand.Execute(null);
            Directory.CreateDirectory("artifacts/reports");File.WriteAllBytes("artifacts/reports/parapetti-unica.docx",files.Binary[files.NextSave]);
            using(var zip=new ZipArchive(new MemoryStream(files.Binary[files.NextSave])))
            {
                using var input=zip.GetEntry("word/document.xml")!.Open();var xml=XDocument.Load(input);
                Check(xml.ToString().Contains("Risultati del mancorrente")&&xml.ToString().Contains("ESEMPIO"),"relazione unica e frontespizio");
                Check(!xml.ToString().Contains("Deformazione della sommità sotto Hk"),"SLE inattiva stampata");
            }
            var tabs=(TabControl)window.FindName("MainTabs");tabs.SelectedIndex=1;window.UpdateLayout();render(window,"parapetti-risultati",1450);
            vm.HandrailEnabled=false;vm.CalculateCommand.Execute(null);Check(vm.Result?.Handrail is null&&vm.Result?.Posts.Length==1,"mancorrente spento");
            Check(vm.Build().Handrail.B==50&&vm.Build().Spans.SequenceEqual(new[]{1.1,1.4})&&vm.Build().DeflectionLimit==12,"opzioni inattive perse");
            files.NextSave="solo-montante.docx";vm.WordCommand.Execute(null);Check(files.Binary.ContainsKey(files.NextSave),"stampa senza mancorrente");
            File.WriteAllBytes("artifacts/reports/parapetti-solo-montante.docx",files.Binary[files.NextSave]);
            vm.Post.Family="CUSTOM";vm.Post.Restrained=true;vm.CalculateCommand.Execute(null);Check(vm.Result is not null,"personalizzata");
            vm.Post.Family="H";vm.Post.ProfileId=vm.Post.Profiles[0];vm.CalculateCommand.Execute(null);Check(vm.Result is not null,"profilo H");
            vm.Load(new ParapetProject{CheckTopDeflection=true});files.NextSave="parapetti-sle.docx";vm.WordCommand.Execute(null);
            File.WriteAllBytes("artifacts/reports/parapetti-sle.docx",files.Binary[files.NextSave]);
            Check(trace.Errors.Count==0,string.Join(Environment.NewLine,trace.Errors));
            // Prova semantica dei disegni: carico distribuito e montante con il massimo momento (A2).
            var drawingProject=new ParapetProject{Spans=[1.2,1.2,1.2]};var drawingResult=ParapetCalculator.Calculate(drawingProject);
            var scheme=new ParapetDrawing{Project=drawingProject,Result=drawingResult};var canvas=new RecordedCanvas();scheme.Draw(canvas,new Size(900,350));
            Check(canvas.Texts.Any(t=>t.Contains("lineare distribuito"))&&canvas.Texts.Any(t=>t.Contains("Vista in pianta")),"etichetta carico lineare");
            Check(canvas.Lines.Count(l=>Math.Abs(l.A.Y-53)<.01&&Math.Abs(l.B.Y-88)<.01)>20,"frecce distribuite assenti");
            var critical=new ParapetDrawing{Project=drawingProject,Result=drawingResult,CriticalPost=true};canvas=new RecordedCanvas();critical.Draw(canvas,new Size(420,350));
            Check(canvas.Texts.Any(t=>t.Contains("A2"))&&canvas.Texts.Any(t=>t.Contains("Fk =")&&t.Contains("kN"))&&canvas.Texts.Any(t=>t.Contains("MEd,max")),"montante critico errato");
            var moment=new ParapetDrawing{Project=new ParapetProject(),Result=ParapetCalculator.Calculate(new()),Diagram=true};canvas=new RecordedCanvas();moment.Draw(canvas,new Size(900,320));
            Check(canvas.Texts.Any(t=>t=="0.81")&&canvas.Texts.Any(t=>t.StartsWith("FEd=")),"momenti o forza non quotati nel diagramma");
            foreach(var section in new[]{drawingProject.Post,drawingProject.Handrail})
            {
                var sectionDrawing=new ParapetSectionDrawing{Section=section};var dimensions=new RecordedCanvas();sectionDrawing.Draw(dimensions,new Size(420,260));
                Check(dimensions.Texts.Any(t=>t.StartsWith("b="))&&dimensions.Texts.Any(t=>t.StartsWith("h=")),"quote b/h assenti");
                File.WriteAllBytes("artifacts/parapetti-sezione-"+section.Family+".png",ParapetReportService.Render(sectionDrawing,420,260));
            }
            File.WriteAllBytes("artifacts/parapetti-diagrammi.png",ParapetReportService.Render(moment,900,320));
            File.WriteAllBytes("artifacts/parapetti-carico.png",ParapetReportService.Render(scheme,900,350));
            File.WriteAllBytes("artifacts/parapetti-montante-critico.png",ParapetReportService.Render(critical,420,350));
            Console.WriteLine("PASS WPF parapetti: campi, appoggi, sezioni, SLE, JSON, esportazioni uniche e binding");
        }
        finally{window.Close();source.Listeners.Remove(trace);source.Switch.Level=old;}
    }
}
