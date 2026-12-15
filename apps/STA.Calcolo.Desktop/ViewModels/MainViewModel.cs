using STA.Calcolo.Application;
using STA.Calcolo.Desktop.Services;
namespace STA.Calcolo.Desktop.ViewModels;

public sealed class MainViewModel
{
    public UpdatesViewModel Updates {get;}=new();
    public IReadOnlyList<ModuleCardViewModel> Modules { get; }
    // Il nuovo modulo usa la stessa scheda grafica e segue i moduli già presenti nella release 1.5.0.
    // L'utility documentale si apre dalla stessa home, senza avviare Microsoft Word.
    public MainViewModel(IWindowService windows) { Modules = [new(ParapetViewModel.ModuleId, "Parapetti in acciaio", "Montanti e mancorrente, più appoggi, sezioni indipendenti e relazione Word unica.", windows), new("muratura", "Muratura e cerchiatura", "Confronto prima/dopo, materiali condivisi e ricerca dei profili in acciaio.", windows), new("muratura-fuori-piano", "Pressoflessione murature", "Verifica fuori piano in testa, mezzeria e base. Carichi, eccentricità e coefficiente φ.", windows), .. WorkspaceCatalog.Create().Select(m => new ModuleCardViewModel(m.Id, m.Title, m.Description, windows)), new("plinti", "Plinti · reazioni e MIDAS", "Progetti JSON, reazioni CSV e collegamento a MIDAS GEN NX.", windows), new("trave", "Travi prefabbricate", "Raccoglie sezioni e trefolature in un progetto interoperabile.", windows), new(WindBuildingViewModel.ModuleId, "Vento sulle costruzioni", "Coefficienti aerodinamici e pressioni su edifici, coperture e tettoie. Circolare 2019 §C3.3.8.", windows), new("muro-sostegno", "Muro di sostegno", "Geometria, spinte statiche e sismiche, ribaltamento e componenti di scorrimento.", windows), new(DocumentConverterViewModel.ModuleId, "Convertitore tabelle per RTF/DOCX", "Utility per allegati alle relazioni di calcolo.", windows)]; }
}
