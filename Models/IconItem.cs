namespace IconLibraryManager.Models;

/// <summary>
/// Una singola immagine (una risoluzione) appartenente a un'icona,
/// con il suo identificativo di risorsa RT_ICON stabile.
/// </summary>
public sealed class IconImage
{
    /// <summary>Lato in pixel dell'immagine (16, 24, 32, 48, 64, 128, 256).</summary>
    public int Size { get; set; }

    /// <summary>Identificativo della risorsa RT_ICON nel file .icl. È stabile e non viene mai riutilizzato.</summary>
    public int ResourceId { get; set; }
}

/// <summary>
/// Singola icona del catalogo con tutti i metadati richiesti dalle specifiche:
/// identificativi, nomi, formato, dimensioni, trasparenza, risoluzioni, date e percorsi.
/// </summary>
public sealed class IconItem
{
    /// <summary>Identificativo univoco dell'icona (GUID).</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>Nome del file originale importato.</summary>
    public string OriginalName { get; set; } = "";

    /// <summary>Nome mostrato nell'interfaccia (modificabile dall'utente).</summary>
    public string DisplayName { get; set; } = "";

    /// <summary>Formato originale: ICO, PNG o SVG.</summary>
    public string OriginalFormat { get; set; } = "ICO";

    /// <summary>Larghezza in pixel dell'immagine originale.</summary>
    public int OriginalWidth { get; set; }

    /// <summary>Altezza in pixel dell'immagine originale.</summary>
    public int OriginalHeight { get; set; }

    /// <summary>Dimensione in byte del file originale.</summary>
    public long FileSize { get; set; }

    /// <summary>Indica se l'immagine originale contiene trasparenza.</summary>
    public bool HasTransparency { get; set; }

    /// <summary>Risoluzioni disponibili nell'ICO generato.</summary>
    public List<int> AvailableSizes { get; set; } = new();

    /// <summary>Data e ora di importazione.</summary>
    public DateTime ImportDate { get; set; } = DateTime.Now;

    /// <summary>Hash SHA256 del file originale, usato per il rilevamento dei duplicati.</summary>
    public string OriginalHash { get; set; } = "";

    /// <summary>Percorso del file originale conservato, relativo alla cartella della libreria.</summary>
    public string OriginalFile { get; set; } = "";

    /// <summary>Percorso del file ICO convertito, relativo alla cartella della libreria.</summary>
    public string ConvertedFile { get; set; } = "";

    /// <summary>
    /// Identificativo della risorsa RT_GROUP_ICON nel file .icl.
    /// È stabile: aggiunte, rimozioni o sostituzioni di altre icone non lo modificano.
    /// </summary>
    public int GroupResourceId { get; set; }

    /// <summary>Immagini (una per risoluzione) con i rispettivi ID risorsa RT_ICON.</summary>
    public List<IconImage> Images { get; set; } = new();
}
