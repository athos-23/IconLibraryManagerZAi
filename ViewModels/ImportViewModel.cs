using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using IconLibraryManager.Services;
using IconLibraryManager.Views;

namespace IconLibraryManager.ViewModels;

/// <summary>
/// Sezione Importazione: drag &amp; drop, selezione di file multipli o intere cartelle,
/// registro dettagliato dell'esito con rilevamento dei duplicati e dei file non validi.
/// </summary>
public sealed class ImportViewModel : ObservableObject
{
    private readonly MainViewModel _main;

    public ObservableCollection<string> Log { get; } = new();

    private string _riepilogo = "";
    public string Riepilogo
    {
        get => _riepilogo;
        private set
        {
            if (SetProperty(ref _riepilogo, value))
                OnPropertyChanged(nameof(HasRiepilogo));
        }
    }

    public bool HasRiepilogo => !string.IsNullOrEmpty(_riepilogo);

    public bool HasLibreria => _main.CurrentLibrary is not null;
    public string LibreriaLabel => _main.LibreriaCorrenteLabel;

    public RelayCommand ImportaFilesCommand { get; }
    public RelayCommand ImportaCartellaCommand { get; }
    public RelayCommand PulisciLogCommand { get; }

    public ImportViewModel(MainViewModel main)
    {
        _main = main;
        ImportaFilesCommand = new RelayCommand(_ => ImportaFiles());
        ImportaCartellaCommand = new RelayCommand(_ => ImportaCartella());
        PulisciLogCommand = new RelayCommand(_ => Log.Clear());
    }

    private void ImportaFiles()
    {
        if (_main.CurrentLibrary is null)
        {
            Dialogs.Alert("Seleziona o crea prima una libreria dalla sezione Librerie.");
            return;
        }
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Importa icone",
            Filter = "Immagini supportate (*.ico;*.png;*.svg)|*.ico;*.png;*.svg|Tutti i file (*.*)|*.*",
            Multiselect = true,
        };
        if (dialog.ShowDialog() == true)
            ImportaPercorsi(dialog.FileNames);
    }

    private void ImportaCartella()
    {
        if (_main.CurrentLibrary is null)
        {
            Dialogs.Alert("Seleziona o crea prima una libreria dalla sezione Librerie.");
            return;
        }
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Importa cartella di icone" };
        if (dialog.ShowDialog() == true)
            ImportaPercorsi(new[] { dialog.FolderName });
    }

    /// <summary>Importa file o cartelle (usato anche dal drag &amp; drop).</summary>
    public void ImportaPercorsi(IEnumerable<string> paths)
    {
        var lib = _main.CurrentLibrary;
        if (lib is null)
        {
            Dialogs.Alert("Seleziona o crea prima una libreria dalla sezione Librerie.");
            return;
        }

        Log.Add($"--- Importazione avviata ({DateTime.Now:HH:mm:ss}) ---");
        try
        {
            var result = IconImporter.ImportPaths(lib, paths, _main.Settings, _main.BackupService);

            foreach (var item in result.Imported)
                Log.Add($"[OK] {item.OriginalName} → {item.AvailableSizes.Count} risoluzioni ({string.Join(", ", item.AvailableSizes)})");
            foreach (string dup in result.Duplicates)
                Log.Add($"[DUPLICATO] {Path.GetFileName(dup)} ignorato");
            foreach (var err in result.Errors)
                Log.Add($"[ERRORE] {Path.GetFileName(err.FilePath)}: {err.Reason}");

            Riepilogo = $"{result.Imported.Count} importate, {result.Duplicates.Count} duplicati, {result.Errors.Count} errori";
            Log.Add($"--- Completata: {Riepilogo} ---");
            _main.NotifyLibraryChanged();
        }
        catch (Exception ex)
        {
            Log.Add("[ERRORE] " + ex.Message);
            Dialogs.Alert("Errore durante l'importazione: " + ex.Message);
        }
        Refresh();
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(HasLibreria));
        OnPropertyChanged(nameof(LibreriaLabel));
    }
}
