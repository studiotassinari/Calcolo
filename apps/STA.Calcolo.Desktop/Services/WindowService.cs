using System.Windows;
using STA.Calcolo.Application;
using STA.Calcolo.Desktop.ViewModels;
using STA.Calcolo.Desktop.Views;
namespace STA.Calcolo.Desktop.Services;

public sealed class WindowService(IFileService files) : IWindowService
{
    private readonly Dictionary<string, Window> open = [];
    private readonly Dictionary<string, object> sessions = [];
    public void Open(string moduleId)
    {
        if (open.TryGetValue(moduleId, out var existing)) { if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal; existing.Activate(); return; }
        // I moduli scientifici condividono la vista, mantenendo sessioni e risultati separati per modulo.
        // Il muro mantiene una sessione MVVM autonoma, riutilizzata alla riapertura.
        // Gli spettri hanno una finestra MVVM dedicata, richiamabile anche come finestra di selezione da altri moduli.
        // Il vento sulle costruzioni ha una finestra MVVM dedicata, con ricalcolo a ogni modifica.
        // Il convertitore conserva le opzioni nella sessione e isola il processo documentale.
        // Il parapetto conserva la propria sessione e i profili dei due componenti.
        Window window = moduleId == "muratura-fuori-piano" ? new WallBendingWindow(files) : moduleId == ParapetViewModel.ModuleId ? new ParapetWindow { DataContext = new ParapetViewModel(files) } : moduleId == DocumentConverterViewModel.ModuleId ? new DocumentConverterWindow { DataContext = new DocumentConverterViewModel() } : moduleId == "muro-sostegno" ? new RetainingWallWindow { DataContext = new RetainingWallViewModel(files) } : moduleId == "sisma" ? new SeismicSpectraWindow { DataContext = new SeismicSpectraViewModel(files) } : moduleId == WindBuildingViewModel.ModuleId ? new WindBuildingWindow { DataContext = new WindBuildingViewModel(files) } : moduleId is "neve" or "vento" or "calcestruzzo" ? new ScientificWindow { DataContext = new ScientificViewModel(moduleId, files) } : moduleId == ShearWorkspace.ModuleId ? new ShearWindow { DataContext = new ShearViewModel(files) } : moduleId == "muratura" ? new MasonryWindow { DataContext = new MasonryViewModel(files) } : moduleId == "trave" ? new BeamWindow { DataContext = new BeamViewModel(files, this) } : moduleId == "plinti" ? new FootingWindow { DataContext = new FootingViewModel(files) } : new WorkspaceWindow { DataContext = new WorkspaceViewModel(WorkspaceCatalog.Create().Single(m => m.Id == moduleId), files) };
        if (sessions.TryGetValue(moduleId, out var context)) window.DataContext = context; else sessions.Add(moduleId, window.DataContext);
        window.Owner = System.Windows.Application.Current.MainWindow; open.Add(moduleId, window);
        window.Closed += (_, _) => { if (window.DataContext is DocumentConverterViewModel converter) converter.Cancel(); open.Remove(moduleId); };
        window.Show();
    }
}
