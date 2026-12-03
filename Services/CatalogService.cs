using System.IO;
using System.IO.Compression;
using System.Text.Encodings.Web;
using System.Text.Json;
using IconLibraryManager.Config;
using IconLibraryManager.Models;

namespace IconLibraryManager.Services;

/// <summary>
/// Gestione del catalogo JSON e delle librerie: creazione, caricamento, rinomina,
/// duplicazione, eliminazione, importazione ed esportazione.
/// </summary>
public static class CatalogService
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Crea una nuova libreria con le sue cartelle, il catalogo e un file .icl vuoto.</summary>
    public static IconLibrary CreateLibrary(string name, string description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Il nome della libreria è obbligatorio.");

        var lib = new IconLibrary { Name = name.Trim(), Description = (description ?? string.Empty).Trim() };
        string folder = Path.Combine(AppPaths.LibrariesRoot, $"{lib.Id[..8]}_{Utils.SanitizeFileName(lib.Name)}");
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory(Path.Combine(folder, "Icone"));
        Directory.CreateDirectory(Path.Combine(folder, "Originali"));
        Directory.CreateDirectory(Path.Combine(folder, "Backup"));

        lib.DirectoryPath = folder;
        SaveCatalog(lib);
        IconLibraryBuilder.WriteLibraryIcl(lib);
        return lib;
    }

    /// <summary>Carica tutte le librerie presenti nella cartella dati.</summary>
    public static List<IconLibrary> LoadAllLibraries()
    {
        var list = new List<IconLibrary>();
        if (!Directory.Exists(AppPaths.LibrariesRoot))
            return list;

        foreach (string dir in Directory.GetDirectories(AppPaths.LibrariesRoot))
        {
            string catalog = Path.Combine(dir, "catalogo.json");
            if (!File.Exists(catalog))
                continue;
            try
            {
                var lib = JsonSerializer.Deserialize<IconLibrary>(File.ReadAllText(catalog), JsonOptions);
                if (lib is not null)
                {
                    lib.DirectoryPath = dir;
                    list.Add(lib);
                }
            }
            catch
            {
                // catalogo corrotto: la libreria viene ignorata senza bloccare le altre
            }
        }
        return list.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Salva il catalogo JSON della libreria.</summary>
    public static void SaveCatalog(IconLibrary library)
    {
        Directory.CreateDirectory(library.DirectoryPath);
        File.WriteAllText(library.CatalogPath, JsonSerializer.Serialize(library, JsonOptions));
    }

    /// <summary>Rinomina una libreria aggiornando catalogo e nome del file .icl.</summary>
    public static void RenameLibrary(IconLibrary library, string newName, string newDescription)
    {
        string oldIcl = library.IclPath;
        library.Name = newName.Trim();
        library.Description = (newDescription ?? string.Empty).Trim();
        library.ModifiedDate = DateTime.Now;

        string newIcl = library.IclPath;
        if (!string.Equals(oldIcl, newIcl, StringComparison.OrdinalIgnoreCase) && File.Exists(oldIcl))
        {
            if (File.Exists(newIcl))
                File.Delete(newIcl);
            File.Move(oldIcl, newIcl);
        }
        SaveCatalog(library);
    }

    /// <summary>Elimina definitivamente una libreria e tutti i suoi file.</summary>
    public static void DeleteLibrary(IconLibrary library)
    {
        if (Directory.Exists(library.DirectoryPath))
            Directory.Delete(library.DirectoryPath, true);
    }

    /// <summary>Duplica una libreria: icone, originali, catalogo (con nuovo ID) e file .icl.</summary>
    public static IconLibrary DuplicateLibrary(IconLibrary source)
    {
        var copy = new IconLibrary
        {
            Name = $"Copia di {source.Name}",
            Description = source.Description,
            NextGroupResourceId = source.NextGroupResourceId,
            NextImageResourceId = source.NextImageResourceId,
        };

        string folder = Path.Combine(AppPaths.LibrariesRoot, $"{copy.Id[..8]}_{Utils.SanitizeFileName(copy.Name)}");
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory(Path.Combine(folder, "Icone"));
        Directory.CreateDirectory(Path.Combine(folder, "Originali"));
        Directory.CreateDirectory(Path.Combine(folder, "Backup"));

        CopyFolder(Path.Combine(source.DirectoryPath, "Icone"), Path.Combine(folder, "Icone"));
        CopyFolder(Path.Combine(source.DirectoryPath, "Originali"), Path.Combine(folder, "Originali"));

        copy.DirectoryPath = folder;
        copy.Icons = JsonSerializer.Deserialize<List<IconItem>>(
            JsonSerializer.Serialize(source.Icons, JsonOptions), JsonOptions) ?? new List<IconItem>();

        SaveCatalog(copy);
        IconLibraryBuilder.WriteLibraryIcl(copy);
        return copy;
    }

    /// <summary>
    /// Elimina un'icona dal catalogo. L'originale e il file convertito vengono spostati
    /// nel "Cestino" della libreria: gli originali importati non vengono mai persi.
    /// </summary>
    public static void DeleteIcon(IconLibrary library, IconItem icon)
    {
        string trash = Path.Combine(library.TrashFolder, DateTime.Now.ToString("yyyyMMdd_HHmmss"), icon.Id);
        Directory.CreateDirectory(trash);
        MoveIfExists(Path.Combine(library.DirectoryPath, icon.OriginalFile.Replace('/', Path.DirectorySeparatorChar)), trash);
        MoveIfExists(Path.Combine(library.DirectoryPath, icon.ConvertedFile.Replace('/', Path.DirectorySeparatorChar)), trash);

        library.Icons.RemoveAll(i => i.Id == icon.Id);
        library.ModifiedDate = DateTime.Now;
        SaveCatalog(library);
    }

    /// <summary>Modifica il nome visualizzato di un'icona (non tocca gli identificativi).</summary>
    public static void RenameIcon(IconLibrary library, IconItem icon, string newDisplayName)
    {
        icon.DisplayName = newDisplayName.Trim();
        library.ModifiedDate = DateTime.Now;
        SaveCatalog(library);
    }

    /// <summary>Esporta una libreria in un archivio ZIP (catalogo, .icl, icone, originali).</summary>
    public static void ExportLibrary(IconLibrary library, string zipPath)
    {
        using var fs = new FileStream(zipPath, FileMode.Create);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create);
        AddFileToZip(zip, library.CatalogPath, "catalogo.json");
        foreach (string icl in Directory.GetFiles(library.DirectoryPath, "*.icl"))
            AddFileToZip(zip, icl, Path.GetFileName(icl));
        AddFolderToZip(zip, library.IconsFolder, "Icone");
        AddFolderToZip(zip, library.OriginalsFolder, "Originali");
    }

    /// <summary>Importa una libreria da un archivio ZIP esportato dall'applicazione.</summary>
    public static IconLibrary ImportLibraryZip(string zipPath)
    {
        using var fs = new FileStream(zipPath, FileMode.Open, FileAccess.Read);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Read);
        var catalogEntry = zip.Entries.FirstOrDefault(e =>
            string.Equals(e.Name, "catalogo.json", StringComparison.OrdinalIgnoreCase));
        if (catalogEntry is null)
            throw new InvalidDataException("L'archivio non contiene un catalogo: non è una libreria compatibile.");

        string tempDir = Path.Combine(Path.GetTempPath(), "IlmImport_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string tempRoot = Path.GetFullPath(tempDir) + Path.DirectorySeparatorChar;
            foreach (var entry in zip.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name))
                    continue; // voce-cartella
                string target = Path.GetFullPath(Path.Combine(tempDir, entry.FullName));
                if (!target.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase))
                    continue; // protezione zip-slip
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                entry.ExtractToFile(target, true);
            }

            string catalogPath = Path.Combine(tempDir, "catalogo.json");
            if (!File.Exists(catalogPath))
                throw new InvalidDataException("Catalogo non valido.");
            var lib = JsonSerializer.Deserialize<IconLibrary>(File.ReadAllText(catalogPath), JsonOptions)
                ?? throw new InvalidDataException("Catalogo non leggibile.");

            string folder = Path.Combine(AppPaths.LibrariesRoot, $"{lib.Id[..8]}_{Utils.SanitizeFileName(lib.Name)}");
            Directory.CreateDirectory(folder);
            MoveContent(tempDir, folder);
            lib.DirectoryPath = folder;
            Directory.CreateDirectory(Path.Combine(folder, "Backup"));
            SaveCatalog(lib);
            IconLibraryBuilder.WriteLibraryIcl(lib);
            return lib;
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { /* pulizia best-effort */ }
        }
    }

    // ---------------- Helper ----------------

    private static void CopyFolder(string source, string target)
    {
        if (!Directory.Exists(source))
            return;
        Directory.CreateDirectory(target);
        foreach (string file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
    }

    private static void AddFileToZip(ZipArchive zip, string path, string entryName)
    {
        if (File.Exists(path))
            zip.CreateEntryFromFile(path, entryName, CompressionLevel.Optimal);
    }

    private static void AddFolderToZip(ZipArchive zip, string folder, string entryPrefix)
    {
        if (!Directory.Exists(folder))
            return;
        foreach (string file in Directory.GetFiles(folder))
            zip.CreateEntryFromFile(file, entryPrefix + "/" + Path.GetFileName(file), CompressionLevel.Optimal);
    }

    private static void MoveIfExists(string file, string targetDirectory)
    {
        if (File.Exists(file))
            File.Move(file, Path.Combine(targetDirectory, Path.GetFileName(file)));
    }

    private static void MoveContent(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (string dir in Directory.GetDirectories(source))
        {
            string targetDir = Path.Combine(target, Path.GetFileName(dir));
            MoveContent(dir, targetDir);
            Directory.Delete(dir, true);
        }
        foreach (string file in Directory.GetFiles(source))
            File.Move(file, Path.Combine(target, Path.GetFileName(file)), true);
    }
}
