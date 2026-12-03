using System.Collections.ObjectModel;
using System.Windows.Input;
using IconLibraryManager.Models;
using IconLibraryManager.Services;

namespace IconLibraryManager.ViewModels;

/// <summary>
/// ViewModel principale: navigazione tra le sezioni, libreria corrente,
/// caricamento delle librerie e gestione del tema.
/// </summary>
public sealed class MainViewModel : ObservableObject
{
    public SettingsService SettingsService { get; }
    public BackupService BackupService { get; }
    public AppSettings Settings => SettingsService.Current;

    public ObservableCollection<IconLibrary> Libraries { get; } = new();
    public ObservableCollection<NavItem> NavItems { get; } = new();

    public HomeViewModel Home { get; }
    public LibrariesViewModel LibrariesVm { get; }
    public CatalogViewModel CatalogVm { get; }
    public ImportViewModel ImportVm { get; }
    public BackupViewModel BackupVm { get; }
    public SettingsViewModel SettingsVm { get; }

    private IconLibrary? _currentLibrary;
    public IconLibrary? CurrentLibrary
    {
        get => _currentLibrary;
        set
        {
            if (SetProperty(ref _currentLibrary, value))
            {
                Settings.LastOpenedLibrary = value?.Id ?? "";
                SettingsService.Save();
                OnCurrentLibraryChanged();
            }
        }
    }

    private NavItem? _selectedNavItem;
    public NavItem? SelectedNavItem
    {
        get => _selectedNavItem;
        set
        {
            if (SetProperty(ref _selectedNavItem, value) && value is not null)
                CurrentPage = value.ViewModel;
        }
    }

    private object? _currentPage;
    public object? CurrentPage
    {
        get => _currentPage;
        private set => SetProperty(ref _currentPage, value);
    }

    public string Titolo => CurrentLibrary is null
        ? "Icon Library Manager"
        : $"Icon Library Manager — {CurrentLibrary.Name}";

    public string LibreriaCorrenteLabel => CurrentLibrary is null
        ? "Nessuna libreria selezionata"
        : $"Libreria: {CurrentLibrary.Name}";

    public string TemaLabel => $"Tema: {Settings.Theme}";

    public RelayCommand CambiaTemaCommand { get; }

    public MainViewModel()
    {
        SettingsService = new SettingsService();
        BackupService = new BackupService(Settings);

        Home = new HomeViewModel(this);
        LibrariesVm = new LibrariesViewModel(this);
        CatalogVm = new CatalogViewModel(this);
        ImportVm = new ImportViewModel(this);
        BackupVm = new BackupViewModel(this);
        SettingsVm = new SettingsViewModel(this);

        NavItems.Add(new NavItem("Home", Home));
        NavItems.Add(new NavItem("Librerie", LibrariesVm));
        NavItems.Add(new NavItem("Catalogo", CatalogVm));
        NavItems.Add(new NavItem("Importazione", ImportVm));
        NavItems.Add(new NavItem("Backup", BackupVm));
        NavItems.Add(new NavItem("Impostazioni", SettingsVm));
        SelectedNavItem = NavItems[0];

        CambiaTemaCommand = new RelayCommand(_ => ToggleTheme());

        LoadLibraries();
        var last = Libraries.FirstOrDefault(l => l.Id == Settings.LastOpenedLibrary) ?? Libraries.FirstOrDefault();
        if (last is not null)
            CurrentLibrary = last;
        ApplyTheme();
    }

    /// <summary>Ricarica l'elenco delle librerie dalla cartella dati.</summary>
    public void LoadLibraries()
    {
        string selectedId = CurrentLibrary?.Id ?? "";
        Libraries.Clear();
        foreach (var lib in CatalogService.LoadAllLibraries())
            Libraries.Add(lib);

        var toSelect = Libraries.FirstOrDefault(l => l.Id == selectedId);
        if (toSelect is not null && !ReferenceEquals(toSelect, CurrentLibrary))
            CurrentLibrary = toSelect;
        Home.Refresh();
    }

    /// <summary>Notifica a tutte le sezioni che la libreria corrente è stata modificata.</summary>
    public void NotifyLibraryChanged()
    {
        OnPropertyChanged(nameof(LibreriaCorrenteLabel));
        OnPropertyChanged(nameof(Titolo));
        Home.Refresh();
        LibrariesVm.Refresh();
        CatalogVm.Refresh();
        BackupVm.Refresh();
        ImportVm.Refresh();
    }

    public void ToggleTheme()
    {
        Settings.Theme = Settings.Theme == "Scuro" ? "Chiaro" : "Scuro";
        SettingsService.Save();
        ApplyTheme();
    }

    public void ApplyTheme()
    {
        ThemeManager.Apply(Settings.Theme);
        OnPropertyChanged(nameof(TemaLabel));
        OnPropertyChanged(nameof(TemaAttuale));
    }

    public string TemaAttuale => Settings.Theme;

    private void OnCurrentLibraryChanged() => NotifyLibraryChanged();
}
