using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using STA.Calcolo.Desktop.ViewModels;

namespace STA.Calcolo.Desktop.Controls;

/// <summary>Griglia WPF con intestazioni bloccate e colonne generate dagli spessori effettivi.
/// La vista gestisce solo l'impaginazione, i valori e i comandi provengono dal ViewModel.</summary>
public sealed class ParapetCatalogGrid : DataGrid
{
    public static readonly DependencyProperty MatrixProperty=DependencyProperty.Register(nameof(Matrix),
        typeof(CatalogMatrix),typeof(ParapetCatalogGrid),new PropertyMetadata(null,
            (sender,e)=>((ParapetCatalogGrid)sender).SetMatrix((CatalogMatrix?)e.NewValue)));
    public CatalogMatrix? Matrix {get=>(CatalogMatrix?)GetValue(MatrixProperty);set=>SetValue(MatrixProperty,value);}

    private void SetMatrix(CatalogMatrix? matrix)
    {
        ItemsSource=null;FrozenColumnCount=0;Columns.Clear();
        if(matrix==null)return;
        var label=new Style(typeof(TextBlock));
        label.Setters.Add(new Setter(TextBlock.TextAlignmentProperty,TextAlignment.Center));
        label.Setters.Add(new Setter(VerticalAlignmentProperty,VerticalAlignment.Center));
        label.Setters.Add(new Setter(TextBlock.FontWeightProperty,FontWeights.SemiBold));
        Columns.Add(new DataGridTextColumn{Header=matrix.Dimension+" [mm]",Width=96,Binding=new Binding(nameof(CatalogRow.Size)),ElementStyle=label});
        for(int i=0;i<matrix.Thicknesses.Length;i++)
            Columns.Add(new ThicknessColumn(i){Header=matrix.Thicknesses[i],Width=55});
        FrozenColumnCount=1;
        ItemsSource=matrix.Rows;
        // Se il filtro mantiene la selezione, rendere visibili sia la dimensione sia lo spessore scelto.
        var selected=matrix.Rows.FirstOrDefault(r=>r.Cells.Any(c=>c?.IsSelected==true));
        if(selected!=null)ScrollIntoView(selected,Columns[1+Array.FindIndex(selected.Cells,c=>c?.IsSelected==true)]);
        else if(matrix.Rows.Length>0)ScrollIntoView(matrix.Rows[0],Columns[1]);
    }

    /// <summary>Il binding puntuale viene aggiornato da WPF quando riutilizza la riga durante lo scorrimento.</summary>
    private sealed class ThicknessColumn(int index):DataGridColumn
    {
        protected override FrameworkElement GenerateElement(DataGridCell cell,object dataItem)
        {
            var presenter=new ContentPresenter();
            presenter.SetBinding(ContentPresenter.ContentProperty,new Binding($"Cells[{index}]"));
            return presenter;
        }

        protected override FrameworkElement GenerateEditingElement(DataGridCell cell,object dataItem)=>GenerateElement(cell,dataItem);
    }
}
