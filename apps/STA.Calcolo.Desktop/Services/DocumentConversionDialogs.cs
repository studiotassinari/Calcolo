using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Windows;
namespace STA.Calcolo.Desktop.Services;

/// <summary>Dialoghi Windows confinati al servizio, fuori dal ViewModel.</summary>
public sealed class DocumentConversionDialogs : IDocumentConversionDialogs
{
    public string? Open()
    {
        var dialog = new OpenFileDialog { Title = "Scegli il documento originale", Filter = "Documenti RTF e Word|*.rtf;*.docx;*.doc", CheckFileExists = true };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
    public string? Save(string proposed)
    {
        var dialog = new SaveFileDialog { Title = "Dove salvare il DOCX", Filter = "Documento Word|*.docx", DefaultExt = ".docx", AddExtension = true,
            FileName = Path.GetFileName(proposed), InitialDirectory = Path.GetDirectoryName(proposed), OverwritePrompt = false };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
    public bool ConfirmOverwrite(string path) => MessageBox.Show("Il file esiste già. Sostituirlo?\n\n" + path, "Salvataggio DOCX", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    public void OpenFolder(string path) => Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true, Arguments = "/select,\"" + path + "\"" });
}
