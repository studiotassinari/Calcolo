using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using STA.Calcolo.Desktop.Services;
using STA.Calcolo.Desktop.ViewModels;
using STA.Parapetti.Core;

/// <summary>Contratto HTTP in sola lettura e applicazione atomica del frontespizio, senza dipendere dalla rete nei test.</summary>
internal static class TaGecoImportSmoke
{
    private static void Check(bool ok,string message){if(!ok)throw new Exception("Importazione TaGeco: "+message);}
    private sealed class Handler(Func<HttpRequestMessage,HttpResponseMessage> respond):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)=>Task.FromResult(respond(request));
    }
    private sealed class FakeJobs(Func<string,Task<TaGecoJob>> import):ITaGecoJobService
    {
        public Task<TaGecoJob> ImportAsync(string code,CancellationToken token=default)=>import(code);
    }
    public static void Run()=>Task.Run(CheckAsync).GetAwaiter().GetResult();
    private static async Task CheckAsync()
    {
        var paths=new List<string>();string mode="ok";
        HttpClient Client(bool authenticated)=>new(new Handler(req=>
        {
            Check(req.Method==HttpMethod.Get,"richiesta diversa da GET");
            Check(req.RequestUri!.Host=="tageco.test","richiesta a un server diverso");paths.Add(req.RequestUri.PathAndQuery);
            string body;
            if(req.RequestUri.AbsolutePath=="/api/stato")
            {Check(!authenticated,"credenziali nella prova iniziale");body="""{"prodotto":"TAGeCo","https":"https://tageco.test/"}""";}
            else
            {
                Check(authenticated&&req.RequestUri.Scheme=="https","HTTPS o accesso Windows non usato");
                if(mode=="forbidden")return new(HttpStatusCode.Forbidden);
                if(mode=="redirect")return new(HttpStatusCode.Redirect){Headers={Location=new Uri("https://altro.test/")}};
                if(req.RequestUri.AbsolutePath.EndsWith("scelta",StringComparison.Ordinal))
                    body=mode=="absent"?"""{"righe":[{"id":9,"codice":"C26049"}],"altre":false}""":
                        """{"righe":[{"id":9,"codice":"C26049"},{"id":7,"codice":"C26048"}],"altre":false}""";
                else
                {
                    Check(req.RequestUri.AbsolutePath=="/api/commesse/7","scelta della prima riga invece della corrispondenza esatta");
                    body=mode=="wrong"?"""{"codice":"C26049","oggetto":"Altro progetto"}""":
                        """{"codice":"C26048","oggetto":"Camera mortuaria","capocommessa":{"nome":"Giampietro Brienza"},"luogo":"USL Imola","cliente":{"ragioneSociale":"Stylcasa","nomeBreve":"Nome breve"}}""";
                }
            }
            return new(HttpStatusCode.OK){Content=new StringContent(body,Encoding.UTF8,"application/json")};
        }));
        var service=new TaGecoJobService(()=>new Uri("http://tageco.test/"),Client);
        var imported=await service.ImportAsync(" c26048 ");
        Check(imported==new TaGecoJob("C26048","USL Imola — Camera mortuaria","Stylcasa",ManagerName:"Giampietro Brienza"),"campi importati errati o ragione sociale abbreviata");
        Check(paths.Count==3,"richieste inattese");
        foreach(var error in new[]{"absent","forbidden","redirect","wrong"})
        {
            mode=error;bool failed=false;try{await service.ImportAsync("C26048");}catch(InvalidOperationException){failed=true;}
            Check(failed,"risposta non valida accettata: "+error);
        }
        int before=paths.Count;bool invalid=false;try{await service.ImportAsync("C26XXX");}catch(ArgumentException){invalid=true;}
        Check(invalid&&paths.Count==before,"esempio spedito al server come codice valido");
        var vm=new ParapetViewModel(new MemoryFileService(),jobs:new FakeJobs(_=>Task.FromResult(imported)));
        Check(!vm.ImportCommand.CanExecute(null),"pulsante attivo senza codice");
        vm.Job.Text="c26048";vm.Title="Titolo personalizzato";vm.DocumentCode.Text="REL02";
        await vm.ImportJobAsync();
        Check(vm.Job.Text==imported.Code&&vm.ProjectName.Text==imported.Project&&vm.Client.Text==imported.Client,"frontespizio non compilato");
        Check(vm.Title=="Titolo personalizzato"&&vm.DocumentCode.Text=="REL02","dati del documento sostituiti senza fonte");
        vm.Load(ParapetFiles.Read(ParapetFiles.Write(vm.Build())));
        Check(vm.Client.Text=="Stylcasa"&&vm.ProjectName.Text==imported.Project,"dati importati persi nel salvataggio");
        var pending=new TaskCompletionSource<TaGecoJob>();
        var changed=new ParapetViewModel(new MemoryFileService(),jobs:new FakeJobs(_=>pending.Task));
        changed.Job.Text="C26048";changed.ProjectName.Text="Manuale";changed.Client.Text="Cliente manuale";
        var task=changed.ImportJobAsync();Check(changed.Importing&&!changed.ImportCommand.CanExecute(null),"doppia importazione possibile");
        changed.Job.Text="C26049";pending.SetResult(imported);await task;
        Check(changed.Job.Text=="C26049"&&changed.ProjectName.Text=="Manuale"&&changed.Client.Text=="Cliente manuale","risposta obsoleta applicata");
        var failedVm=new ParapetViewModel(new MemoryFileService(),jobs:new FakeJobs(_=>Task.FromException<TaGecoJob>(new HttpRequestException("offline"))));
        failedVm.Job.Text="C26048";failedVm.Client.Text="Conservare";await failedVm.ImportJobAsync();
        Check(failedVm.Client.Text=="Conservare"&&!failedVm.Importing&&failedVm.ImportStatus.Contains("non raggiungibile"),"errore di rete perde i dati");
        await CheckSaveFolders(imported);
        Console.WriteLine("PASS TaGeco: codice esatto, GET, HTTPS, ragione sociale, errori, salvataggio e risposte obsolete");
    }

    /// <summary>Il dialogo annullato non crea file e non riutilizza il percorso di un’altra commessa.</summary>
    private static async Task CheckSaveFolders(TaGecoJob job)
    {
        var root=Directory.CreateTempSubdirectory("TA-calcolo-parapetti-");
        var folders=new ParapetJobFolders(root.FullName);
        var year=root.CreateSubdirectory("2026");
        var manual=year.CreateSubdirectory("C26048 - Commessa");
        var work=manual.CreateSubdirectory("00_LAVORO");
        var mapped=root.CreateSubdirectory("Percorso TaGeco");
        var linked=mapped.CreateSubdirectory("00_LAVORO");
        var other=year.CreateSubdirectory("C260489 - Codice diverso");
        var duplicate=year.CreateSubdirectory("C26049 - Altra commessa");
        try
        {
            var files=new MemoryFileService();
            var vm=new ParapetViewModel(files,jobs:new FakeJobs(_=>Task.FromResult(job with{JobRoot=mapped.FullName})),folders:folders);
            vm.Job.Text=" c26048 ";
            await vm.SaveAsync();
            Check(files.SuggestedDirectory==work.FullName,"cartella su codice inserito manualmente");
            await vm.ImportJobAsync();await vm.SaveAsync();
            Check(files.SuggestedDirectory==linked.FullName,"precedenza del percorso importato");
            vm.Job.Text="C26049";await vm.SaveAsync();
            Check(files.SuggestedDirectory==""&&files.Content.Count==0,"cartella di altra commessa o scrittura senza conferma");
            vm.Job.Text="";await vm.SaveAsync();
            Check(files.SuggestedDirectory is null,"cartella imposta senza commessa");
            duplicate.MoveTo(Path.Combine(year.FullName,"C26048 - Duplicato"));
            Check(await folders.ResolveAsync("C26048",null) is null,"scelta arbitraria fra due commesse");
        }
        finally
        {
            // Si rimuovono soltanto le directory vuote create dalla prova.
            foreach(var dir in new[]{duplicate,other,linked,mapped,work,manual,year,root})dir.Delete();
        }
    }
}
