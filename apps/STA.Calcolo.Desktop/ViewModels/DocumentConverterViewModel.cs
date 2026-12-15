using System.Collections.ObjectModel;
using System.IO;
using STA.Calcolo.Desktop.Infrastructure;
using STA.Calcolo.Desktop.Services;
namespace STA.Calcolo.Desktop.ViewModels;

/// <summary>Schermata unica del convertitore: opzioni, anteprime e ciclo di lavoro annullabile.</summary>
public sealed class DocumentConverterViewModel : ObservableObject
{
    public const string ModuleId = "convertitore-tabelle";
    private const string DefaultSubtitle = "ALLEGATO ALLA RELAZIONE DI CALCOLO\nFASCICOLO DEI CALCOLI";
    private readonly IDocumentConversionService service;
    private readonly IDocumentConversionDialogs dialogs;
    private DocumentInspection? prepared;
    private CancellationTokenSource? cancellation;
    private string source = "", destination = "", title = "", subtitle = DefaultSubtitle, left = "", center = "", right = "Pagina {pagina} di {pagine}";
    private string status = "Scegli il file originale per iniziare.", detail = "", lastOutput = "";
    private bool busy, addCover = true, addToc = true, removeImages = true, headingBreak = true, preserve = true;
    private int progress, tocLevels = 3;
    private double footerSize = 7;
    private FooterChoice? selectedFooter;
    public sealed record FooterChoice(string Label, string Text);
    public ObservableCollection<FooterChoice> Footers { get; } = [];
    public IReadOnlyList<int> Levels { get; } = [1, 2, 3, 4, 5];
    public IReadOnlyList<double> FooterSizes { get; } = [5, 6, 7, 8, 9, 10, 11, 12, 14];
    public AsyncCommand ChooseSourceCommand { get; }
    public AsyncCommand ReloadCommand { get; }
    public AsyncCommand ConvertCommand { get; }
    public RelayCommand ChooseDestinationCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand OpenResultCommand { get; }

