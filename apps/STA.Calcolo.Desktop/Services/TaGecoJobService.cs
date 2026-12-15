using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
namespace STA.Calcolo.Desktop.Services;

/// <summary>Dati generali del frontespizio, senza accesso a costi o documenti di TaGeco.</summary>
public sealed record TaGecoJob(string Code,string Project,string Client,string? JobRoot=null,string? ManagerName=null);
public interface ITaGecoJobService
{
    Task<TaGecoJob> ImportAsync(string code,CancellationToken token=default);
}

/// <summary>Lettura delle API TaGeco con l'account Windows e il server già configurato in GeCa.
/// Nessuna scrittura sul gestionale; i reindirizzamenti automatici sono disabilitati.</summary>
public sealed class TaGecoJobService(Func<Uri>? server=null,Func<bool,HttpClient>? clientFactory=null):ITaGecoJobService
{
    private static readonly JsonSerializerOptions JsonOptions=new(JsonSerializerDefaults.Web){ReadCommentHandling=JsonCommentHandling.Skip,AllowTrailingCommas=true};
    public static bool ValidCode(string? code)=>Regex.IsMatch(code?.Trim()??"",@"^[CG][0-9]{5}$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static HttpClient CreateClient(bool authenticated)
    {
        var client=new HttpClient(new HttpClientHandler{UseDefaultCredentials=authenticated,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(15)};
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        return client;
    }
    public async Task<TaGecoJob> ImportAsync(string code,CancellationToken token=default)
    {
        code=code.Trim().ToUpperInvariant();
        if(!ValidCode(code))throw new ArgumentException("Inserire un codice commessa completo, ad esempio C26048.");
        var address=(server??ConfiguredServer)();
        using var probe=(clientFactory??CreateClient)(false);
        var status=await GetAsync<ServerStatus>(probe,new(address,"api/stato"),token).ConfigureAwait(false);
        if(status.Prodotto!="TAGeCo")throw new InvalidOperationException("Il server configurato non risponde come TaGeco. Controllare le impostazioni di GeCa.");
        // Il passaggio a HTTPS è quello annunciato da GeCa: stesso nome o suo nome completo, mai un altro server.
        if(address.Scheme=="http"&&Uri.TryCreate(status.Https,UriKind.Absolute,out var secure)&&secure.Scheme=="https"&&
            secure.UserInfo==""&&secure.Query==""&&secure.Fragment==""&&
            (secure.Host.Equals(address.Host,StringComparison.OrdinalIgnoreCase)||!address.Host.Contains('.')&&secure.Host.StartsWith(address.Host+".",StringComparison.OrdinalIgnoreCase)))
            address=new Uri(secure.GetLeftPart(UriPartial.Authority)+address.AbsolutePath);
        using var client=(clientFactory??CreateClient)(true);
        var choices=await GetAsync<JobChoices>(client,new(address,"api/commesse/scelta?cerca="+Uri.EscapeDataString(code)+"&stato=tutte&tipi=Commessa,Gara&prendi=50"),token).ConfigureAwait(false);
        var exact=(choices.Righe??[]).Where(j=>string.Equals(j.Codice,code,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(exact.Length!=1)throw new InvalidOperationException(exact.Length>1?"Codice commessa ambiguo in TaGeco.":choices.Altre?
            "La ricerca TaGeco restituisce troppi risultati: impossibile identificare la commessa con certezza.":$"Commessa {code} non trovata in TaGeco.");
        var detail=await GetAsync<JobDetails>(client,new(address,"api/commesse/"+exact[0].Id),token).ConfigureAwait(false);
        if(!string.Equals(detail.Codice,code,StringComparison.OrdinalIgnoreCase)||string.IsNullOrWhiteSpace(detail.Oggetto))
            throw new InvalidOperationException("La scheda TaGeco non contiene i dati attesi della commessa.");
        var project=string.Join(" — ",new[]{detail.Luogo,detail.Oggetto}.Where(s=>!string.IsNullOrWhiteSpace(s)).Select(s=>s!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase));
        // Il percorso proviene solo dalla scheda letta dal server e non viene serializzato nel progetto.
        return new(code,project,detail.Cliente?.RagioneSociale?.Trim()??"",detail.Cartella?.Percorso,detail.Capocommessa?.Nome);
    }
    private static async Task<T> GetAsync<T>(HttpClient client,Uri address,CancellationToken token)
    {
        using var response=await client.GetAsync(address,token).ConfigureAwait(false);
        if(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new InvalidOperationException("Accesso a TaGeco non consentito con l'account Windows corrente. Verificare l'accesso dalla rete dello studio.");
        if(response.StatusCode==HttpStatusCode.NotFound)throw new InvalidOperationException("Commessa o funzione di importazione non disponibile in TaGeco.");
        if((int)response.StatusCode is >=300 and <400)throw new InvalidOperationException("TaGeco richiede un altro indirizzo o l'accesso interattivo. Verificare il collegamento in GeCa.");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions,token).ConfigureAwait(false)??throw new InvalidOperationException("Risposta TaGeco vuota.");
    }
    /// <summary>Stessa precedenza di GeCa: impostazione personale, installazione macchina, vecchio file utente.</summary>
    public static Uri ConfiguredServer()
    {
        string userFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TAGeCo","GeCa");
        using var machine=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry64);
        using var key=machine.OpenSubKey(@"SOFTWARE\TAGeCo\GeCa");
        var installed=key?.GetValue("IndirizzoServer") as string;
        if(string.IsNullOrWhiteSpace(installed))installed=ReadSettings(Path.Combine(userFolder,"geca.json"))?.IndirizzoServer;
        var personal=ReadSettings(Path.Combine(userFolder,"impostazioni.json"));
        var value=string.IsNullOrWhiteSpace(personal?.IndirizzoServer)?installed:personal.IndirizzoServer;
        if(!Uri.TryCreate(value?.Trim(),UriKind.Absolute,out var uri)||uri.Scheme is not ("http" or "https")||uri.UserInfo!=""||uri.Query!=""||uri.Fragment!="")
            throw new InvalidOperationException("Server TaGeco non configurato. Installare o configurare GeCa su questo PC.");
        // Le credenziali seguono il server installato o un server personale già ammesso da GeCa.
        bool installedHost=Uri.TryCreate(installed,UriKind.Absolute,out var original)&&
            (original.Host.Equals(uri.Host,StringComparison.OrdinalIgnoreCase)||!original.Host.Contains('.')&&uri.Host.StartsWith(original.Host+".",StringComparison.OrdinalIgnoreCase));
        if(!installedHost&&!LocalHost(uri.Host)&&!string.Equals(personal?.AccessoAutomaticoConfermato,uri.Host,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Confermare l'accesso automatico al server nelle impostazioni di GeCa.");
        return new Uri(uri.GetLeftPart(UriPartial.Path).TrimEnd('/')+"/");
    }
    private static bool LocalHost(string host)
    {
        // Prima gli indirizzi numerici: un IPv6 pubblico non è un nome breve della rete locale.
        if(IPAddress.TryParse(host,out var ip))
        {
            var b=ip.GetAddressBytes();
            return IPAddress.IsLoopback(ip)||ip.IsIPv6LinkLocal||b.Length==16&&(b[0]&0xfe)==0xfc||
                b.Length==4&&(b[0]==10||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31);
        }
        if(!host.Contains('.'))return true;
        string domain=IPGlobalProperties.GetIPGlobalProperties().DomainName;
        return domain.Length>0&&host.EndsWith("."+domain,StringComparison.OrdinalIgnoreCase);
    }
    private static Settings? ReadSettings(string path)=>File.Exists(path)?JsonSerializer.Deserialize<Settings>(File.ReadAllText(path),JsonOptions):null;
    private sealed record Settings(string? IndirizzoServer,string? AccessoAutomaticoConfermato);
    private sealed record ServerStatus(string? Prodotto,string? Https);
    private sealed record JobChoice(int Id,string? Codice);
    private sealed record JobChoices(JobChoice[]? Righe,bool Altre);
    private sealed record ClientDetails(string? RagioneSociale);
    private sealed record JobFolder(string? Percorso);
    private sealed record JobManager(string? Nome);
    private sealed record JobDetails(string? Codice,string? Oggetto,string? Luogo,ClientDetails? Cliente,JobFolder? Cartella,JobManager? Capocommessa);
}
