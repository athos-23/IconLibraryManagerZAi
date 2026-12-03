using System.Collections.ObjectModel;
using System.Windows.Input;
using IconLibraryManager.Models;
using IconLibraryManager.Services;
using IconLibraryManager.Views;

namespace IconLibraryManager.ViewModels;

/// <summary>Sezione Backup: elenco, creazione manuale, ripristino ed eliminazione dei backup.</summary>
public sealed class BackupViewModel : ObservableObject
{
    private readonly MainViewModel _main;

    public ObservableCollection<BackupInfo> Backups { get; } = new();

    private BackupInfo? _selectedBackup;
    public BackupInfo? SelectedBackup
    {
        get => _selectedBackup;
        set => SetProperty(ref _selectedBackup, value);
    }

    public string InfoAutomatico => _main.Settings.AutoBackup
        ? $"Backup automatico ATTIVO prima di ogni modifica. Backup conservati: " +
          (_main.Settings.BackupRetention == 0 ? "illimitati" : _main.Settings.BackupRetention.ToString())
        : "Backup automatico DISATTIVATO (attivalo nella sezione Impostazioni)";

    public string LibreriaLabel => _main.LibreriaCorrenteLabel;
    public bool HasLibreria => _main.CurrentLibrary is not null;

    public RelayCommand CreaCommand { get; }
    public RelayCommand RipristinaCommand { get; }
    public RelayCommand EliminaCommand { get; }
    public RelayCommand ApriCartellaCommand { get; }

    public BackupViewModel(MainViewModel main)
    {
        _main = main;
        CreaCommand = new RelayCommand(_ => Crea(), _ => _main.CurrentLibrary is not null);
        RipristinaCommand = new RelayCommand(_ => Ripristina(), _ => SelectedBackup is not null && _main.CurrentLibrary is not null);
        EliminaCommand = new RelayCommand(_ => Elimina(), _ => SelectedBackup is not null);
        ApriCartellaCommand = new RelayCommand(_ => ApriCartella(), _ => _main.CurrentLibrary is not null);
        Refresh();
    }

    private void Crea()
    {
        var lib = _main.CurrentLibrary;
        if (lib is null)
        {
            Dialogs.Alert("Seleziona prima una libreria.");
            return;
        }
        var info = _main.BackupService.CreateBackup(lib, "Backup manuale");
        Refresh();
        if (info is not null)
            Dialogs.Info("Backup creato:\n" + info.FileName);
    }

    private void Ripristina()
    {
        var lib = _main.CurrentLibrary;
        var backup = SelectedBackup;
        if (lib is null || backup is null)
            return;
        if (!Dialogs.Confirm($"Ripristinare il backup \"{backup.FileName}\"?\nVerrà prima creato un backup di sicurezza dello stato attuale."))
            return;
        try
        {
            _main.BackupService.RestoreBackup(lib, backup);
            Dialogs.Info("Ripristino completato.");
            _main.LoadLibraries();
        }
        catch (Exception ex)
        {
            Dialogs.Alert("Errore durante il ripristino: " + ex.Message);
        }
    }

    private void Elimina()
    {
        if (SelectedBackup is null)
            return;
        if (!Dialogs.Confirm($"Eliminare il backup \"{SelectedBackup.FileName}\"?"))
            return;
        _main.BackupService.DeleteBackup(SelectedBackup);
        Refresh();
    }

    private void ApriCartella()
    {
        var lib = _main.CurrentLibrary;
        if (lib is null)
            return;
        try
        {
            System.Diagnostics.Process.Start("explorer.exe", lib.BackupFolder);
        }
        catch (Exception ex)
        {
            Dialogs.Alert("Impossibile aprire la cartella: " + ex.Message);
        }
    }

    public void Refresh()
    {
        Backups.Clear();
        foreach (var b in _main.BackupService.GetBackups(_main.CurrentLibrary))
            Backups.Add(b);
        OnPropertyChanged(nameof(InfoAutomatico));
        OnPropertyChanged(nameof(LibreriaLabel));
        OnPropertyChanged(nameof(HasLibreria));
    }
}
