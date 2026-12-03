using System.IO;
using System.Text.Json.Serialization;

namespace IconLibraryManager.Models;

/// <summary>
/// Una libreria di icone: metadati, catalogo (salvato in JSON) e percorsi
/// del file .icl, delle icone convertite, degli originali e dei backup.
/// </summary>
public sealed class IconLibrary
{
    /// <summary>Identificativo univoco della libreria (GUID).</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>Nome della libreria.</summary>
    public string Name { get; set; } = "";

    /// <summary>Descrizione della libreria.</summary>
    public string Description { get; set; } = "";

    /// <summary>Data di creazione.</summary>
    public DateTime CreatedDate { get; set; } = DateTime.Now;

    /// <summary>Data dell'ultima modifica.</summary>
    public DateTime ModifiedDate { get; set; } = DateTime.Now;

    /// <summary>
    /// Prossimo ID da assegnare a un nuovo gruppo icone (RT_GROUP_ICON).
    /// Il contatore è solo crescente: gli identificativi esistenti non vengono mai riutilizzati.
    /// </summary>
    public int NextGroupResourceId { get; set; } = 1;

    /// <summary>
    /// Prossimo ID da assegnare a una nuova immagine (RT_ICON).
    /// Anche questo contatore è solo crescente.
    /// </summary>
    public int NextImageResourceId { get; set; } = 1;

    /// <summary>Icone della libreria.</summary>
    public List<IconItem> Icons { get; set; } = new();

    // ---- Percorsi non serializzati (calcolati a runtime) ----

    [JsonIgnore] public string DirectoryPath { get; set; } = "";

    [JsonIgnore] public string CatalogPath => Path.Combine(DirectoryPath, "catalogo.json");

    [JsonIgnore] public string IclPath => Path.Combine(DirectoryPath, Utils.SanitizeFileName(Name) + ".icl");

    [JsonIgnore] public string IconsFolder => Path.Combine(DirectoryPath, "Icone");

    [JsonIgnore] public string OriginalsFolder => Path.Combine(DirectoryPath, "Originali");

    [JsonIgnore] public string BackupFolder => Path.Combine(DirectoryPath, "Backup");

    [JsonIgnore] public string TrashFolder => Path.Combine(DirectoryPath, "Cestino");
}
