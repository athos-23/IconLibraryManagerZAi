using System.Windows;
using System.Windows.Controls;
using IconLibraryManager.ViewModels;

namespace IconLibraryManager.Views;

/// <summary>Importazione: drag &amp; drop e selezione file/cartelle.</summary>
public partial class ImportPage : UserControl
{
    public ImportPage()
    {
        InitializeComponent();
    }

    private void Zona_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void Zona_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && DataContext is ImportViewModel vm)
            vm.ImportaPercorsi(files);
        e.Handled = true;
    }
}
