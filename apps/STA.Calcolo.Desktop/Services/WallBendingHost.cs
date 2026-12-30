using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using STA.Calcolo.Desktop.ViewModels;
using STA.Calcolo.Reporting;

namespace STA.Calcolo.Desktop.Services;

/// <summary>Adattatore WebView2 per progetto e relazione. Il calcolo rimane nel motore JavaScript.</summary>
public sealed class WallBendingHost(Window owner, WebView2 browser, IFileService files) : IDisposable
{
    private const string Page="https://murature.invalid/index.html";
    private bool closed, initialized, exporting;
    private WallBendingSession Session => (WallBendingSession)owner.DataContext;

    public async void Initialize(object? sender, RoutedEventArgs args)
    {
        if(initialized)return;initialized=true;
        try
        {
            var profile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TA-Calcolo","Murature","WebView2");
            var env=await CoreWebView2Environment.CreateAsync(userDataFolder:profile);if(closed)return;
            await browser.EnsureCoreWebView2Async(env);if(closed)return;
            var web=browser.CoreWebView2;
            web.SetVirtualHostNameToFolderMapping("murature.invalid",Path.Combine(AppContext.BaseDirectory,"Murature"),CoreWebView2HostResourceAccessKind.Deny);
            web.Settings.AreHostObjectsAllowed=false;web.Settings.AreDefaultContextMenusEnabled=false;web.Settings.AreBrowserAcceleratorKeysEnabled=false;
            web.NavigationStarting+=(_,e)=>e.Cancel=e.Uri!=Page;
            web.NewWindowRequested+=(_,e)=>
            {
                e.Handled=true;
                if(Uri.TryCreate(e.Uri,UriKind.Absolute,out var link)&&link.Scheme=="https"&&link.Host is "github.com" or "www.gazzettaufficiale.it")
                    Process.Start(new ProcessStartInfo(link.AbsoluteUri){UseShellExecute=true});
            };
            web.WebMessageReceived+=Message;web.Navigate(Page);
        }
        catch(Exception ex)
        {
            if(!closed)owner.Content=new System.Windows.Controls.TextBlock{Text="Impossibile aprire il modulo. Verificare Microsoft Edge WebView2 Runtime.\n"+ex.Message,Margin=new Thickness(32),TextWrapping=TextWrapping.Wrap};
        }
    }

    private void Message(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if(closed||e.Source!=Page)return;
        try
        {
            using var doc=JsonDocument.Parse(e.WebMessageAsJson);var msg=doc.RootElement;
            switch(msg.GetProperty("action").GetString())
            {
                case "ready":
                    var version=typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]??"";
                    browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new{type="init",input=Session.Input is null?(JsonElement?)null:JsonSerializer.Deserialize<JsonElement>(Session.Input),sourceName=Session.SourceName,version}));
                    break;
                case "edit":
                    Session.Input=msg.GetProperty("input").GetRawText();
                    if(msg.TryGetProperty("sourceName",out var source))Session.SourceName=source.GetString()??"";
                    break;
                case "save":
                    var name=msg.GetProperty("name").GetString()??"muratura.json";var json=msg.GetProperty("json").GetString()!;
                    // I dialoghi modali sono aperti dopo il ritorno dal callback WebView2.
                    owner.Dispatcher.InvokeAsync(()=>SaveProject(name,json));break;
                case "word":
                    if(exporting)return;
                    var reportJson=msg.GetProperty("report").GetRawText();var reportName=Path.GetFileName(msg.GetProperty("name").GetString()??"Muratura - Relazione.docx");
                    exporting=true;owner.Dispatcher.InvokeAsync(()=>SaveWord(reportName,reportJson));break;
            }
        }
        catch(Exception ex){exporting=false;ReplyWord("Operazione non riuscita: "+ex.Message);}
    }

    private void SaveProject(string name,string json)
    {
        if(closed)return;
        try{var path=files.Save("Progetto pressoflessione murature (*.json)|*.json",Path.GetFileName(name));if(path is null)return;files.Write(path,json);browser.CoreWebView2.PostWebMessageAsString("Progetto salvato.");}
        catch(Exception ex){MessageBox.Show(owner,ex.Message,"Salvataggio non riuscito");}
    }

    private async void SaveWord(string name,string json)
    {
        if(closed)return;
        try
        {
            var report=WallBendingWordWriter.Read(json);
            // Stessa data locale e marchio delle altre relazioni; nessun Word installato richiesto.
            report=report with{Created=report.Created.ToLocalTime()};
            // Una risorsa assente deve dare un messaggio utile, non un riferimento nullo.
            using var stream=System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/STA.Calcolo.Desktop;component/Assets/Brand/Logo.png"))?.Stream
                ?? throw new InvalidDataException("Logo della relazione non disponibile nell'installazione.");
            using var buffer=new MemoryStream();stream.CopyTo(buffer);var logo=buffer.ToArray();
            var bytes=await Task.Run(()=>WallBendingWordWriter.Write(report,logo));if(closed)return;
            var path=files.Save("Relazione Word murature (*.docx)|*.docx",name);
            if(path is null){ReplyWord("Esportazione Word annullata.");return;}
            files.WriteBytes(path,bytes);ReplyWord("Relazione Word salvata: "+path);
        }
        catch(Exception ex){ReplyWord("Relazione Word non creata: "+ex.Message);}
        finally{exporting=false;}
    }

    private void ReplyWord(string message)
    {
        if(!closed&&browser.CoreWebView2 is not null)browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new{type="word-result",message}));
    }
    public void Dispose(){closed=true;browser.Dispose();}
}
