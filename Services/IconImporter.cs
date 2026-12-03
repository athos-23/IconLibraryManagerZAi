using System.IO;
using IconLibraryManager.Models;

namespace IconLibraryManager.Services;

/// <summary>Immagini (una per risoluzione) con i rispettivi ID risorsa RT_ICON.</summary>
public sealed class ImportError
{
    public string FilePath { get; }
    public string Reason { get; }

    public ImportError(string filePath, string reason)
    {
        FilePath = filePath;
        Reason = reason;
    }
}

/// <summary>Esito di un'operazione di importazione.</summary>
public sealed class ImportResult
{
    public List<IconItem> Imported { get; } = new();
    public List<string> Duplicates { get; } = new();
    public List<ImportError> Errors { get; } = new();
    public bool HasChanges => Imported.Count > 0;
}

/// <summary>
/// Importazione di icone ICO, PNG e SVG nelle librerie: importazione singola, multipla,
/// di intere cartelle, rilevamento dei duplicati (via SHA256) e controllo dei file non validi.
/// Gli originali importati vengono sempre conservati nella cartella "Originali".
/// </summary>
public static class IconImporter
{
    /// <summary>Estensioni di file accettate.</summary>
    public static readonly string[] SupportedExtensions = { ".ico", ".png", ".svg" };

    /// <summary>
    /// Importa una lista di percorsi (file o cartelle) nella libreria.
    /// Crea un backup automatico prima della modifica, aggiorna il catalogo e rigenera il file .icl.
    /// </summary>
    public static ImportResult ImportPaths(
        IconLibrary library, IEnumerable<string> paths, AppSettings settings, BackupService backupService)
    {
        var result = new ImportResult();
        var files = ExpandToFiles(paths);
        bool backupCreated = false;

        foreach (string file in files)
        {
            var (bytes, ext, error) = ReadAndValidate(file);
            if (error is not null)
            {
                result.Errors.Add(new ImportError(file, error));
                continue;
            }

            string hash = Utils.ComputeSha256(bytes);
            bool duplicate = library.Icons.Any(i =>
                string.Equals(i.OriginalHash, hash, StringComparison.OrdinalIgnoreCase));
            if (duplicate && !string.Equals(settings.DuplicatePolicy, "Importa comunque", StringComparison.Ordinal))
            {
                result.Duplicates.Add(file);
                continue;
            }

            try
            {
                var (doc, width, height, alpha) = ConvertToIcoDocument(bytes, ext, file);

                if (!backupCreated && settings.AutoBackup)
                {
                    backupService.CreateBackup(library, "Prima dell'importazione");
                    backupCreated = true;
                }

                var item = new IconItem
                {
                    OriginalName = Path.GetFileName(file),
                    DisplayName = Path.GetFileNameWithoutExtension(file),
                    OriginalFormat = ext.TrimStart('.').ToUpperInvariant(),
                    OriginalWidth = width,
                    OriginalHeight = height,
                    FileSize = bytes.Length,
                    HasTransparency = alpha,
                    ImportDate = DateTime.Now,
                    OriginalHash = hash,
                    GroupResourceId = library.NextGroupResourceId++,
                };

                item.AvailableSizes = doc.Entries
                    .Select(e => Math.Max(e.Width, e.Height))
                    .Distinct()
                    .OrderBy(s => s)
                    .ToList();
                item.Images = doc.Entries
                    .Select(e => new IconImage { Size = Math.Max(e.Width, e.Height), ResourceId = library.NextImageResourceId++ })
                    .ToList();

                Directory.CreateDirectory(library.OriginalsFolder);
                Directory.CreateDirectory(library.IconsFolder);

                string originalName = $"{item.Id}_{Utils.SanitizeFileName(item.OriginalName)}";
                File.WriteAllBytes(Path.Combine(library.OriginalsFolder, originalName), bytes);
                item.OriginalFile = $"Originali/{originalName}";

                string convertedName = $"{item.Id}.ico";
                File.WriteAllBytes(Path.Combine(library.IconsFolder, convertedName), doc.ToBytes());
                item.ConvertedFile = $"Icone/{convertedName}";

                library.Icons.Add(item);
                result.Imported.Add(item);
            }
            catch (Exception ex)
            {
                result.Errors.Add(new ImportError(file, ex.Message));
            }
        }

        if (result.HasChanges)
        {
            library.ModifiedDate = DateTime.Now;
            CatalogService.SaveCatalog(library);
            IconLibraryBuilder.WriteLibraryIcl(library);
        }
        return result;
    }

