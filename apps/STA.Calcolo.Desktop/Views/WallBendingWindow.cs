using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using STA.Calcolo.Desktop.Services;

namespace STA.Calcolo.Desktop.Views;

public sealed class WallBendingWindow : Window
{
    private sealed class Session { public string? Input { get; set; } }
    private const string Page = "https://murature.invalid/index.html";
    private readonly WebView2 browser = new();
    private bool closed;

    private readonly IFileService files;

    public WallBendingWindow(IFileService files)
    {
        this.files = files;
        Title = "TA-Calcolo · Pressoflessione murature";
        Width = 1420;
        Height = 940;
        MinWidth = 800;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        DataContext = new Session();
        Content = browser;
        Loaded += Initialize;
        Closed += (_, _) => { closed = true; browser.Dispose(); };
    }

    private async void Initialize(object sender, RoutedEventArgs args)
    {
        Loaded -= Initialize;
        try
        {
            var profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TA-Calcolo", "Murature", "WebView2");
            var env = await CoreWebView2Environment.CreateAsync(userDataFolder: profile);
            if (closed) return;
            await browser.EnsureCoreWebView2Async(env);
            if (closed) return;
            var web = browser.CoreWebView2;
            web.SetVirtualHostNameToFolderMapping("murature.invalid", Path.Combine(AppContext.BaseDirectory, "Murature"),
                CoreWebView2HostResourceAccessKind.Deny);
            web.Settings.AreHostObjectsAllowed = false;
            web.Settings.AreDefaultContextMenusEnabled = false;
            web.Settings.AreBrowserAcceleratorKeysEnabled = false;
            web.NavigationStarting += (_, e) => e.Cancel = e.Uri != Page;
            web.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var link) && link.Scheme == "https"
                    && link.Host is "github.com" or "www.gazzettaufficiale.it")
                    Process.Start(new ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true });
            };
            web.WebMessageReceived += Message;
            web.Navigate(Page);
        }
        catch (Exception ex)
        {
            if (!closed) Content = new System.Windows.Controls.TextBlock {
                Text = "Impossibile aprire il modulo. Verificare Microsoft Edge WebView2 Runtime.\n" + ex.Message,
                Margin = new Thickness(32), TextWrapping = TextWrapping.Wrap };
        }
    }

    private void Message(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (closed || e.Source != Page) return;
        var session = (Session)DataContext;
        using var doc = JsonDocument.Parse(e.WebMessageAsJson);
        var msg = doc.RootElement;
        switch (msg.GetProperty("action").GetString())
        {
            case "ready":
                browser.CoreWebView2.PostWebMessageAsJson(session.Input ?? "null");
                break;
            case "edit":
                session.Input = msg.GetProperty("input").GetRawText();
                break;
            case "save":
                var name = msg.GetProperty("name").GetString() ?? "muratura.json";
                var json = msg.GetProperty("json").GetString()!;
                // Aprire il dialogo modale dopo il ritorno dal callback WebView2.
                Dispatcher.InvokeAsync(() => Save(name, json));
                break;
        }
    }

    private void Save(string name, string json)
    {
        if (closed) return;
        try
        {
            var path = files.Save("Progetto pressoflessione murature (*.json)|*.json", name);
            if (path == null) return;
            files.Write(path, json);
            browser.CoreWebView2.PostWebMessageAsString("Progetto salvato.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Salvataggio non riuscito");
        }
    }
}
