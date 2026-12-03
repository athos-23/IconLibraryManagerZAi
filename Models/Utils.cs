using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace IconLibraryManager.Models;

/// <summary>Funzioni di utilità condivise.</summary>
public static class Utils
{
    /// <summary>
    /// Rende una stringa utilizzabile come nome di file: sostituisce i caratteri
    /// non validi, rimuove gli spazi estremi e limita la lunghezza.
    /// </summary>
    public static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder();
        foreach (char c in (name ?? string.Empty).Trim())
            sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);

        string result = sb.ToString().Trim();
        if (result.Length == 0)
            result = "libreria";
        if (result.Length > 60)
            result = result[..60];
        return result;
    }

    /// <summary>Calcola l'hash SHA256 di un buffer, in esadecimale minuscolo.</summary>
    public static string ComputeSha256(byte[] data)
        => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    /// <summary>Formatta una dimensione in byte in forma leggibile (B, KB, MB, GB).</summary>
    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        double kb = bytes / 1024.0;
        if (kb < 1024) return $"{kb:0.0} KB";
        double mb = kb / 1024.0;
        if (mb < 1024) return $"{mb:0.00} MB";
        return $"{mb / 1024.0:0.00} GB";
    }
}
