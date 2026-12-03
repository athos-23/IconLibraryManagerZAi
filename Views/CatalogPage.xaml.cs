using System.Windows.Controls;
using System.Windows.Input;
using IconLibraryManager.ViewModels;

namespace IconLibraryManager.Views;

/// <summary>Catalogo: griglia delle icone con ricerca, filtri e operazioni.</summary>
public partial class CatalogPage : UserControl
{
    public CatalogPage()
    {
        InitializeComponent();
    }

    private void Lista_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is CatalogViewModel vm && ListaIcone.SelectedItem is IconViewModel item)
            vm.ApriDettaglio(item);
    }
}
