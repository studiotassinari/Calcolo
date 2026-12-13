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
        var trace=new BindingErrors();var source=PresentationTraceSources.DataBindingSource;var old=source.Switch.Level;
        source.Switch.Level=SourceLevels.Error;source.Listeners.Add(trace);
        var files=new MemoryFileService();var vm=new ParapetViewModel(files);var window=new ParapetWindow{DataContext=vm,WindowStartupLocation=WindowStartupLocation.Manual,Left=-16000,Top=-16000};
        try
        {
            Check(vm.Result is not null&&!vm.CheckDeflection,"stato iniziale");
            Check(vm.Post.Family=="SHS"&&vm.Post.Field("h").Text=="40"&&vm.Handrail.Family=="FLAT"&&vm.Handrail.Field("b").Text=="40"&&vm.Handrail.Field("h").Text=="10"&&vm.Handrail.Axis=="z","sezioni indipendenti");
            render(window,"parapetti-impostazioni",1450);
            Check(((CheckBox)window.FindName("DeflectionCheck")).IsChecked==false,"checkbox SLE");
            vm.SupportCount="3";Check(vm.Spans.Count==2&&vm.Result?.Posts.Length==3&&vm.WordCommand.CanExecute(null),"ricalcolo immediato appoggi");
            vm.Spans[0].Text="1,1";vm.Spans[1].Text="1,4";vm.CalculateCommand.Execute(null);
            Check(vm.Result?.Posts.Length==3,"calcolo tre appoggi: "+vm.Status);
            vm.Handrail.Field("b").Text="50";Check(vm.Post.Field("h").Text=="40","sezioni collegate");
            Check(vm.Result?.HandrailSection?.Name.Contains("50")==true,"sezione non ricalcolata in tempo reale");
            vm.Handrail.Restrained=true;
            vm.Post.DesignCommand.Execute(null);Check(vm.Post.Proposals.Count>=3,"tre alternative montante");
            var selected=vm.Post.Proposals[1];vm.Post.SelectedProposal=selected;vm.Post.UseProfileCommand.Execute(null);
            Check(vm.Post.Build()==selected.Section&&vm.Result!.Posts.All(c=>c.Passed),"applicazione proposta");
            vm.Handrail.DesignCommand.Execute(null);Check(vm.Handrail.Proposals.Count>=3,"tre alternative mancorrente");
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
            Check(vm.Result is not null&&vm.Spans[1].Text=="1.4"&&vm.CheckDeflection,"riapertura");
            vm.CheckDeflection=false;vm.CalculateCommand.Execute(null);
            files.NextSave="parapetti.docx";vm.WordCommand.Execute(null);
            Check(files.Binary.ContainsKey(files.NextSave),"Word: "+vm.Status);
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
            File.WriteAllBytes("artifacts/parapetti-carico.png",ParapetReportService.Render(scheme,900,350));
            File.WriteAllBytes("artifacts/parapetti-montante-critico.png",ParapetReportService.Render(critical,420,350));
            Console.WriteLine("PASS WPF parapetti: campi, appoggi, sezioni, SLE, JSON, esportazioni uniche e binding");
        }
        finally{window.Close();source.Listeners.Remove(trace);source.Switch.Level=old;}
    }
}