    public StaCoverViewModel Sta { get; }
    public DocumentConverterViewModel(IDocumentConversionService? service = null, IDocumentConversionDialogs? dialogs = null, ITaGecoJobService? jobs = null)
    {
        Sta = new(jobs ?? new TaGecoJobService(), Refresh);
        this.service = service ?? new DocumentConversionService(); this.dialogs = dialogs ?? new DocumentConversionDialogs();
        ChooseSourceCommand = new(async () => { if (!Busy && this.dialogs.Open() is { } path) await LoadAsync(path); }, Error);
        ReloadCommand = new(async () => { if (!Busy && Source.Length > 0) await LoadAsync(Source); }, Error);
        ConvertCommand = new(ConvertAsync, Error);
        ChooseDestinationCommand = new(() => { if (this.dialogs.Save(Destination) is { } path) Destination = path; }, () => Editable && Source.Length > 0);
        CancelCommand = new(() => cancellation?.Cancel(), () => Busy);
        OpenResultCommand = new(() => this.dialogs.OpenFolder(lastOutput), () => lastOutput.Length > 0 && !Busy);
    }
    public string Source { get => source; private set => Set(ref source, value); }
    public string Destination { get => destination; set { if (Set(ref destination, value)) Refresh(); } }
    public string CoverTitle { get => title; set { if (Set(ref title, value)) Refresh(); } }
    public string CoverSubtitle { get => subtitle; set { if (Set(ref subtitle, value)) Refresh(); } }
    public string FooterLeft { get => left; set { if (Set(ref left, value)) Refresh(); } }
    public string FooterCenter { get => center; set { if (Set(ref center, value)) Refresh(); } }
    public string FooterRight { get => right; set { if (Set(ref right, value)) Refresh(); } }
    public double FooterSize { get => footerSize; set { if (Set(ref footerSize, value)) Refresh(); } }
    public bool AddCover { get => addCover; set { if (Set(ref addCover, value)) Refresh(); } }
    public bool PreserveExistingCover { get => preserve; set { if (Set(ref preserve, value)) Refresh(); } }
    public bool AddToc { get => addToc; set { if (Set(ref addToc, value)) Refresh(); } }
    public bool RemoveImages { get => removeImages; set => Set(ref removeImages, value); }
    public bool HeadingPageBreak { get => headingBreak; set => Set(ref headingBreak, value); }
    public int TocLevels { get => tocLevels; set { if (Set(ref tocLevels, value)) Refresh(); } }
    public string Status { get => status; private set => Set(ref status, value); }
    public string Detail { get => detail; private set => Set(ref detail, value); }
    public int Progress { get => progress; private set => Set(ref progress, value); }
    public bool Busy { get => busy; private set { if (Set(ref busy, value)) Refresh(); } }
    public bool Editable => !Busy;
    public bool HasCover => prepared?.HasCover == true;
    public bool CoverEditable => Editable && AddCover && !(HasCover && PreserveExistingCover);
    // La scelta della copertina resta memorizzata se il file successivo ha già un frontespizio.
    private bool useSta;
    public bool UseSta { get => useSta; set { if (Set(ref useSta, value)) Refresh(); } }
    public bool StaActive => UseSta && AddCover && !(HasCover && PreserveExistingCover);
    public bool StaEditable => StaActive && Editable;
    public bool SimpleEditable => CoverEditable && !UseSta;
    public string PreviewLabel => StaActive ? "Cartiglio STA" : HasCover && PreserveExistingCover ? "Copertina originale" : AddCover ? "Copertina semplice" : "Nessuna copertina";
    public string FooterLabel => StaActive ? "Piè di pagina dalla seconda pagina" : "Piè di pagina uguale su tutte le pagine";
    public bool TocEditable => Editable && AddToc;
    public bool CanConvert => Editable && prepared is not null && Destination.Trim().Length > 0 && (!AddCover || (HasCover && PreserveExistingCover) || (StaActive ? Sta.IsReady : CoverTitle.Trim().Length > 0))
        && TocLevels is >= 1 and <= 5 && FooterSize is >= 5 and <= 14;
    public string CoverPreviewTitle => HasCover && PreserveExistingCover ? prepared!.Text("cover_text") : !AddCover ? "" : string.IsNullOrWhiteSpace(CoverTitle) ? "Titolo dell’opera" : CoverTitle;
    public string CoverPreviewSubtitle => !AddCover || HasCover && PreserveExistingCover ? "" : CoverSubtitle;
    public string PreviewLeft => Expand(FooterLeft);
    public string PreviewCenter => Expand(FooterCenter);
    public string PreviewRight => Expand(FooterRight);
    private string Expand(string text) => text.Replace("{pagina}", "1").Replace("{pagine}", "100").Replace("{file}", Source.Length > 0 ? Path.GetFileNameWithoutExtension(Source) : "Documento");
    public FooterChoice? SelectedFooter
    {
        get => selectedFooter;
        set
        {
            if (!Set(ref selectedFooter, value) || value is null) return;
            var columns = value.Text.Split('\t');
            FooterLeft = columns[0]; FooterCenter = columns.Length > 2 ? columns[1] : ""; FooterRight = columns.Length > 1 ? columns[^1] : "Pagina {pagina} di {pagine}";
        }
    }
    private void Refresh()
    {
        Sta.Enabled = StaEditable;
        foreach (var name in new[] { nameof(StaActive), nameof(StaEditable), nameof(PreviewLabel), nameof(FooterLabel), nameof(SimpleEditable), nameof(Editable), nameof(HasCover), nameof(CoverEditable), nameof(TocEditable), nameof(CanConvert), nameof(CoverPreviewTitle), nameof(CoverPreviewSubtitle), nameof(PreviewLeft), nameof(PreviewCenter), nameof(PreviewRight) }) Changed(name);
        ChooseDestinationCommand?.Refresh(); CancelCommand?.Refresh(); OpenResultCommand?.Refresh();
    }
    private IProgress<DocumentConversionProgress> Reporter() => new Progress<DocumentConversionProgress>(p => { Progress = p.Percent; Status = p.Message; });
    private void Error(Exception error) { Status = error is OperationCanceledException ? "Operazione annullata. L’originale è invariato." : error.Message; }

