using System.Globalization;
using System.Text.RegularExpressions;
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
    private string revision = "00";
    private string date = DateTime.Today.ToString("yyyyMMdd", CultureInfo.InvariantCulture), issue = "EMISSIONE";
    private const string DefaultMark = "s.t.a.";
    private readonly Func<string> windowsUser;
    private string author = DefaultMark, checker = DefaultMark, approver = DefaultMark;
    private bool enabled, importing;
    private int importVersion;

    public StaCoverViewModel(ITaGecoJobService jobs, Action refresh, Func<string>? windowsUser = null)
    {
        this.jobs = jobs;
        this.windowsUser = windowsUser ?? (() => Environment.UserName);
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
            importVersion++;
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
    public string Revision { get => revision; set => Edit(ref revision, value); }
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
        if (property == nameof(Job)) ResetMarks();
        if (property is nameof(Job) or nameof(Project) or nameof(Client))
        {
            importVersion++;
            if (!importing) Message = "";
        }
        Changed(nameof(Hint));
        ImportCommand.Refresh();
        refresh();
    }
    private void ResetMarks() => Author = Checker = Approver = DefaultMark;

    // Solo due componenti riconoscibili. Evita di attribuire il documento a un alias o a un gruppo.
    private static string? Initials(string? name, bool account)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var parts = Regex.Split(name.Trim(), account ? @"[._\- ]" : @" +");
        if (parts.Length != 2 || parts.Any(p => !Regex.IsMatch(p, @"^\p{L}[\p{L}'’\-]*\p{L}$"))) return null;
        return string.Concat(parts[0][0], parts[1][0]).ToUpperInvariant();
    }

    private bool SetMarks(string? manager)
    {
        var responsible = Initials(manager, false);
        if (responsible == null || Initials(windowsUser(), true) is not string writer)
        {
            ResetMarks();
            return false;
        }
        Author = writer;
        Checker = Approver = responsible;
        return true;
    }

    public async Task ImportAsync()
    {
        if (!ImportCommand.CanExecute(null)) return;
        var current = importVersion;
        importing = true;
        ResetMarks();
        Message = "Importazione in corso…";
        Changed(nameof(Hint));
        ImportCommand.Refresh();
        refresh();
        try
        {
            var data = await jobs.ImportAsync(Job.Trim().ToUpperInvariant());
            // Se cambia la commessa, il tipo di copertina o un campo manuale, non sovrascrivere i nuovi dati.
            if (current != importVersion)
            {
                if (Enabled) Message = "Dati modificati durante la lettura. Ripeti l’importazione.";
                return;
            }
            Job = data.Code;
            Project = data.Project;
            Client = data.Client;
            var identified = SetMarks(data.ManagerName);
            Message = string.IsNullOrWhiteSpace(Client) ? "Commessa importata. Committente assente in TaGeco." : "Commessa importata da TaGeco.";
            if (!identified) Message += " Utente o capocommessa non identificato. Sigle impostate a s.t.a.";
        }
        catch (Exception ex)
        {
            ResetMarks();
            if (current == importVersion)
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
        Discipline.Trim(), Document.Trim(), Date.Trim(), Issue.Trim(), Author.Trim(), Checker.Trim(), Approver.Trim(), Revision.Trim());
}
