using System.ComponentModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using IconLibraryManager.Models;
using IconLibraryManager.Services;

namespace IconLibraryManager.ViewModels;

/// <summary>Rappresentazione di un'icona nella griglia del catalogo, con anteprima.</summary>
public sealed class IconViewModel : ObservableObject
{
    public IconLibrary Library { get; }
    public IconItem Icon { get; }
    public ImageSource? Thumbnail { get; }

    private bool _isSelected;
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public string Nome => Icon.DisplayName;
    public string Formato => Icon.OriginalFormat;
    public string DimensioniOriginali => $"{Icon.OriginalWidth} × {Icon.OriginalHeight}";
    public string Risoluzioni => string.Join(", ", Icon.AvailableSizes);
    public string Data => Icon.ImportDate.ToString("dd/MM/yyyy HH:mm");
    public string DimensioneFile => Utils.FormatBytes(Icon.FileSize);
    public string TrasparenzaTesto => Icon.HasTransparency ? "Sì" : "No";

    public IconViewModel(IconLibrary library, IconItem icon)
    {
        Library = library;
        Icon = icon;
        Thumbnail = LoadPreview(library, icon, 96);
    }

    /// <summary>Ricarica le anteprime e notifica le modifiche dei metadati.</summary>
    public void RefreshMetadata()
    {
        OnPropertyChanged(nameof(Nome));
        OnPropertyChanged(nameof(Formato));
        OnPropertyChanged(nameof(DimensioniOriginali));
        OnPropertyChanged(nameof(Risoluzioni));
        OnPropertyChanged(nameof(Data));
        OnPropertyChanged(nameof(DimensioneFile));
        OnPropertyChanged(nameof(TrasparenzaTesto));
        OnPropertyChanged(nameof(Thumbnail));
    }

    /// <summary>Decodifica il file ICO convertito e produce un'immagine di anteprima.</summary>
    public static ImageSource? LoadPreview(IconLibrary library, IconItem icon, int size)
    {
        try
        {
            string path = Path.Combine(library.DirectoryPath, icon.ConvertedFile.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path))
                return null;

            using var bmp = IconConverter.Decode(File.ReadAllBytes(path));
            if (bmp is null)
                return null;

            byte[] png;
            using (var scaled = IconConverter.ScaleToSquare(bmp, size))
                png = IconConverter.ToPng(scaled);

            var image = new BitmapImage();
            using var ms = new MemoryStream(png);
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = ms;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }
}
