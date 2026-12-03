using System.Windows.Input;
using IconLibraryManager.Models;
using IconLibraryManager.Services;
using IconLibraryManager.Views;

namespace IconLibraryManager.ViewModels;

/// <summary>
/// Sezione Librerie: creazione, rinomina, duplicazione, eliminazione, apertura,
/// esportazione, importazione e generazione manuale del file .icl.
/// </summary>
public sealed class LibrariesViewModel : ObservableObject
{
    private readonly MainViewModel _main;

    private IconLibrary? _selectedLibrary;
    public IconLibrary? SelectedLibrary
    {
        get => _selectedLibrary;
        set => SetProperty(ref _selectedLibrary, value);
    }

    public bool HasLibreriaCorrente => _main.CurrentLibrary is not null;
    public string InfoCorrente => _main.LibreriaCorrenteLabel;

    public RelayCommand NuovaCommand { get; }
    public RelayCommand RinominaCommand { get; }
    public RelayCommand DuplicaCommand { get; }
    public RelayCommand EliminaCommand { get; }
    public RelayCommand ApriCommand { get; }
    public RelayCommand EsportaCommand { get; }
    public RelayCommand ImportaCommand { get; }
    public RelayCommand GeneraIclCommand { get; }
    public RelayCommand ApriCartellaCommand { get; }

    public LibrariesViewModel(MainViewModel main)
    {
        _main = main;
        NuovaCommand = new RelayCommand(_ => NuovaLibreria());
        RinominaCommand = new RelayCommand(_ => Rinomina(), _ => SelectedLibrary is not null);
        DuplicaCommand = new RelayCommand(_ => Duplica(), _ => SelectedLibrary is not null);
        EliminaCommand = new RelayCommand(_ => Elimina(), _ => SelectedLibrary is not null);
        ApriCommand = new RelayCommand(_ => _main.CurrentLibrary = SelectedLibrary, _ => SelectedLibrary is not null);
        EsportaCommand = new RelayCommand(_ => Esporta(), _ => SelectedLibrary is not null);
        ImportaCommand = new RelayCommand(_ => Importa());
        GeneraIclCommand = new RelayCommand(_ => GeneraIcl(), _ => SelectedLibrary is not null);
        ApriCartellaCommand = new RelayCommand(_ => ApriCartella(), _ => SelectedLibrary is not null);
    }

    public void NuovaLibreria()
    {
        string? name = Dialogs.AskText("Nuova libreria", "Nome della libreria:", "Nuova libreria");
        if (string.IsNullOrWhiteSpace(name))
            return;
        string desc = Dialogs.AskText("Nuova libreria", "Descrizione (facoltativa):", "") ?? "";

        try
        {
            var lib = CatalogService.CreateLibrary(name, desc);
            _main.LoadLibraries();
            _main.CurrentLibrary = _main.Libraries.FirstOrDefault(l => l.Id == lib.Id) ?? _main.CurrentLibrary;
            Dialogs.Info($"Libreria \"{lib.Name}\" creata correttamente.");
        }
        catch (Exception ex)
        {
            Dialogs.Alert("Errore durante la creazione della libreria: " + ex.Message);
        }
    }

    private void Rinomina()
    {
        var lib = SelectedLibrary!;
        string? name = Dialogs.AskText("Rinomina libreria", "Nuovo nome:", lib.Name);
        if (string.IsNullOrWhiteSpace(name))
            return;
        string desc = Dialogs.AskText("Rinomina libreria", "Nuova descrizione:", lib.Description) ?? lib.Description;
        try
        {
            if (_main.Settings.AutoBackup)
                _main.BackupService.CreateBackup(lib, "Prima della rinomina");
            CatalogService.RenameLibrary(lib, name, desc);
            _main.LoadLibraries();
            _main.NotifyLibraryChanged();
        }
        catch (Exception ex)
        {
            Dialogs.Alert("Errore durante la rinomina: " + ex.Message);
        }
    }

    private void Duplica()
    {
        try
        {
            var copy = CatalogService.DuplicateLibrary(SelectedLibrary!);
            _main.LoadLibraries();
            Dialogs.Info($"Libreria duplicata: \"{copy.Name}\".");
        }
        catch (Exception ex)
        {
            Dialogs.Alert("Errore durante la duplicazione: " + ex.Message);
        }
    }

    private void Elimina()
    {
        var lib = SelectedLibrary!;
        if (!Dialogs.Confirm($"Eliminare definitivamente la libreria \"{lib.Name}\"?\nVerranno rimossi catalogo, file .icl, icone e originali."))
            return;
        try
        {
            CatalogService.DeleteLibrary(lib);
            if (_main.CurrentLibrary?.Id == lib.Id)
                _main.CurrentLibrary = null;
            _main.LoadLibraries();
        }
        catch (Exception ex)
        {
            Dialogs.Alert("Errore durante l'eliminazione: " + ex.Message);
        }
    }

    private void Esporta()
    {
        var lib = SelectedLibrary!;
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Esporta libreria",
            FileName = Utils.SanitizeFileName(lib.Name) + ".zip",
            Filter = "Archivio libreria (*.zip)|*.zip",
        };
        if (dialog.ShowDialog() != true)
            return;
        try
        {
            CatalogService.ExportLibrary(lib, dialog.FileName);
            Dialogs.Info("Libreria esportata in:\n" + dialog.FileName);
        }
        catch (Exception ex)
        {
            Dialogs.Alert("Errore durante l'esportazione: " + ex.Message);
        }
    }

    private void Importa()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Importa libreria",
            Filter = "Archivio libreria (*.zip)|*.zip",
        };
        if (dialog.ShowDialog() != true)
            return;
        try
        {
            var lib = CatalogService.ImportLibraryZip(dialog.FileName);
            _main.LoadLibraries();
            _main.CurrentLibrary = _main.Libraries.FirstOrDefault(l => l.Id == lib.Id);
            Dialogs.Info($"Libreria \"{lib.Name}\" importata: {lib.Icons.Count} icone.");
        }
        catch (Exception ex)
        {
            Dialogs.Alert("Errore durante l'importazione: " + ex.Message);
        }
    }

    private void GeneraIcl()
    {
        var lib = SelectedLibrary!;
        try
        {
            IconLibraryBuilder.WriteLibraryIcl(lib);
            Dialogs.Info($"File .icl generato:\n{lib.IclPath}\n\nUtilizzabile da Proprietà → Personalizza → Cambia icona.");
        }
        catch (Exception ex)
        {
            Dialogs.Alert("Errore durante la generazione del file .icl: " + ex.Message);
        }
    }

    private void ApriCartella()
    {
        try
        {
            System.Diagnostics.Process.Start("explorer.exe", SelectedLibrary!.DirectoryPath);
        }
        catch (Exception ex)
        {
            Dialogs.Alert("Impossibile aprire la cartella: " + ex.Message);
        }
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(InfoCorrente));
        OnPropertyChanged(nameof(HasLibreriaCorrente));
    }
}
