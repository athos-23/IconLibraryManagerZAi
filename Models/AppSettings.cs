namespace IconLibraryManager.Models;

/// <summary>Impostazioni dell'applicazione, salvate in JSON nella cartella dati.</summary>
public sealed class AppSettings
{
    /// <summary>Tema dell'interfaccia: "Scuro" o "Chiaro".</summary>
    public string Theme { get; set; } = "Scuro";

    /// <summary>Indica se creare un backup automatico prima di ogni modifica alla libreria.</summary>
    public bool AutoBackup { get; set; } = true;

    /// <summary>Numero massimo di backup conservati per libreria (0 = illimitati).</summary>
    public int BackupRetention { get; set; } = 10;

    /// <summary>Comportamento durante l'importazione: "Salta" oppure "Importa comunque".</summary>
    public string DuplicatePolicy { get; set; } = "Salta";

    /// <summary>Identificativo dell'ultima libreria aperta (riaperta all'avvio).</summary>
    public string LastOpenedLibrary { get; set; } = "";
}