    public async Task LoadAsync(string path)
    {
        if (Busy) return;
        Busy = true; Progress = 0; cancellation = new();
        try
        {
            var next = await service.InspectAsync(path, Reporter(), cancellation.Token);
            if (prepared is not null) service.Release(prepared);
            prepared = next; Source = next.Input;
            Destination = Path.Combine(Path.GetDirectoryName(Source)!, Path.GetFileNameWithoutExtension(Source) + " - convertito.docx");
            Footers.Clear();
            if (next.Data["footers"] is System.Text.Json.Nodes.JsonArray footers)
                foreach (var f in footers) Footers.Add(new(f?["kind"]?.GetValue<string>() switch { "even" => "Pagine pari originali", "first" => "Prima pagina originale", _ => "Pagine dispari originali" }, f?["text"]?.GetValue<string>() ?? ""));
            SelectedFooter = Footers.FirstOrDefault(f => f.Label == "Pagine dispari originali") ?? Footers.FirstOrDefault();
            FooterLeft = next.Text("left"); FooterCenter = next.Text("center"); FooterRight = next.Text("right");
            if (string.IsNullOrEmpty(FooterRight)) FooterRight = "Pagina {pagina} di {pagine}";
            CoverTitle = ""; CoverSubtitle = DefaultSubtitle; PreserveExistingCover = true;
            if (next.HasCover)
            {
                var lines = next.Text("cover_text").Split('\n');
                int split = Array.FindIndex(lines, line => line.Contains("ALLEGATO ALLA", StringComparison.OrdinalIgnoreCase));
                CoverTitle = string.Join('\n', split > 0 ? lines[..split] : lines);
                CoverSubtitle = split > 0 ? string.Join('\n', lines[split..]) : "";
            }
            Detail = $"{next.Tables + (next.Data["fast_tables"]?.GetValue<int>() ?? 0):N0} tabelle · {next.Pictures:N0} figure e separatori" + (next.HasToc ? " · Sommario esistente: verrà rigenerato se selezionato" : "");
            Status = next.HasCover ? "Rilevata una copertina già presente. Puoi mantenerla o sostituirla." : "Documento pronto. Controlla la prima pagina e il piè di pagina.";
            Progress = 100;
        }
        finally { Busy = false; cancellation.Dispose(); cancellation = null; }
    }
    public async Task ConvertAsync()
    {
        if (!CanConvert || prepared is null) return;
        string output = Path.GetFullPath(Destination);
        if (output.Equals(Path.GetFullPath(Source), StringComparison.OrdinalIgnoreCase)) throw new IOException("Scegli un nome diverso dall’originale.");
        if (!Path.GetExtension(output).Equals(".docx", StringComparison.OrdinalIgnoreCase)) throw new IOException("La destinazione deve avere estensione .docx.");
        if (File.Exists(output) && !dialogs.ConfirmOverwrite(output)) return;
        var request = new DocumentConversionRequest(output, AddCover, StaActive ? Sta.Subject : CoverTitle,
            StaActive ? "" : CoverSubtitle, PreserveExistingCover, AddToc, TocLevels, RemoveImages, HeadingPageBreak,
            FooterLeft, FooterCenter, FooterRight, FooterSize, StaActive ? Sta.Build() : null);
        Busy = true; Progress = 0; cancellation = new();
        try
        {
            var result = await service.ConvertAsync(prepared, request, Reporter(), cancellation.Token);
            lastOutput = result.Output; Progress = 100;
            Status = $"Salvato: {result.Output}\n{result.Tables:N0} tabelle convertite · {result.Images:N0} figure rimosse · {result.Captions:N0} descrizioni rimosse · {result.Bytes / 1_000_000d:N2} MB";
        }
        finally { Busy = false; cancellation.Dispose(); cancellation = null; }
    }
    public void Cancel() => cancellation?.Cancel();
}
