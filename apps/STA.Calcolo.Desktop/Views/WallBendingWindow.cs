using System.Windows;
using Microsoft.Web.WebView2.Wpf;
using STA.Calcolo.Desktop.Services;
using STA.Calcolo.Desktop.ViewModels;

namespace STA.Calcolo.Desktop.Views;

/// <summary>Inizializza la finestra; navigazione, salvataggi e Word sono gestiti dall'adattatore.</summary>
public sealed class WallBendingWindow : Window
{
    public WallBendingWindow(IFileService files)
    {
        Title="TA-Calcolo · Pressoflessione murature";
        Width=1420;Height=940;MinWidth=800;MinHeight=600;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        DataContext=new WallBendingSession();
        var browser=new WebView2();Content=browser;
        var host=new WallBendingHost(this,browser,files);
        Loaded+=host.Initialize;
        Closed+=(_,_)=>host.Dispose();
    }
}
