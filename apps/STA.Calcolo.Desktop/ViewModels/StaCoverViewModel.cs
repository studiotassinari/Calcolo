using System.Globalization;
using System.Runtime.CompilerServices;
using STA.Calcolo.Desktop.Infrastructure;
using STA.Calcolo.Desktop.Services;

namespace STA.Calcolo.Desktop.ViewModels;

/// <summary>Campi del cartiglio TA del convertitore. L'importazione legge soltanto l'anagrafica della commessa.</summary>
public sealed class StaCoverViewModel : ObservableObject
{
    private readonly ITaGecoJobService jobs;
    private readonly Action refresh;
    private string job = "", project = "", client = "", message = "";
    private string subject = "Relazione di Calcolo Fasciolo dei Calcoli", discipline = "STR", document = "REL01";
    private string date = DateTime.Today.ToString("yyyyMMdd", CultureInfo.InvariantCulture), issue = "EMISSIONE";
    private string author = "STA", checker = "STA", approver = "STA";
    private bool enabled, importing;
    private int revision;

    public StaCoverViewModel(ITaGecoJobService jobs, Action refresh)
    {
        this.jobs = jobs;
        this.refresh = refresh;
        ImportCommand = new(() => _ = ImportAsync(), () => Enabled && !importing && TaGecoJobService.ValidCode(Job));
    }
    public RelayCommand ImportCommand { get; }
    public bool Enabled
    {
        get => enabled;
        set
        {
            if (!Set(ref enabled, value)) return;
            revision++;
            ImportCommand.Refresh();
            if (importing) Message = "";
        }
    }
    public string Message { get => message; private set => Set(ref message, value); }
    public string Job { get => job; set => Edit(ref job, value); }
    public string Project { get => project; set => Edit(ref project, value); }
    public string Client { get => client; set => Edit(ref client, value); }
    public string Subject { get => subject; set => Edit(ref subject, value); }
    public string Discipline { get => discipline; set => Edit(ref discipline, value); }
    public string Document { get => document; set => Edit(ref document, value); }
    public string Date { get => date; set => Edit(ref date, value); }
    public string Issue { get => issue; set => Edit(ref issue, value); }
    public string Author { get => author; set => Edit(ref author, value); }
    public string Checker { get => checker; set => Edit(ref checker, value); }
    public string Approver { get => approver; set => Edit(ref approver, value); }
    public bool ValidDate => DateOnly.TryParseExact(Date.Trim(), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    public bool IsReady => !importing && ValidDate && !string.IsNullOrWhiteSpace(Subject);
    public string Hint => !ValidDate ? "Inserisci una data valida nel formato AAAAMMGG." :
        string.IsNullOrWhiteSpace(Subject) ? "Inserisci l’oggetto del documento." : Message;
    private void Edit(ref string field, string value, [CallerMemberName] string property = "")
    {
        if (!Set(ref field, value, property)) return;
        if (property is nameof(Job) or nameof(Project) or nameof(Client))
        {
            revision++;
            if (!importing) Message = "";
        }
        Changed(nameof(Hint));
        ImportCommand.Refresh();
        refresh();
    }
    public async Task ImportAsync()
    {
        if (!ImportCommand.CanExecute(null)) return;
        var current = revision;
        importing = true;
        Message = "Importazione in corso…";
        Changed(nameof(Hint));
        ImportCommand.Refresh();
        refresh();
        try
        {
            var data = await jobs.ImportAsync(Job.Trim().ToUpperInvariant());
            // Se cambia la commessa, il tipo di copertina o un campo manuale, non sovrascrivere i nuovi dati.
            if (current != revision)
            {
                if (Enabled) Message = "Dati modificati durante la lettura. Ripeti l’importazione.";
                return;
            }
            Job = data.Code;
            Project = data.Project;
            Client = data.Client;
            Message = string.IsNullOrWhiteSpace(Client) ? "Commessa importata. Committente assente in TaGeco." : "Commessa importata da TaGeco.";
        }
        catch (Exception ex)
        {
            if (current == revision)
                Message = ex is OperationCanceledException ? "TaGeco non risponde. Riprova." :
                    ex is System.Net.Http.HttpRequestException ? "TaGeco non raggiungibile. Verifica la rete." : ex.Message;
        }
        finally
        {
            importing = false;
            Changed(nameof(Hint));
            ImportCommand.Refresh();
            refresh();
        }
    }
    public StaCoverData Build() => new(Job.Trim().ToUpperInvariant(), Project.Trim(), Client.Trim(), Subject.Trim(),
        Discipline.Trim(), Document.Trim(), Date.Trim(), Issue.Trim(), Author.Trim(), Checker.Trim(), Approver.Trim());
}
