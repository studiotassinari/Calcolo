using System.Diagnostics;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using STA.Calcolo.Desktop.Services;
using STA.Calcolo.Desktop.ViewModels;
using STA.Calcolo.Desktop.Views;

/// <summary>Flusso WPF: predefiniti, anteprime, destinazione, rigenerazione e annullamento senza Office.</summary>
internal static class DocumentConverterSmoke
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private sealed class FakeService : IDocumentConversionService
    {
        public DocumentConversionRequest? Last;
        public bool Wait, Cover;
        public Task<DocumentInspection> InspectAsync(string input, IProgress<DocumentConversionProgress> progress, CancellationToken token) => Task.FromResult(new DocumentInspection(input, "fake", DateTime.UtcNow, 10,
            new JsonObject { ["tables"] = 1694, ["pictures"] = 65, ["has_cover"] = Cover, ["cover_text"] = "PISCINA COMUNALE\nCORPO D\nALLEGATO ALLA RELAZIONE DI CALCOLO", ["left"] = "Studio di prova", ["right"] = "Pagina {pagina} di {pagine}" }));
        public async Task<DocumentConversionResult> ConvertAsync(DocumentInspection input, DocumentConversionRequest request, IProgress<DocumentConversionProgress> progress, CancellationToken token)
        {
            Last = request;
            if (Wait) await Task.Delay(Timeout.Infinite, token);
            return new(request.Output, 1694, 65, 150, 100000);
        }
        public void Release(DocumentInspection input) { }
    }
    // Nessuna lettura di commesse reali per le prove e le immagini di esempio.
    private sealed class FakeJobs : ITaGecoJobService
    {
        public string? Manager = "Giampietro Brienza";
        public bool Offline;
        public Task<TaGecoJob> ImportAsync(string code, CancellationToken token = default)
            => Offline ? Task.FromException<TaGecoJob>(new System.Net.Http.HttpRequestException()) : Task.FromResult(new TaGecoJob(code, "Ravenna — Adeguamento strutturale della palestra comunale", "Comune di Ravenna", ManagerName: Manager));
    }
    private sealed class FakeDialogs : IDocumentConversionDialogs
    {
        public string? Open() => null;
        public string? Save(string proposed) => proposed;
        public bool ConfirmOverwrite(string path) => false;
        public void OpenFolder(string path) { }
    }
    private sealed class BindingErrors : TraceListener
    {
        public List<string> Errors { get; } = [];
        public override void Write(string? value) { if (value is not null) Errors.Add(value); }
        public override void WriteLine(string? value) => Write(value);
    }
    private static void CheckMarks()
    {
        var jobs = new FakeJobs();
        var user = "nicola.onestini";
        var cover = new StaCoverViewModel(jobs, () => { }, () => user) { Enabled = true, Job = "C26001" };
        void Import() => cover.ImportAsync().GetAwaiter().GetResult();
        void CheckDefault() => Check(cover.Build() is { Author: "s.t.a.", Checker: "s.t.a.", Approver: "s.t.a." }, "Sigle di riserva errate");
        CheckDefault();
        Import();
        Check(cover.Build() is { Author: "NO", Checker: "GB", Approver: "GB" }, "Sigle automatiche errate");
        cover.Job = "C26002";
        CheckDefault();
        foreach (var manager in new[] { null, "Brienza", "Nome Cognome Altro" })
        {
            jobs.Manager = manager;
            Import();
            CheckDefault();
        }
        jobs.Manager = "Giampietro Brienza";
        user = "utente01";
        Import();
        CheckDefault();
        user = "Nicola Onestini";
        Import();
        Check(cover.Author == "NO", "Nome Windows con spazio");
        jobs.Offline = true;
        Import();
        CheckDefault();
    }

    public static void Run(Action<Window, string, double> render)
    {
        CheckMarks();
        var errors = new BindingErrors(); var source = PresentationTraceSources.DataBindingSource; var previous = source.Switch.Level;
        source.Switch.Level = SourceLevels.Error; source.Listeners.Add(errors);
        try
        {
            var service = new FakeService(); var vm = new DocumentConverterViewModel(service, new FakeDialogs(), new FakeJobs());
            Check(vm.AddCover && vm.AddToc && vm.RemoveImages && vm.HeadingPageBreak && !vm.CanConvert, "Opzioni iniziali convertitore errate");
            string input = @"D:\Lavori\Esempio\Relazione di calcolo.rtf"; vm.LoadAsync(input).GetAwaiter().GetResult();
            Check(vm.Destination == Path.Combine(Path.GetDirectoryName(input)!, "Relazione di calcolo - convertito.docx") && !vm.CanConvert, "Destinazione predefinita o obbligo titolo errati");
            vm.CoverTitle = "ADEGUAMENTO STRUTTURALE\nDELLA PALESTRA COMUNALE";
            vm.FooterRight = "Pagina {pagina} di {pagine}";
            Check(vm.CanConvert && vm.PreviewRight == "Pagina 1 di 100", "Anteprima o abilitazione conversione errata");
            var window = new DocumentConverterWindow { DataContext = vm }; render(window, "convertitore-tabelle", 1180);
            var inputBox = (TextBox)window.FindName("SourcePath"); var outputBox = (TextBox)window.FindName("OutputPath");
            Check(inputBox.TranslatePoint(new Point(), window).Y < outputBox.TranslatePoint(new Point(), window).Y, "Ordine origine/destinazione errato");
            ((ScrollViewer)window.FindName("ConverterScroll")).ScrollToEnd(); render(window, "convertitore-pie-pagina", 1180);
            ((ScrollViewer)window.FindName("ConverterScroll")).ScrollToTop(); render(window, "convertitore-compatto", 880);
            vm.ConvertAsync().GetAwaiter().GetResult();
            Check(service.Last is { AddCover: true, AddToc: true, RemoveImages: true, TocLevels: 3 } && vm.Status.Contains("tabelle convertite") && vm.OpenResultCommand.CanExecute(null), "Opzioni non trasmesse o risultato mancante");
            var fields = (StackPanel)window.FindName("StaFields");
            Check(!fields.IsEnabled && service.Last!.StaCover is null && vm.SimpleEditable, "Cartiglio attivato senza consenso");
            render(window, "convertitore-semplice", 1360);
            vm.UseSta = true;
            Check(!vm.Sta.ImportCommand.CanExecute(null) && vm.Sta.Subject == "Relazione di Calcolo Fasciolo dei Calcoli", "Valori iniziali STA errati");
            vm.Sta.Job = "C26001";
            vm.Sta.ImportAsync().GetAwaiter().GetResult();
            Check(vm.Sta.Client == "Comune di Ravenna" && vm.Sta.Project.StartsWith("Ravenna") && vm.CanConvert, "Importazione incompleta");
            vm.ConvertAsync().GetAwaiter().GetResult();
            Check(service.Last!.StaCover is { Job: "C26001", Discipline: "STR", Document: "REL01", Issue: "EMISSIONE", Revision: "00" }, "Cartiglio non trasmesso");
            var initialDate = vm.Sta.Date;
            vm.Sta.Revision = "01";
            Check(vm.CanConvert && vm.Sta.Date == initialDate && vm.Sta.Build().Revision == "01", "Revisione e data non indipendenti");
            vm.Sta.Revision = "00";
            vm.Sta.Subject = "";
            Check(!vm.CanConvert, "Oggetto vuoto non rilevato");
            vm.Sta.Subject = "Relazione di Calcolo Fasciolo dei Calcoli";
            vm.Sta.Date = "20260231";
            Check(!vm.CanConvert, "Data impossibile accettata");
            vm.Sta.Date = DateTime.Today.ToString("yyyyMMdd");
            vm.AddCover = false;
            Check(!vm.StaActive && !vm.Sta.ImportCommand.CanExecute(null), "Cartiglio senza copertina");
            vm.AddCover = true;
            vm.LoadAsync(input).GetAwaiter().GetResult();
            render(window, "convertitore-sta", 1360);
            Check(fields.IsEnabled && !vm.SimpleEditable && vm.CanConvert, "Campi STA non accessibili");
            render(window, "convertitore-sta-compatto", 880);
            vm.UseSta = false;
            vm.CoverTitle = "ADEGUAMENTO STRUTTURALE\nDELLA PALESTRA COMUNALE";
            render(window, "convertitore-grigio", 1360);
            Check(!fields.IsEnabled && vm.Sta.Job == "C26001", "Dati persi disattivando il cartiglio");
            vm.UseSta = true;
            service.Cover = true; vm.LoadAsync(input).GetAwaiter().GetResult();
            Check(vm.HasCover && vm.PreserveExistingCover && !vm.CoverEditable && vm.CanConvert, "Copertina preesistente non riconosciuta");
            Check(!vm.StaActive && !vm.Sta.Enabled, "Il cartiglio deve rispettare la conservazione della prima pagina");
            vm.PreserveExistingCover = false; Check(vm.CoverEditable && vm.CoverTitle.Contains("CORPO D"), "Copertina non modificabile");
            window.Close();
            // Si rimuove il contesto WPF solo durante l'attesa simulata per poter verificare la cancellazione.
            var context = SynchronizationContext.Current; SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                service.Wait = true;
                var detached = new DocumentConverterViewModel(service, new FakeDialogs());
                detached.LoadAsync(input).GetAwaiter().GetResult();
                var pending = detached.ConvertAsync(); Check(detached.Busy && !detached.CanConvert, "Conversione non segnalata come occupata");
                detached.Cancel(); try { pending.GetAwaiter().GetResult(); throw new Exception("Annullamento ignorato"); } catch (OperationCanceledException) { }
                Check(!detached.Busy, "Stato occupato rimasto dopo annullamento");
            }
            finally { SynchronizationContext.SetSynchronizationContext(context); }
            Check(errors.Errors.Count == 0, string.Join("\n", errors.Errors));
        }
        finally { source.Listeners.Remove(errors); source.Switch.Level = previous; }
        Console.WriteLine("PASS convertitore WPF: schermata unica, opzioni, copertina, anteprime, percorso e annullamento");
    }
}
