using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using IconLibraryManager.Services;
using IconLibraryManager.Views;

namespace IconLibraryManager.ViewModels;

/// <summary>
/// Sezione Catalogo: visualizzazione a griglia con anteprime, ricerca per nome,
/// ordinamento, filtri per formato, selezione multipla, dettagli, sostituzione ed eliminazione.
/// </summary>
public sealed class CatalogViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private readonly List<IconViewModel> _all = new();

    public ObservableCollection<IconViewModel> Icons { get; } = new();

    private string _searchText = "";
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
                ApplyFilter();
        }
    }

    public string[] FiltriFormato { get; } = { "Tutti i formati", "ICO", "PNG", "SVG" };
    private string _filtroFormato = "Tutti i formati";
    public string FiltroFormato
    {
        get => _filtroFormato;
        set
        {
            if (SetProperty(ref _filtroFormato, value))
                ApplyFilter();
        }
    }

    public string[] Ordinamenti { get; } =
        { "Nome (A-Z)", "Nome (Z-A)", "Più recenti", "Meno recenti", "Dimensione (decrescente)" };
    private string _ordinamento = "Nome (A-Z)";
    public string Ordinamento
    {
        get => _ordinamento;
        set
        {
            if (SetProperty(ref _ordinamento, value))
                ApplyFilter();
        }
    }

    private int _selezionate;
    public int Selezionate
    {
        get => _selezionate;
        private set
        {
            if (SetProperty(ref _selezionate, value))
                OnPropertyChanged(nameof(RiepilogoSelezione));
        }
    }

    public string RiepilogoSelezione => Selezionate == 0 ? "" : $"{Selezionate} selezionata/e";

    private string _infoLibreria = "";
    public string InfoLibreria
    {
        get => _infoLibreria;
        private set => SetProperty(ref _infoLibreria, value);
    }

    public bool HasIcons => _all.Count > 0;

    public RelayCommand SelezionaTuttoCommand { get; }
    public RelayCommand DeselezionaTuttoCommand { get; }
    public RelayCommand EliminaSelezionateCommand { get; }
    public RelayCommand ApriDettaglioCommand { get; }
    public RelayCommand AggiornaCommand { get; }
    public RelayCommand GeneraIclCommand { get; }

    public CatalogViewModel(MainViewModel main)
    {
        _main = main;
        SelezionaTuttoCommand = new RelayCommand(_ => { foreach (var i in Icons) i.IsSelected = true; });
        DeselezionaTuttoCommand = new RelayCommand(_ => { foreach (var i in Icons) i.IsSelected = false; });
        EliminaSelezionateCommand = new RelayCommand(_ => EliminaSelezionate(), _ => Selezionate > 0);
        ApriDettaglioCommand = new RelayCommand(p => ApriDettaglio(p as IconViewModel));
        AggiornaCommand = new RelayCommand(_ => Refresh());
        GeneraIclCommand = new RelayCommand(_ => GeneraIcl(), _ => _main.CurrentLibrary is not null);
    }

    /// <summary>Ricarica le icone della libreria corrente.</summary>
    public void Refresh()
    {
        foreach (var vm in _all)
            vm.PropertyChanged -= OnIconPropertyChanged;
        _all.Clear();

        var lib = _main.CurrentLibrary;
        if (lib is not null)
        {
            foreach (var icon in lib.Icons)
            {
                var vm = new IconViewModel(lib, icon);
                vm.PropertyChanged += OnIconPropertyChanged;
                _all.Add(vm);
            }
        }

        InfoLibreria = lib is null
            ? "Nessuna libreria selezionata"
            : $"{lib.Icons.Count} icone in \"{lib.Name}\"";
        OnPropertyChanged(nameof(HasIcons));
        ApplyFilter();
    }

    private void OnIconPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IconViewModel.IsSelected))
            Selezionate = Icons.Count(i => i.IsSelected);
    }

    /// <summary>Applica ricerca, filtro per formato e ordinamento.</summary>
    private void ApplyFilter()
    {
        IEnumerable<IconViewModel> query = _all;
        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            query = query.Where(i =>
                i.Icon.DisplayName.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                i.Icon.OriginalName.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
        }
        if (FiltroFormato != "Tutti i formati")
        {
            query = query.Where(i =>
                string.Equals(i.Icon.OriginalFormat, FiltroFormato, StringComparison.OrdinalIgnoreCase));
        }
        query = Ordinamento switch
        {
            "Nome (Z-A)" => query.OrderByDescending(i => i.Icon.DisplayName, StringComparer.OrdinalIgnoreCase),
            "Più recenti" => query.OrderByDescending(i => i.Icon.ImportDate),
            "Meno recenti" => query.OrderBy(i => i.Icon.ImportDate),
            "Dimensione (decrescente)" => query.OrderByDescending(i => i.Icon.FileSize),
            _ => query.OrderBy(i => i.Icon.DisplayName, StringComparer.OrdinalIgnoreCase),
        };

        Icons.Clear();
        foreach (var vm in query)
            Icons.Add(vm);
        Selezionate = 0;
    }

    private void EliminaSelezionate()
    {
        var lib = _main.CurrentLibrary;
        if (lib is null)
            return;
        var targets = Icons.Where(i => i.IsSelected).Select(i => i.Icon).ToList();
        if (targets.Count == 0)
            return;
        if (!Dialogs.Confirm($"Eliminare {targets.Count} icona/e dal catalogo?\nGli originali verranno conservati nel Cestino della libreria."))
            return;

        try
        {
            if (_main.Settings.AutoBackup)
                _main.BackupService.CreateBackup(lib, $"Eliminazione di {targets.Count} icone");
            foreach (var icon in targets)
                CatalogService.DeleteIcon(lib, icon);
            IconLibraryBuilder.WriteLibraryIcl(lib);
            _main.NotifyLibraryChanged();
            Dialogs.Info("Icone eliminate. Gli originali sono stati conservati nel Cestino.");
        }
        catch (Exception ex)
        {
            Dialogs.Alert("Errore durante l'eliminazione: " + ex.Message);
        }
    }

    /// <summary>Apre la finestra di dettaglio di un'icona (anteprime a più dimensioni, rinomina, sostituzione).</summary>
    public void ApriDettaglio(IconViewModel? item)
    {
        if (item is null || _main.CurrentLibrary is null)
            return;

        var detailVm = new IconDetailViewModel(_main, item);
        var window = new IconDetailWindow { DataContext = detailVm, Owner = Application.Current.MainWindow };
        detailVm.PrepareClose(() => window.Close());
        window.ShowDialog();
        Refresh();
    }

    private void GeneraIcl()
    {
        var lib = _main.CurrentLibrary;
        if (lib is null)
            return;
        try
        {
            IconLibraryBuilder.WriteLibraryIcl(lib);
            Dialogs.Info("File .icl aggiornato:\n" + lib.IclPath);
        }
        catch (Exception ex)
        {
            Dialogs.Alert("Errore durante la generazione del file .icl: " + ex.Message);
        }
    }
}
