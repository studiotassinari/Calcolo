using System.Collections.ObjectModel;
using System.Globalization;
using STA.Calcolo.Desktop.Infrastructure;
using STA.Calcolo.Desktop.Services;
using STA.Parapetti.Core;
namespace STA.Calcolo.Desktop.ViewModels;

/// <summary>Modulo parapetti MVVM: ricalcolo immediato alla modifica, salvataggio dei dati e relazione unica dei componenti attivi.</summary>
public sealed class ParapetViewModel : ObservableObject
{
    public const string ModuleId="parapetti";
    private readonly IFileService files;
    private readonly IParapetReportService reports;
    private readonly ITaGecoJobService jobs;
    private readonly ParapetJobFolders folders;
    private TaGecoJob? importedJob;
    private bool saving;
    private int reportRevision;
    private bool importing;
    private string importStatus="";
    private bool loading, syncingSpans, equalSpans=true, handrailEnabled=true, checkDeflection, patterns=true;
    private string supportCount="2", title="Parapetto in acciaio", status="", loadPreset="3", steelGrade="S275";
    private ParapetResult? result; private ParapetProject? calculated;
    public ParapetViewModel(IFileService files,IParapetReportService? reports=null,ITaGecoJobService? jobs=null,ParapetJobFolders? folders=null)
    {
        this.folders=folders??new ParapetJobFolders();
        this.files=files;this.reports=reports??new ParapetReportService();this.jobs=jobs??new TaGecoJobService();
        Job=new("Commessa","",ReportFieldChanged); ProjectName=new("Progetto","",ReportFieldChanged); Client=new("Committente","",ReportFieldChanged); DocumentCode=new("Codice documento","REL01",ReportFieldChanged);
        Height=new("Altezza parapetto h [m]","1,10",Invalidate); Spacing=new("Interasse tributario i [m]","1,20",Invalidate);
        Hk=new("Hk caratteristico [kN/m]","3",Invalidate); GammaQ=new("Coefficiente γQ","1,50",Invalidate); GammaM=new("Coefficiente γM0","1,05",Invalidate);
        Fy=new("fy effettivo [MPa]","275",MaterialChanged); E=new("Modulo E [MPa]","210000",Invalidate); Limit=new("Limite δ sommità [mm]","10",Invalidate);
        // Ogni componente interroga lo stesso sagomario con le proprie azioni e le proprie scelte di sezione.
        ParapetSectionViewModel Editor(ParapetMember member)=>new(Invalidate,
            same=>ParapetDesigner.Find(Build(),member,same),
            (family,onB)=>ParapetCatalog.Evaluate(Build(),member,family,onB));
        Post=Editor(ParapetMember.Post);Handrail=Editor(ParapetMember.Handrail);
        OpenCommand=new(()=>Run(Open)); SaveCommand=new(()=>_=SaveAsync(),()=>!saving); CalculateCommand=new(()=>Run(Calculate));
        WordCommand=new(()=>Run(Word),()=>Result is not null);
        ImportCommand=new(()=>_=ImportJobAsync(),()=>!Importing&&TaGecoJobService.ValidCode(Job.Text));
        Load(new());
    }
    public RelayCommand OpenCommand {get;} public RelayCommand SaveCommand {get;} public RelayCommand CalculateCommand {get;} public RelayCommand WordCommand {get;}
    public RelayCommand ImportCommand {get;}
    public bool Importing {get=>importing;private set{if(Set(ref importing,value))ImportCommand.Refresh();}}
    public string ImportStatus {get=>importStatus;private set=>Set(ref importStatus,value);}
    private void ReportFieldChanged(){reportRevision++;ImportCommand?.Refresh();if(!Importing)ImportStatus="";Invalidate();}
    /// <summary>Importazione asincrona: la risposta si applica solo al frontespizio che l'ha richiesta.</summary>
    public async Task ImportJobAsync()
    {
        if(!ImportCommand.CanExecute(null))return;
        int revision=reportRevision;string code=Job.Text.Trim().ToUpperInvariant();
        Importing=true;ImportStatus="Importazione da TaGeco…";
        try
        {
            var job=await jobs.ImportAsync(code);
            if(revision!=reportRevision){ImportStatus="Dati modificati durante l'importazione: premere di nuovo Importa.";return;}
            loading=true;
            try{importedJob=job;Job.Text=job.Code;ProjectName.Text=job.Project;Client.Text=job.Client;}
            finally{loading=false;}
            Invalidate();ImportStatus=job.Client.Length==0?$"Commessa {job.Code} importata. Committente non presente in TaGeco.":$"Commessa {job.Code} importata.";
        }
        catch(Exception ex)when(ex is InvalidOperationException or ArgumentException or System.IO.IOException or UnauthorizedAccessException or System.Security.SecurityException or System.Text.Json.JsonException or System.Net.Http.HttpRequestException or OperationCanceledException)
        {ImportStatus=ex is OperationCanceledException?"TaGeco non risponde in tempo. Riprovare.":ex is System.Net.Http.HttpRequestException?"TaGeco non raggiungibile. Verificare la rete e riprovare.":ex.Message;}
        finally{Importing=false;}
    }
    public ParapetField Job {get;} public ParapetField ProjectName {get;} public ParapetField Client {get;} public ParapetField DocumentCode {get;}
    public ParapetField[] ReportFields => [ProjectName,Client,DocumentCode];
    public ParapetField Height {get;} public ParapetField Spacing {get;} public ParapetField Hk {get;} public ParapetField GammaQ {get;} public ParapetField GammaM {get;}
    public ParapetField Fy {get;} public ParapetField E {get;} public ParapetField Limit {get;}
    public ParapetField[] Loads => [Hk,GammaQ,GammaM];
    public ParapetSectionViewModel Post {get;} public ParapetSectionViewModel Handrail {get;}
    public ObservableCollection<ParapetField> Spans {get;}=[];
    public string Title {get=>title;set {if(Set(ref title,value))Invalidate();}}
    public bool HandrailEnabled {get=>handrailEnabled;set {if(Set(ref handrailEnabled,value)){Changed(nameof(PostOnly));Invalidate();}}}
    public bool PostOnly=>!HandrailEnabled;
    public bool CheckDeflection {get=>checkDeflection;set {if(Set(ref checkDeflection,value))Invalidate();}}
    public bool Patterns {get=>patterns;set {if(Set(ref patterns,value))Invalidate();}}
    public bool EqualSpans {get=>equalSpans;set{if(Set(ref equalSpans,value)){SynchronizeSpans();Invalidate();}}}
    public string SupportCount {get=>supportCount;set {if(Set(ref supportCount,value)){ResizeSpans();Invalidate();}}}
    public string[] Presets {get;}=["1","2","3","Personalizzato"];
    public string LoadPreset {get=>loadPreset;set {if(Set(ref loadPreset,value)){if(value!="Personalizzato") Hk.Text=value;}}}
    public string[] SteelGrades {get;}=["S235","S275","S355","Personalizzato"];
    /// <summary>I tipi preimpostati assegnano fy in MPa. Il valore resta libero soltanto in modalità personalizzata.</summary>
    public string SteelGrade
    {
        get=>steelGrade;
        set
        {
            if(!SteelGrades.Contains(value)||!Set(ref steelGrade,value))return;
            Fy.IsEditable=value=="Personalizzato";
            if(PresetFy(value) is double nominal&&Fy.Text!=nominal.ToString(CultureInfo.InvariantCulture))
                Fy.Text=nominal.ToString(CultureInfo.InvariantCulture);
            else Invalidate();
        }
    }
    // L’acciaio entra nei limiti di snellezza. Una classe manuale del piatto non si trasferisce a un altro fy.
    private void MaterialChanged()
    {
        if(loading)return;
        Post.ResetFlatClass();Handrail.ResetFlatClass();Invalidate();
    }
    private static double? PresetFy(string? grade)=>grade switch {"S235"=>235,"S275"=>275,"S355"=>355,_=>null};
    // Un fy pregresso o non coerente con l'etichetta viene riaperto come personalizzato, senza modificarlo.
    private static string RestoredSteelGrade(ParapetProject p)=>p.SteelGrade is null
        ?p.Fy switch {235=>"S235",275=>"S275",355=>"S355",_=>"Personalizzato"}
        :PresetFy(p.SteelGrade)==p.Fy?p.SteelGrade:"Personalizzato";
    public string Status {get=>status;private set=>Set(ref status,value);}
    public ParapetResult? Result {get=>result;private set {Set(ref result,value);
        Post.UpdateChecks(value?.Posts??[],calculated?.CheckTopDeflection==true?calculated.DeflectionLimit:null,value?.PostSection);
        Handrail.UpdateChecks(value?.Handrail is { } rail?[rail]:[],null,value?.HandrailSection);
        Changed(nameof(Rows));Changed(nameof(WeightRows));Changed(nameof(WeightNote));Changed(nameof(Notes));Changed(nameof(Outcome));WordCommand?.Refresh();}}
    public string Notes=>Result is null?"":string.Join(Environment.NewLine,Result.Notes);
    public string Outcome=>Result is null?"Completare i dati di calcolo":Result.Passed?"Verifiche elencate soddisfatte":"Verifiche non soddisfatte o da completare";
    public IReadOnlyList<ParapetResultRow> Rows=>Result is null||calculated is null?[]:
        Result.Posts.Select(r=>new ParapetResultRow(r,calculated.Height,calculated.GammaQ,true))
        .Concat(Result.Handrail is null?[]:[new ParapetResultRow(Result.Handrail,calculated.Height,calculated.GammaQ,false)]).ToArray();
    private ParapetWeightEstimate? Weights=>Result is not null&&calculated is not null?ParapetWeights.Calculate(calculated,Result):null;
    public string WeightNote=>Weights?.Note??"Completare i dati per stimare i pesi.";
    public IReadOnlyList<ParapetWeightRow> WeightRows
    {
        get {
            var w=Weights;if(w is null)return [];
            string N(double? value,string unit)=>value is double n?n.ToString("0.##",CultureInfo.GetCultureInfo("it-IT"))+" "+unit:"—";
            return [new("Peso mancorrente",N(w.Handrail,"kg")),new("Peso singolo montante",N(w.SinglePost,"kg")),
                new(w.PostCount is int count?$"Peso di tutti i montanti ({count})":"Peso di tutti i montanti",N(w.AllPosts,"kg")),
                new("Peso complessivo",N(w.Total,"kg")),new("Peso al metro di parapetto",N(w.PerMetre,"kg/m")),
                new("Somma campate · divisore",N(w.SpanLength,"m")),new("Lunghezza mancorrente",N(w.HandrailLength,"m"))];
        }
    }
    public ParapetProject? Preview {get {try{return Build();}catch(ArgumentException){return null;}}}
    private void Invalidate()
    {
        if(loading)return;
        loadPreset=new[]{"1","2","3"}.Contains(Hk.Text)?Hk.Text:"Personalizzato";Changed(nameof(LoadPreset));
        Result=null;calculated=null;Post.ClearProposals();Handrail.ClearProposals();
        Run(Calculate);Changed(nameof(Preview));
    }
    private void ResizeSpans()
    {
        if(!int.TryParse(SupportCount,out int n)||n is <2 or >20)return;
        while(Spans.Count>n-1)Spans.RemoveAt(Spans.Count-1);
        while(Spans.Count<n-1)Spans.Add(new($"Luce {ParapetDimensions.SpanLabel(Spans.Count+1)} [m]",Spans.LastOrDefault()?.Text??"1,20",SpanChanged));
        SynchronizeSpans();
        Changed(nameof(Scheme));
    }
    private void SpanChanged(){if(loading||syncingSpans)return;SynchronizeSpans();Invalidate();}
    /// <summary>Solo L1 resta editabile nel modo uniforme; una digitazione incompleta si propaga senza conservare risultati vecchi.</summary>
    private void SynchronizeSpans()
    {
        if(syncingSpans)return;syncingSpans=true;
        try{for(int i=0;i<Spans.Count;i++){Spans[i].IsEditable=!EqualSpans||i==0;if(EqualSpans&&!loading&&i>0)Spans[i].Text=Spans[0].Text;}}
        finally{syncingSpans=false;}
    }
    public string Scheme=>int.TryParse(SupportCount,out int n)&&n>=2?$"{n} appoggi, {n-1} campate; "+(n==2?"trave appoggiata":"trave continua"):"Numero appoggi non valido";
    public ParapetProject Build()
    {
        if(HandrailEnabled&&(!int.TryParse(SupportCount,out int n)||n is <2 or >20||Spans.Count!=n-1))throw new ArgumentException("Numero appoggi: inserire un intero da 2 a 20.");
        return new(){Title=Title,JobCode=Job.Text,ProjectName=ProjectName.Text,Client=Client.Text,DocumentCode=DocumentCode.Text,Height=Height.Number(),Spacing=HandrailEnabled?OptionalNumber(Spacing,1.2):Spacing.Number(),Hk=Hk.Number(),GammaQ=GammaQ.Number(),GammaM=GammaM.Number(),
            Fy=Fy.Number(),SteelGrade=SteelGrade,E=E.Number(),HandrailEnabled=HandrailEnabled,PatternLoading=Patterns,EqualSpans=EqualSpans,Spans=Spans.Select(f=>HandrailEnabled?f.Number():OptionalNumber(f,1.2)).ToArray(),
            CheckTopDeflection=CheckDeflection,DeflectionLimit=CheckDeflection?Limit.Number():OptionalNumber(Limit,10),Post=Post.Build(),Handrail=HandrailEnabled?Handrail.Build():OptionalSection(Handrail)};
    }
    // Le opzioni inattive non impediscono il calcolo, ma i loro valori validi restano nel progetto.
    private static double OptionalNumber(ParapetField field,double fallback) { try{return field.Number();}catch(ArgumentException){return fallback;} }
    private static SectionInput OptionalSection(ParapetSectionViewModel field) { try{return field.Build();}catch(ArgumentException){return new();} }
    public void Load(ParapetProject p)
    {
        reportRevision++;importedJob=null;ImportStatus="";loading=true;
        try {
            Job.Text=p.JobCode;ProjectName.Text=p.ProjectName;Client.Text=p.Client;DocumentCode.Text=p.DocumentCode;
            Title=p.Title;HandrailEnabled=p.HandrailEnabled;CheckDeflection=p.CheckTopDeflection;Patterns=p.PatternLoading;EqualSpans=p.EqualSpans&&p.Spans.Distinct().Count()<=1;
            foreach(var (f,v) in new[]{(Height,p.Height),(Spacing,p.Spacing),(Hk,p.Hk),(GammaQ,p.GammaQ),(GammaM,p.GammaM),(Fy,p.Fy),(E,p.E),(Limit,p.DeflectionLimit)})
                f.Text=v.ToString("G12",CultureInfo.InvariantCulture);
            steelGrade=RestoredSteelGrade(p);Fy.IsEditable=steelGrade=="Personalizzato";Changed(nameof(SteelGrade));
            LoadPreset=new[]{1d,2d,3d}.Contains(p.Hk)?p.Hk.ToString(CultureInfo.InvariantCulture):"Personalizzato";
            SupportCount=(p.Spans.Length+1).ToString(CultureInfo.InvariantCulture);ResizeSpans();
            for(int i=0;i<p.Spans.Length;i++)Spans[i].Text=p.Spans[i].ToString("G12",CultureInfo.InvariantCulture);
            Post.Load(p.Post);Handrail.Load(p.Handrail);
        }finally{loading=false;}
        SynchronizeSpans();Post.ClearProposals();Handrail.ClearProposals();Changed(nameof(Preview));Calculate();
    }
    private void Calculate(){var p=Build();var r=ParapetCalculator.Calculate(p);calculated=p;Result=r;Status=Outcome;}
    /// <summary>Salva propone 00_LAVORO senza scrivere nulla fino alla conferma del nome del file.</summary>
    public async Task SaveAsync()
    {
        if(saving)return;
        saving=true;SaveCommand.Refresh();
        try
        {
            string code=Job.Text.Trim();
            // Se il campo è parziale non riproporre per errore la cartella di un'altra commessa.
            string? directory=code.Length==0?null:"";
            if(TaGecoJobService.ValidCode(code))
            {
                directory=await folders.ResolveAsync(code,importedJob)??"";
                if(!code.Equals(Job.Text.Trim(),StringComparison.OrdinalIgnoreCase))return;
            }
            Run(()=>
            {
                // Il progetto viene letto dopo la ricerca per includere eventuali modifiche nel frattempo.
                var json=ParapetFiles.Write(Build());
                if(directory=="")Status="Cartella di lavoro non disponibile. Scegliere la destinazione.";
                var path=files.Save("Progetto parapetti|*.json","parapetto.json",directory);
                if(path is null)return;
                files.Write(path,json);Status="Progetto salvato.";
            });
        }
        finally{saving=false;SaveCommand.Refresh();}
    }
    private void Open(){var path=files.Open("Progetto parapetti|*.json");if(path is not null)Load(ParapetFiles.Read(files.Read(path)));}
    private void Word()
    {
        if(calculated is null||Result is null)return;
        var path=files.Save("Relazione Word unica|*.docx","parapetto-mancorrente.docx");if(path is null)return;
        files.WriteBytes(path,reports.Word(calculated,Result));
        try{files.OpenDocument(path);Status="Relazione Word creata e aperta nell'app predefinita.";}
        catch(Exception ex)when(ex is System.ComponentModel.Win32Exception or InvalidOperationException or System.IO.IOException or UnauthorizedAccessException)
        {Status=$"Relazione salvata in {path}. Apertura automatica non riuscita: {ex.Message}";}
    }
    private void Run(Action action)
    {
        try{action();}catch(Exception ex)when(ex is ArgumentException or FormatException or InvalidOperationException or System.Text.Json.JsonException or System.IO.IOException or UnauthorizedAccessException)
        {Status=ex.Message;if(action.Method.Name==nameof(Calculate)){Result=null;calculated=null;}}
    }
}
/// <summary>Righe leggibili, senza lasciare valori di deformazione quando la verifica è disattivata.</summary>
public sealed class ParapetResultRow(MemberCheck r,double height,double gammaQ,bool post)
{
    private static string N(double n)=>double.IsFinite(n)?n.ToString("0.###",CultureInfo.GetCultureInfo("it-IT")):"∞";
    public string Height=>post?N(height):"—";
    public string TopForceK=>post?N(r.VEd/gammaQ):"—";
    public string TopForceEd=>post?N(r.VEd):"—";
    public string Member=>r.Name; public string V=>N(r.VEd);public string M=>N(r.MEd);public string VRd=>N(r.VRd);public string MRd=>r.HasBendingResistance?N(r.MRd):"—";
    public string SafetyM=>r.HasBendingResistance?N(r.BendingSafetyFactor):"—";public string SafetyV=>N(r.ShearSafetyFactor);
    // I coefficienti hanno un esito autonomo; le verifiche inattive mantengono il trattino neutro.
    private string SafetyColor(double? coefficient)=>coefficient is null?"#526778":r.Applicable&&coefficient>=1?"#1D6634":"#9A2525";
    public string SafetyMColor=>SafetyColor(r.BendingSafetyFactor);
    public string SafetyVColor=>SafetyColor(r.ShearSafetyFactor);
    public string SafetyDeltaColor=>SafetyColor(r.DeflectionSafetyFactor);
    public string Delta=>r.Deflection is double d?N(d):"—";
    public string SafetyDelta=>r.DeflectionSafetyFactor is double d?N(d):"—";
    public string Outcome=>!r.Applicable?"Da completare":r.Passed?"Soddisfatta":"Non soddisfatta";
}

/// <summary>Valore della stima dei pesi formattato per la tabella dell’interfaccia.</summary>
public sealed record ParapetWeightRow(string Label,string Value);
