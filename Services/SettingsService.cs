using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using IconLibraryManager.Config;
using IconLibraryManager.Models;

namespace IconLibraryManager.Services;

/// <summary>Caricamento e salvataggio delle impostazioni dell'applicazione (JSON).</summary>
public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public AppSettings Current { get; private set; } = new();

    public SettingsService()
    {
        Load();
    }

    public void Load()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsFile))
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(AppPaths.SettingsFile), JsonOptions);
                if (loaded is not null)
                {
                    Current = loaded;
                    return;
                }
            }
        }
        catch
        {
            // impostazioni corrotte: si ripartono dai valori predefiniti
        }
        Current = new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataRoot);
            File.WriteAllText(AppPaths.SettingsFile, JsonSerializer.Serialize(Current, JsonOptions));
        }
        catch
        {
            // il salvataggio non deve mai bloccare l'applicazione
        }
    }
}
