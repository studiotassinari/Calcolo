using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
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
    private static void Check(bool ok,string message){if(!ok)throw new Exception("Parapetti WPF: "+message);}
    public static void Run(Action<Window,string,double> render)
    {
        var trace=new BindingErrors();var source=PresentationTraceSources.DataBindingSource;var old=source.Switch.Level;
        source.Switch.Level=SourceLevels.Error;source.Listeners.Add(trace);
        var files=new MemoryFileService();var vm=new ParapetViewModel(files);var window=new ParapetWindow{DataContext=vm,WindowStartupLocation=WindowStartupLocation.Manual,Left=-16000,Top=-16000};
        try
        {
            Check(vm.Result is not null&&!vm.CheckDeflection,"stato iniziale");
            Check(vm.Post.Family=="SHS"&&vm.Handrail.Family=="RHS","sezioni indipendenti");
            render(window,"parapetti-impostazioni",1450);
            Check(((CheckBox)window.FindName("DeflectionCheck")).IsChecked==false,"checkbox SLE");
            vm.SupportCount="3";Check(vm.Spans.Count==2&&vm.Result is null&&!vm.WordCommand.CanExecute(null),"appoggi o risultati non invalidati");
            vm.Spans[0].Text="1,1";vm.Spans[1].Text="1,4";vm.CalculateCommand.Execute(null);
            Check(vm.Result?.Posts.Length==3,"calcolo tre appoggi: "+vm.Status);
            vm.Handrail.Field("h").Text="70";Check(vm.Post.Field("h").Text=="80","sezioni collegate");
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
            Check(vm.Build().Handrail.H==70&&vm.Build().Spans.SequenceEqual(new[]{1.1,1.4})&&vm.Build().DeflectionLimit==12,"opzioni inattive perse");
            files.NextSave="solo-montante.docx";vm.WordCommand.Execute(null);Check(files.Binary.ContainsKey(files.NextSave),"stampa senza mancorrente");
            File.WriteAllBytes("artifacts/reports/parapetti-solo-montante.docx",files.Binary[files.NextSave]);
            vm.Post.Family="CUSTOM";vm.Post.Restrained=true;vm.CalculateCommand.Execute(null);Check(vm.Result is not null,"personalizzata");
            vm.Post.Family="H";vm.Post.ProfileId=vm.Post.Profiles[0];vm.CalculateCommand.Execute(null);Check(vm.Result is not null,"profilo H");
            vm.Load(new ParapetProject{CheckTopDeflection=true});files.NextSave="parapetti-sle.docx";vm.WordCommand.Execute(null);
            File.WriteAllBytes("artifacts/reports/parapetti-sle.docx",files.Binary[files.NextSave]);
            Check(trace.Errors.Count==0,string.Join(Environment.NewLine,trace.Errors));
            Console.WriteLine("PASS WPF parapetti: campi, appoggi, sezioni, SLE, JSON, esportazioni uniche e binding");
        }
        finally{window.Close();source.Listeners.Remove(trace);source.Switch.Level=old;}
    }
}
