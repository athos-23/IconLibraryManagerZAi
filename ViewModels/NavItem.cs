namespace IconLibraryManager.ViewModels;

/// <summary>Voce del menu di navigazione laterale.</summary>
public sealed class NavItem
{
    public string Title { get; }
    public object ViewModel { get; }

    public NavItem(string title, object viewModel)
    {
        Title = title;
        ViewModel = viewModel;
    }
}
