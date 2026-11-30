using STA.Calcolo.Desktop.Infrastructure;
using STA.Muratura.Core;
using STA.Profilati.Core;
namespace STA.Calcolo.Desktop.ViewModels;

/// <summary>Dati dell'anteprima di sezione, indipendenti da WPF. Lo spessore murario è solo grafico.</summary>
public sealed record FramePreview(SteelProfile Profile,int Count,bool SideBySide,FrameSection Section)
{
    public double WallThicknessMm=>Profile.B+10;
    public string Caption=>SideBySide?$"{Count} × {Profile.Id} · affiancati a contatto":$"{Profile.Id} · {Count} profili indipendenti per colonna";
    public string Values=>$"J colonna = {Section.J:N2} cm⁴ · W colonna = {Section.W:N2} cm³";
}

public sealed class FrameViewModel : ObservableObject
{
    private readonly MasonryFieldsViewModel editor;
    private string label="Cerchiatura";
    public string Label {get=>label;set=>Set(ref label,value);}
    public IReadOnlyList<ModuleFieldViewModel> Fields=>editor.Fields;
    public IReadOnlyDictionary<string,ModuleFieldViewModel> ByKey=>editor.ByKey;
    public SteelProfileViewModel Profile {get;}
    public bool Enabled {get=>ByKey["Enabled"].Value=="Sì";set=>ByKey["Enabled"].Value=value?"Sì":"No";}
    public bool SideBySide {get=>ByKey["SideBySide"].Value=="Sì";set=>ByKey["SideBySide"].Value=value?"Sì":"No";}
    public FramePreview? Preview {get;private set;}
    public string PreviewError {get;private set;}="";
    public IReadOnlyList<ProfileProposal> Proposals {get;private set;}=[];
    private ProfileProposal? selected;
    public ProfileProposal? SelectedProposal {get=>selected;set{Set(ref selected,value);UseProfileCommand.Refresh();}}
    public RelayCommand DesignCommand {get;}
    public RelayCommand UseProfileCommand {get;}
    public FrameViewModel(FrameInput model,Func<(StateResult Before,StateResult After)> states,Action calculate,Action<string> status)
    {
        editor=new(model,[("Enabled","Includi cerchiatura",["No","Sì"]),("Profile","Profilo OPPO",ProfileCatalog.All.Select(x=>x.Id).ToArray()),("H","Altezza telaio [cm]",null),("NColumns","Numero colonne",null),("NProfiles","Profili per colonna",null),("SideBySide","Profili affiancati",["No","Sì"]),("E","E acciaio [daN/cm²]",null),("Fy","fyk [MPa]",["235","275","355"]),("Gamma","γM0",null),("Portal","Schema del portale",["Chiuso","Aperto"])]);
        Profile=new(ByKey["Profile"]);
        DesignCommand=new(()=>{try{calculate();var pair=states();Proposals=FrameCalculator.Design(Build(),pair.Before,pair.After);Changed(nameof(Proposals));status("Ricerca completata considerando le altre cerchiature attive: selezionare una proposta disponibile.");}catch(Exception e){ClearProposals();status(e.Message);}});
        UseProfileCommand=new(()=>{var id=SelectedProposal!.Candidate!.Profile.Id;Profile.SelectedId=id;calculate();},()=>SelectedProposal?.Candidate!=null);
        editor.PropertyChanged+=(_,_)=>{RefreshPreview();Changed(nameof(Fields));Changed(nameof(Enabled));Changed(nameof(SideBySide));};
        RefreshPreview();
    }
    // Input incompleti cancellano il disegno, evitando di mostrare una configurazione precedente.
    private void RefreshPreview()
    {
        Preview=null;PreviewError="";
        try
        {
            var p=Profile.Model??throw new ArgumentException("Selezionare un profilo del catalogo.");
            if(!int.TryParse(ByKey["NProfiles"].Value,out int count))throw new ArgumentException("Inserire un numero intero di profili.");
            var section=FrameSection.Calculate(p,count,SideBySide);
            Preview=new(p,count,SideBySide,section);
        }
        catch(ArgumentException e){PreviewError=e.Message;}
        Changed(nameof(Preview));Changed(nameof(PreviewError));
    }
    public void ClearProposals(){if(Proposals.Count==0&&selected==null)return;Proposals=[];selected=null;Changed(nameof(Proposals));Changed(nameof(SelectedProposal));UseProfileCommand.Refresh();}
    public FrameInput Build(){var model=new FrameInput();editor.Apply(model);return model;}
}
