using System.IO;
using System.Text.Json;

namespace IconLibraryManager.Config;

/// <summary>
/// Gestisce i percorsi dell'applicazione in modalità portable.
/// La cartella dati predefinita è "Dati" accanto all'eseguibile; se non scrivibile
/// viene usata una cartella in %LOCALAPPDATA%. Il percorso può essere modificato
/// tramite il file config.json (bootstrap) nella cartella dell'eseguibile:
/// { "CartellaDati": "C:\\percorso\\desiderato" } (richiede il riavvio).
/// </summary>
public static class AppPaths
{
    private const string BootstrapFileName = "config.json";

    /// <summary>Cartella dell'eseguibile.</summary>
    public static string ExeDirectory { get; } = AppContext.BaseDirectory;

    /// <summary>Radice della cartella dati (librerie e impostazioni).</summary>
    public static string DataRoot { get; }

    /// <summary>Cartella che contiene le librerie.</summary>
    public static string LibrariesRoot { get; }

    /// <summary>Percorso del file impostazioni.json.</summary>
    public static string SettingsFile { get; }

    /// <summary>Percorso del file di configurazione bootstrap.</summary>
    public static string BootstrapFile { get; } = Path.Combine(ExeDirectory, BootstrapFileName);

    static AppPaths()
    {
        string? custom = null;
        try
        {
            if (File.Exists(BootstrapFile))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(BootstrapFile));
                if (doc.RootElement.TryGetProperty("CartellaDati", out var el) && el.ValueKind == JsonValueKind.String)
                    custom = el.GetString();
            }
        }
        catch
        {
            custom = null;
        }

        string root;
        if (!string.IsNullOrWhiteSpace(custom) && EnsureWritable(custom))
        {
            root = custom;
        }
        else if (EnsureWritable(Path.Combine(ExeDirectory, "Dati")))
        {
            root = Path.Combine(ExeDirectory, "Dati");
        }
        else
        {
            root = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "IconLibraryManager", "Dati");
        }

        DataRoot = root;
        LibrariesRoot = Path.Combine(root, "Librerie");
        SettingsFile = Path.Combine(root, "impostazioni.json");
        Directory.CreateDirectory(LibrariesRoot);
    }

    /// <summary>Verifica che una cartella esista (creandola) e sia scrivibile.</summary>
    private static bool EnsureWritable(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            string probe = Path.Combine(path, ".test_scrittura");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