    /// <summary>
    /// Sostituisce l'immagine di un'icona esistente mantenendo gli stessi identificativi
    /// (ID di gruppo e ID risorsa), così le icone già presenti non vengono toccate.
    /// </summary>
    public static void ReplaceIconFile(
        IconLibrary library, IconItem item, string newFilePath, AppSettings settings, BackupService backupService)
    {
        var (bytes, ext, error) = ReadAndValidate(newFilePath);
        if (error is not null)
            throw new InvalidDataException(error);

        var (doc, width, height, alpha) = ConvertToIcoDocument(bytes, ext, newFilePath);

        if (settings.AutoBackup)
            backupService.CreateBackup(library, $"Sostituzione icona \"{item.DisplayName}\"");

        var oldImages = item.Images.ToList();
        item.Images = doc.Entries
            .Select(e =>
            {
                int size = Math.Max(e.Width, e.Height);
                int id = oldImages.FirstOrDefault(i => i.Size == size)?.ResourceId ?? library.NextImageResourceId++;
                return new IconImage { Size = size, ResourceId = id };
            })
            .ToList();

        item.OriginalName = Path.GetFileName(newFilePath);
        item.OriginalFormat = ext.TrimStart('.').ToUpperInvariant();
        item.OriginalWidth = width;
        item.OriginalHeight = height;
        item.FileSize = bytes.Length;
        item.HasTransparency = alpha;
        item.AvailableSizes = doc.Entries
            .Select(e => Math.Max(e.Width, e.Height))
            .Distinct()
            .OrderBy(s => s)
            .ToList();

        Directory.CreateDirectory(library.OriginalsFolder);
        Directory.CreateDirectory(library.IconsFolder);

        // l'originale precedente resta conservato sul disco: non si perde mai un file importato
        string originalName = $"{item.Id}_{Utils.SanitizeFileName(item.OriginalName)}";
        File.WriteAllBytes(Path.Combine(library.OriginalsFolder, originalName), bytes);
        item.OriginalFile = $"Originali/{originalName}";

        File.WriteAllBytes(Path.Combine(library.IconsFolder, $"{item.Id}.ico"), doc.ToBytes());

        library.ModifiedDate = DateTime.Now;
        CatalogService.SaveCatalog(library);
        IconLibraryBuilder.WriteLibraryIcl(library);
    }

    /// <summary>Espande i percorsi ricevuti (file singoli, selezione multipla o cartelle) in file validi.</summary>
    public static List<string> ExpandToFiles(IEnumerable<string> paths)
    {
        var files = new List<string>();
        foreach (string path in paths)
        {
            if (Directory.Exists(path))
            {
                files.AddRange(Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                    .Where(f => SupportedExtensions.Contains(Path.GetExtension(f).ToLowerInvariant())));
            }
            else if (File.Exists(path) && SupportedExtensions.Contains(Path.GetExtension(path).ToLowerInvariant()))
            {
                files.Add(path);
            }
        }
        return files
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Converte il file in un documento ICO multi-risoluzione in base al formato.</summary>
    private static (IcoDocument Doc, int Width, int Height, bool Alpha) ConvertToIcoDocument(
        byte[] bytes, string ext, string filePath)
    {
        switch (ext)
        {
            case ".ico":
            {
                var doc = IcoDocument.Parse(bytes);
                if (doc.Entries.Count == 0)
                    throw new InvalidDataException("Il file ICO non contiene immagini valide.");
                IconConverter.FillMissingSizes(doc);
                using var decoded = IconConverter.Decode(bytes)
                    ?? throw new InvalidDataException("Impossibile interpretare le immagini del file ICO.");
                return (doc, decoded.Width, decoded.Height, IconConverter.HasAlphaPixels(decoded));
            }
            case ".png":
            {
                using var bmp = IconConverter.Decode(bytes)
                    ?? throw new InvalidDataException("File PNG non valido o non leggibile.");
                return (IconConverter.CreateIcoFromBitmap(bmp), bmp.Width, bmp.Height, IconConverter.HasAlphaPixels(bmp));
            }
            case ".svg":
            {
                using var bmp = IconConverter.RenderSvg(filePath, 256)
                    ?? throw new InvalidDataException("File SVG non valido o non renderizzabile.");
                var (w0, h0) = IconConverter.GetSvgSize(filePath);
                return (IconConverter.CreateIcoFromBitmap(bmp), w0 > 0 ? w0 : 256, h0 > 0 ? h0 : 256, true);
            }
            default:
                throw new InvalidDataException($"Formato non supportato: {ext}");
        }
    }

    private static (byte[] Bytes, string Ext, string? Error) ReadAndValidate(string file)
    {
        string ext = Path.GetExtension(file).ToLowerInvariant();
        if (!SupportedExtensions.Contains(ext))
            return (Array.Empty<byte>(), ext, "Formato non supportato (sono accettati ICO, PNG e SVG).");
        try
        {
            byte[] bytes = File.ReadAllBytes(file);
            if (bytes.Length == 0)
                return (bytes, ext, "Il file è vuoto.");
            return (bytes, ext, null);
        }
        catch (Exception ex)
        {
            return (Array.Empty<byte>(), ext, "Impossibile leggere il file: " + ex.Message);
        }
    }
}
