using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using IconLibraryManager.Models;
using IconLibraryManager.Services;
using IconLibraryManager.Views;

namespace IconLibraryManager.ViewModels;

/// <summary>Finestra di dettaglio di un'icona: anteprime multiple, metadati, rinomina, sostituzione, eliminazione.</summary>
public sealed class IconDetailViewModel : ObservableObject
{
    /// <summary>Anteprima a una dimensione specifica.</summary>
    public sealed class Anteprima
    {
        public string Etichetta { get; init; } = "";
        public ImageSource? Immagine { get; init; }
    }

    private readonly MainViewModel _main;
    private readonly IconViewModel _item;
    private Action? _closeAction;

    public IconItem Icon => _item.Icon;

    public string DimensioniOriginali => $"{Icon.OriginalWidth} × {Icon.OriginalHeight}";
    public string DimensioneFileTesto => Utils.FormatBytes(Icon.FileSize);
    public string RisoluzioniTesto => string.Join(", ", Icon.AvailableSizes);
    public string TrasparenzaTesto => Icon.HasTransparency ? "Sì" : "No";

    public ImageSource? AnteprimaGrande { get; }
    public List<Anteprima> Anteprime { get; }

    private string _nome;
    public string Nome
    {
        get => _nome;
        set => SetProperty(ref _nome, value);
    }

    public RelayCommand SalvaNomeCommand { get; }
    public RelayCommand SostituisciCommand { get; }
    public RelayCommand EliminaCommand { get; }
    public RelayCommand ChiudiCommand { get; }

    public IconDetailViewModel(MainViewModel main, IconViewModel item)
    {
        _main = main;
        _item = item;
        _nome = item.Icon.DisplayName;

        AnteprimaGrande = IconViewModel.LoadPreview(main.CurrentLibrary!, item.Icon, 256);
        Anteprime = new[] { 16, 24, 32, 48, 64, 128 }
            .Select(s => new Anteprima
            {
                Etichetta = $"{s} px",
                Immagine = IconViewModel.LoadPreview(main.CurrentLibrary!, item.Icon, s),
            })
            .ToList();

        SalvaNomeCommand = new RelayCommand(_ => SalvaNome());
        SostituisciCommand = new RelayCommand(_ => Sostituisci());
        EliminaCommand = new RelayCommand(_ => Elimina());
        ChiudiCommand = new RelayCommand(_ => _closeAction?.Invoke());
    }

    /// <summary>Registra l'azione di chiusura della finestra.</summary>
    public void PrepareClose(Action close) => _closeAction = close;

    private void SalvaNome()
    {
        try
        {
            CatalogService.RenameIcon(_main.CurrentLibrary!, Icon, Nome);
            _item.RefreshMetadata();
            Dialogs.Info("Nome aggiornato.");
        }
        catch (Exception ex)
        {
            Dialogs.Alert("Errore durante il salvataggio del nome: " + ex.Message);
        }
    }

    private void Sostituisci()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Sostituisci icona",
            Filter = "Immagini supportate (*.ico;*.png;*.svg)|*.ico;*.png;*.svg",
        };
        if (dialog.ShowDialog() != true)
            return;
        try
        {
            IconImporter.ReplaceIconFile(_main.CurrentLibrary!, Icon, dialog.FileName, _main.Settings, _main.BackupService);
            _main.NotifyLibraryChanged();
            _closeAction?.Invoke();
        }
        catch (Exception ex)
        {
            Dialogs.Alert("Errore durante la sostituzione: " + ex.Message);
        }
    }

    private void Elimina()
    {
        var lib = _main.CurrentLibrary!;
        if (!Dialogs.Confirm($"Eliminare l'icona \"{Icon.DisplayName}\"?\nL'originale verrà conservato nel Cestino della libreria."))
            return;
        try
        {
            if (_main.Settings.AutoBackup)
                _main.BackupService.CreateBackup(lib, $"Eliminazione icona \"{Icon.DisplayName}\"");
            CatalogService.DeleteIcon(lib, Icon);
            IconLibraryBuilder.WriteLibraryIcl(lib);
            _main.NotifyLibraryChanged();
            _closeAction?.Invoke();
        }
        catch (Exception ex)
        {
            Dialogs.Alert("Errore durante l'eliminazione: " + ex.Message);
        }
    }
}
