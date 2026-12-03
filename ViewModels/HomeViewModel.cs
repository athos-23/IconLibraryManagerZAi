using System.Windows.Input;

namespace IconLibraryManager.ViewModels;

/// <summary>Home: statistiche riassuntive e azioni rapide.</summary>
public sealed class HomeViewModel : ObservableObject
{
    private readonly MainViewModel _main;

    public RelayCommand VaiLibrerieCommand { get; }
    public RelayCommand VaiCatalogoCommand { get; }
    public RelayCommand VaiImportazioneCommand { get; }
    public RelayCommand NuovaLibreriaCommand { get; }

    private int _numeroLibrerie;
    public int NumeroLibrerie
    {
        get => _numeroLibrerie;
        private set => SetProperty(ref _numeroLibrerie, value);
    }

    private int _numeroIconeTotali;
    public int NumeroIconeTotali
    {
        get => _numeroIconeTotali;
        private set => SetProperty(ref _numeroIconeTotali, value);
    }

    public string NomeLibreriaCorrente => _main.CurrentLibrary?.Name ?? "Nessuna libreria";
    public string DescrizioneLibreriaCorrente => _main.CurrentLibrary?.Description ?? "";
    public int IconeLibreriaCorrente => _main.CurrentLibrary?.Icons.Count ?? 0;
    public bool HasLibreria => _main.CurrentLibrary is not null;

    public HomeViewModel(MainViewModel main)
    {
        _main = main;
        VaiLibrerieCommand = new RelayCommand(_ => _main.SelectedNavItem = _main.NavItems[1]);
        VaiCatalogoCommand = new RelayCommand(_ => _main.SelectedNavItem = _main.NavItems[2]);
        VaiImportazioneCommand = new RelayCommand(_ => _main.SelectedNavItem = _main.NavItems[3]);
        NuovaLibreriaCommand = new RelayCommand(_ => _main.LibrariesVm.NuovaLibreria());
        Refresh();
    }

    public void Refresh()
    {
        NumeroLibrerie = _main.Libraries.Count;
        NumeroIconeTotali = _main.Libraries.Sum(l => l.Icons.Count);
        OnPropertyChanged(nameof(NomeLibreriaCorrente));
        OnPropertyChanged(nameof(DescrizioneLibreriaCorrente));
        OnPropertyChanged(nameof(IconeLibreriaCorrente));
        OnPropertyChanged(nameof(HasLibreria));
    }
}
