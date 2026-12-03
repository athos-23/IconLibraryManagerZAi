using System.Windows.Input;
using IconLibraryManager.Config;
using IconLibraryManager.Views;

namespace IconLibraryManager.ViewModels;

/// <summary>Sezione Impostazioni: tema, backup automatici, gestione duplicati, cartella dati.</summary>
public sealed class SettingsViewModel : ObservableObject
{
    private readonly MainViewModel _main;

    public bool TemaScuro
    {
        get => _main.Settings.Theme == "Scuro";
        set
        {
            _main.Settings.Theme = value ? "Scuro" : "Chiaro";
            _main.ApplyTheme();
            OnPropertyChanged();
            OnPropertyChanged(nameof(TemaChiaro));
        }
    }

    public bool TemaChiaro => !TemaScuro;

    public bool BackupAutomatico
    {
        get => _main.Settings.AutoBackup;
        set
        {
            _main.Settings.AutoBackup = value;
            OnPropertyChanged();
            _main.BackupVm.Refresh();
        }
    }

    public string BackupRetentionText
    {
        get => _main.Settings.BackupRetention.ToString();
        set
        {
            if (int.TryParse(value, out int n) && n >= 0)
            {
                _main.Settings.BackupRetention = n;
                OnPropertyChanged();
            }
        }
    }

    public string[] OpzioniDuplicati { get; } = { "Salta", "Importa comunque" };

    public string DuplicatiSelezionato
    {
        get => _main.Settings.DuplicatePolicy;
        set
        {
            _main.Settings.DuplicatePolicy = value;
            OnPropertyChanged();
        }
    }

    public string CartellaDati => AppPaths.DataRoot;
    public string CartellaLibrerie => AppPaths.LibrariesRoot;

    public RelayCommand SalvaCommand { get; }
    public RelayCommand ApriCartellaDatiCommand { get; }

    public SettingsViewModel(MainViewModel main)
    {
        _main = main;
        SalvaCommand = new RelayCommand(_ =>
        {
            _main.SettingsService.Save();
            Dialogs.Info("Impostazioni salvate.");
            _main.BackupVm.Refresh();
        });
        ApriCartellaDatiCommand = new RelayCommand(_ =>
        {
            try
            {
                System.Diagnostics.Process.Start("explorer.exe", AppPaths.DataRoot);
            }
            catch (Exception ex)
            {
                Dialogs.Alert("Impossibile aprire la cartella: " + ex.Message);
            }
        });
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(TemaScuro));
        OnPropertyChanged(nameof(TemaChiaro));
        OnPropertyChanged(nameof(BackupAutomatico));
        OnPropertyChanged(nameof(BackupRetentionText));
        OnPropertyChanged(nameof(DuplicatiSelezionato));
        OnPropertyChanged(nameof(CartellaDati));
        OnPropertyChanged(nameof(CartellaLibrerie));
    }
}
