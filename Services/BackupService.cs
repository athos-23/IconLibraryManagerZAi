using System.IO;
using System.IO.Compression;
using IconLibraryManager.Models;

namespace IconLibraryManager.Services;

/// <summary>
/// Backup ZIP delle librerie: catalogo JSON, file .icl, icone convertite e originali.
/// I backup vengono creati automaticamente prima di ogni modifica e possono essere ripristinati.
/// </summary>
public sealed class BackupService
{
    private readonly AppSettings _settings;

    public BackupService(AppSettings settings)
    {
        _settings = settings;
    }

    /// <summary>Crea un backup completo della libreria. Restituisce le informazioni sul backup.</summary>
    public BackupInfo? CreateBackup(IconLibrary? library, string reason)
    {
        if (library is null || string.IsNullOrEmpty(library.DirectoryPath) || !Directory.Exists(library.DirectoryPath))
            return null;

        Directory.CreateDirectory(library.BackupFolder);
        string fileName = $"backup_{DateTime.Now:yyyyMMdd_HHmmss}.zip";
        string filePath = Path.Combine(library.BackupFolder, fileName);
        if (File.Exists(filePath))
        {
            fileName = $"backup_{DateTime.Now:yyyyMMdd_HHmmss_fff}.zip";
            filePath = Path.Combine(library.BackupFolder, fileName);
        }

        using (var fs = new FileStream(filePath, FileMode.CreateNew))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            AddFile(zip, library.CatalogPath, "catalogo.json");
            foreach (string icl in Directory.GetFiles(library.DirectoryPath, "*.icl"))
                AddFile(zip, icl, Path.GetFileName(icl));
            AddFolder(zip, library.IconsFolder, "Icone");
            AddFolder(zip, library.OriginalsFolder, "Originali");

            var info = zip.CreateEntry("info.txt");
            using (var writer = new StreamWriter(info.Open()))
            {
                writer.WriteLine($"Motivo: {reason}");
                writer.WriteLine($"Data: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                writer.WriteLine($"Libreria: {library.Name}");
                writer.WriteLine($"Icone: {library.Icons.Count}");
            }
        }

        PruneOldBackups(library);
        return BuildInfo(filePath);
    }

    /// <summary>Elenco dei backup disponibili per la libreria, dal più recente.</summary>
    public List<BackupInfo> GetBackups(IconLibrary? library)
    {
        var list = new List<BackupInfo>();
        if (library is null || !Directory.Exists(library.BackupFolder))
            return list;
        foreach (string file in Directory.GetFiles(library.BackupFolder, "backup_*.zip")
            .OrderByDescending(File.GetLastWriteTime))
        {
            list.Add(BuildInfo(file));
        }
        return list;
    }

    /// <summary>
    /// Ripristina un backup: crea prima un backup di sicurezza dello stato attuale,
    /// quindi ripristina catalogo, file .icl, icone e originali.
    /// </summary>
    public void RestoreBackup(IconLibrary library, BackupInfo backup)
    {
        if (library is null || string.IsNullOrEmpty(library.DirectoryPath))
            return;

        CreateBackup(library, "Prima del ripristino");

        // pulizia dei file gestiti dalla libreria
        foreach (string file in Directory.GetFiles(library.IconsFolder))
            File.Delete(file);
        foreach (string file in Directory.GetFiles(library.OriginalsFolder))
            File.Delete(file);
        foreach (string file in Directory.GetFiles(library.DirectoryPath, "*.icl"))
            File.Delete(file);
        if (File.Exists(library.CatalogPath))
            File.Delete(library.CatalogPath);

        // estrazione con protezione zip-slip
        using var fs = new FileStream(backup.FilePath, FileMode.Open, FileAccess.Read);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Read);
        string root = Path.GetFullPath(library.DirectoryPath) + Path.DirectorySeparatorChar;
        foreach (var entry in zip.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
                continue;
            string target = Path.GetFullPath(Path.Combine(library.DirectoryPath, entry.FullName));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                continue;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, true);
        }
    }

    /// <summary>Elimina un file di backup.</summary>
    public void DeleteBackup(BackupInfo backup)
    {
        if (File.Exists(backup.FilePath))
            File.Delete(backup.FilePath);
    }

    private void PruneOldBackups(IconLibrary library)
    {
        if (_settings.BackupRetention <= 0)
            return;
        var files = Directory.GetFiles(library.BackupFolder, "backup_*.zip")
            .OrderByDescending(File.GetLastWriteTime)
            .ToList();
        for (int i = _settings.BackupRetention; i < files.Count; i++)
        {
            try { File.Delete(files[i]); } catch { /* best-effort */ }
        }
    }

    private static BackupInfo BuildInfo(string filePath)
    {
        string name = Path.GetFileNameWithoutExtension(filePath);
        DateTime created = File.GetLastWriteTime(filePath);
        if (name.StartsWith("backup_") && name.Length >= 7 + 15)
        {
            string ts = name.Substring(7, 15);
            if (DateTime.TryParseExact(ts, "yyyyMMdd_HHmmss", null, System.Globalization.DateTimeStyles.None, out var dt))
                created = dt;
        }

        string reason = "";
        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Read);
            var info = zip.GetEntry("info.txt");
            if (info is not null)
            {
                using var reader = new StreamReader(info.Open());
                reason = (reader.ReadLine() ?? "").Replace("Motivo: ", "");
            }
        }
        catch
        {
            // info opzionale
        }

        return new BackupInfo
        {
            FileName = Path.GetFileName(filePath),
            FilePath = filePath,
            CreatedDate = created,
            SizeBytes = new FileInfo(filePath).Length,
            Reason = reason,
        };
    }

    private static void AddFile(ZipArchive zip, string path, string entryName)
    {
        if (File.Exists(path))
            zip.CreateEntryFromFile(path, entryName, CompressionLevel.Optimal);
    }

    private static void AddFolder(ZipArchive zip, string folder, string entryPrefix)
    {
        if (!Directory.Exists(folder))
            return;
        foreach (string file in Directory.GetFiles(folder))
            zip.CreateEntryFromFile(file, entryPrefix + "/" + Path.GetFileName(file), CompressionLevel.Optimal);
    }
}
