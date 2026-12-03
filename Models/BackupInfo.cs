namespace IconLibraryManager.Models;

/// <summary>Informazioni su un backup disponibile per una libreria.</summary>
public sealed class BackupInfo
{
    /// <summary>Nome del file ZIP del backup.</summary>
    public string FileName { get; set; } = "";

    /// <summary>Percorso completo del file ZIP.</summary>
    public string FilePath { get; set; } = "";

    /// <summary>Data e ora di creazione del backup.</summary>
    public DateTime CreatedDate { get; set; }

    /// <summary>Dimensione del file ZIP in byte.</summary>
    public long SizeBytes { get; set; }

    /// <summary>Motivo del backup (importazione, eliminazione, ripristino, manuale...).</summary>
    public string Reason { get; set; } = "";
}
