using System.IO;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace IconLibraryManager.Services;

/// <summary>Singola immagine contenuta in un file ICO (una risoluzione).</summary>
public sealed class IcoEntry
{
    /// <summary>Larghezza reale in pixel (256 se il byte della directory è 0).</summary>
    public int Width { get; set; }

    /// <summary>Altezza reale in pixel (256 se il byte della directory è 0).</summary>
    public int Height { get; set; }

    /// <summary>Numero di colori nella palette (0 per 32 bit).</summary>
    public byte ColorCount { get; set; }

    /// <summary>Byte riservato della directory ICO.</summary>
    public byte Reserved { get; set; }

    /// <summary>Piani colore.</summary>
    public ushort Planes { get; set; } = 1;

    /// <summary>Profondità di colore in bit.</summary>
    public ushort BitCount { get; set; } = 32;

    /// <summary>Dati dell'immagine (BITMAPINFOHEADER + XOR + AND, oppure PNG compresso).</summary>
    public byte[] Data { get; set; } = Array.Empty<byte>();

    /// <summary>Indica se l'immagine è compressa in PNG (uso tipico per 256x256).</summary>
    public bool IsPng => Data.Length >= 8 && Data[0] == 0x89 && Data[1] == 0x50 && Data[2] == 0x4E && Data[3] == 0x47;

    /// <summary>Valore del campo bWidth della directory ICO (0 = 256 px).</summary>
    public byte WidthByte => Width >= 256 ? (byte)0 : (byte)Math.Clamp(Width, 1, 255);

    /// <summary>Valore del campo bHeight della directory ICO (0 = 256 px).</summary>
    public byte HeightByte => Height >= 256 ? (byte)0 : (byte)Math.Clamp(Height, 1, 255);
}

/// <summary>Documento ICO completo: directory + immagini.</summary>
public sealed class IcoDocument
{
    public List<IcoEntry> Entries { get; } = new();

    /// <summary>Analizza i byte di un file ICO e ne estrae le immagini.</summary>
    public static IcoDocument Parse(byte[] data)
    {
        if (data is null || data.Length < 6)
            throw new InvalidDataException("File ICO troppo piccolo o non valido.");

        ushort reserved = BitConverter.ToUInt16(data, 0);
        ushort type = BitConverter.ToUInt16(data, 2);
        ushort count = BitConverter.ToUInt16(data, 4);
        if (reserved != 0 || (type != 1 && type != 2))
            throw new InvalidDataException("Intestazione ICO non valida.");

        var doc = new IcoDocument();
        for (int i = 0; i < count; i++)
        {
            int off = 6 + i * 16;
            if (off + 16 > data.Length)
                break;

            var entry = new IcoEntry
            {
                Width = data[off] == 0 ? 256 : data[off],
                Height = data[off + 1] == 0 ? 256 : data[off + 1],
                ColorCount = data[off + 2],
                Reserved = data[off + 3],
                Planes = BitConverter.ToUInt16(data, off + 4),
                BitCount = BitConverter.ToUInt16(data, off + 6),
            };

            uint size = BitConverter.ToUInt32(data, off + 8);
            uint offset = BitConverter.ToUInt32(data, off + 12);
            if (offset < (uint)data.Length && size > 0)
            {
                int len = (int)Math.Min(size, data.Length - offset);
                var buffer = new byte[len];
                Buffer.BlockCopy(data, (int)offset, buffer, 0, len);
                entry.Data = buffer;
                doc.Entries.Add(entry);
            }
        }
        return doc;
    }

    /// <summary>Serializza il documento nel formato ICO (ICONDIR + voci + dati).</summary>
    public byte[] ToBytes()
    {
        using var ms = new MemoryStream();
        using var writer = new BinaryWriter(ms);
        writer.Write((ushort)0);   // riservato
        writer.Write((ushort)1);   // tipo icona
        writer.Write((ushort)Entries.Count);
        int offset = 6 + 16 * Entries.Count;
        foreach (var e in Entries)
        {
            writer.Write(e.WidthByte);
            writer.Write(e.HeightByte);
            writer.Write(e.ColorCount);
            writer.Write(e.Reserved);
            writer.Write(e.Planes);
            writer.Write(e.BitCount);
            writer.Write((uint)e.Data.Length);
            writer.Write((uint)offset);
            offset += e.Data.Length;
        }
        foreach (var e in Entries)
            writer.Write(e.Data);
        writer.Flush();
        return ms.ToArray();
    }

    /// <summary>Restituisce la voce con la risoluzione maggiore.</summary>
    public IcoEntry? LargestEntry()
        => Entries.Count == 0 ? null : Entries.OrderByDescending(e => (long)e.Width * e.Height).First();

    /// <summary>Ordina le voci per risoluzione crescente.</summary>
    public void SortBySize()
        => Entries.Sort((a, b) => Math.Max(a.Width, a.Height).CompareTo(Math.Max(b.Width, b.Height)));
}

/// <summary>
/// Conversioni tra immagini e formati icona: ICO multi-risoluzione, PNG e SVG (rendering vettoriale).
/// Tutte le elaborazioni preservano trasparenza e proporzioni e non modificano mai i file originali.
/// </summary>
public static class IconConverter
{
    /// <summary>Risoluzioni standard previste dalle specifiche.</summary>
    public static readonly int[] StandardSizes = { 16, 24, 32, 48, 64, 128, 256 };

    private static readonly SKSamplingOptions Sampling = new(SKCubicResampler.Mitchell);

    // ---------------- ICO ----------------

    /// <summary>Analizza un file ICO.</summary>
    public static IcoDocument ParseIco(byte[] data) => IcoDocument.Parse(data);

    /// <summary>Costruisce un file ICO a partire da un elenco di immagini.</summary>
    public static byte[] BuildIco(IEnumerable<IcoEntry> entries)
    {
        var doc = new IcoDocument();
        doc.Entries.AddRange(entries);
        return doc.ToBytes();
    }

    /// <summary>
    /// Crea un documento ICO multi-risoluzione (16-256 px) a partire da una bitmap,
    /// preservando trasparenza e proporzioni.
    /// </summary>
    public static IcoDocument CreateIcoFromBitmap(SKBitmap source)
    {
        var doc = new IcoDocument();
        foreach (int size in StandardSizes)
        {
            using var scaled = ScaleToSquare(source, size);
            doc.Entries.Add(new IcoEntry
            {
                Width = size,
                Height = size,
                ColorCount = 0,
                Reserved = 0,
                Planes = 1,
                BitCount = 32,
                Data = CreateBmpIconImage(scaled),
            });
        }
        return doc;
    }

    /// <summary>
    /// Aggiunge al documento le risoluzioni standard mancanti, generandole
    /// a partire dall'immagine più grande disponibile.
    /// </summary>
    public static void FillMissingSizes(IcoDocument doc)
    {
        doc.SortBySize();
        var largest = doc.LargestEntry();
        if (largest is null)
            return;

        SKBitmap? decoded = null;
        try
        {
            foreach (int size in StandardSizes)
            {
                if (doc.Entries.Any(e => Math.Max(e.Width, e.Height) == size))
                    continue;
                decoded ??= Decode(largest.Data) ?? Decode(BuildIco(new[] { largest }));
                if (decoded is null)
                    break;
                using var scaled = ScaleToSquare(decoded, size);
                doc.Entries.Add(new IcoEntry
                {
                    Width = size,
                    Height = size,
                    ColorCount = 0,
                    Reserved = 0,
                    Planes = 1,
                    BitCount = 32,
                    Data = CreateBmpIconImage(scaled),
                });
            }
        }
        finally
        {
            decoded?.Dispose();
        }
        doc.SortBySize();
    }

    /// <summary>
    /// Scrive una bitmap come immagine ICO in formato BMP a 32 bit:
    /// BITMAPINFOHEADER + dati XOR (BGRA, righe dal basso) + maschera AND tutta opaca
    /// (la trasparenza è gestita dal canale alpha).
    /// </summary>
    public static byte[] CreateBmpIconImage(SKBitmap bitmap)
    {
        bool owns;
        var bmp = ToBgra(bitmap, out owns);
        try
        {
            int w = bmp.Width;
            int h = bmp.Height;
            int xorRow = w * 4;
            int andRow = ((w + 31) / 32) * 4;
            int xorSize = xorRow * h;
            int andSize = andRow * h;

            byte[] pixels = ReadPixels(bmp);
            if (bmp.AlphaType == SKAlphaType.Premul)
                Unpremultiply(pixels);

            using var ms = new MemoryStream();
            using var writer = new BinaryWriter(ms);
            writer.Write(40);                        // biSize
            writer.Write(w);                         // biWidth
            writer.Write(h * 2);                     // biHeight (XOR + AND)
            writer.Write((short)1);                  // biPlanes
            writer.Write((short)32);                 // biBitCount
            writer.Write(0u);                        // biCompression = BI_RGB
            writer.Write((uint)(xorSize + andSize)); // biSizeImage
            writer.Write(0);                         // biXPelsPerMeter
            writer.Write(0);                         // biYPelsPerMeter
            writer.Write(0u);                        // biClrUsed
            writer.Write(0u);                        // biClrImportant
            for (int y = h - 1; y >= 0; y--)         // XOR: righe dal basso verso l'alto
                writer.Write(pixels, y * xorRow, xorRow);
            writer.Write(new byte[andSize]);         // AND: tutto opaco
            writer.Flush();
            return ms.ToArray();
        }
        finally
        {
            if (owns) bmp.Dispose();
        }
    }

    // ---------------- Decodifica e rendering ----------------

    /// <summary>Decodifica un buffer immagine (ICO, PNG, BMP) tramite Skia.</summary>
    public static SKBitmap? Decode(byte[] data)
    {
        try
        {
            return SKBitmap.Decode(data);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Renderizza un file SVG (vettoriale) su una tela quadrata trasparente.</summary>
    public static SKBitmap? RenderSvg(string path, int size = 256)
    {
        try
        {
            using var svg = new Svg.Skia.SKSvg();
            var picture = svg.Load(path);
            if (picture is null)
                return null;

            var rect = picture.CullRect;
            float srcW = rect.Width > 0 ? rect.Width : size;
            float srcH = rect.Height > 0 ? rect.Height : size;
            double scale = Math.Min(size / srcW, size / srcH);
            float dw = Math.Max(1f, (float)Math.Round(srcW * scale));
            float dh = Math.Max(1f, (float)Math.Round(srcH * scale));

            var bmp = new SKBitmap(size, size, SKColorType.Bgra8888, SKAlphaType.Premul);
            using (var canvas = new SKCanvas(bmp))
            {
                canvas.Clear(SKColors.Transparent);
                canvas.Save();
                canvas.Translate((size - dw) / 2f, (size - dh) / 2f);
                canvas.Scale(dw / srcW, dh / srcH);
                canvas.DrawPicture(picture);
                canvas.Restore();
            }
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Legge le dimensioni naturali di un SVG (dal viewBox o dagli attributi).</summary>
    public static (int Width, int Height) GetSvgSize(string path)
    {
        try
        {
            using var svg = new Svg.Skia.SKSvg();
            var picture = svg.Load(path);
            if (picture is not null && picture.CullRect.Width > 0)
                return ((int)Math.Round(picture.CullRect.Width), (int)Math.Round(picture.CullRect.Height));
        }
        catch
        {
            // dimensioni non determinabili
        }
        return (0, 0);
    }

    /// <summary>Codifica una bitmap come PNG (per anteprime e voci ICO compresse).</summary>
    public static byte[] ToPng(SKBitmap bitmap)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <summary>Indica se la bitmap contiene pixel con trasparenza (campionamento).</summary>
    public static bool HasAlphaPixels(SKBitmap bitmap)
    {
        bool owns;
        var bmp = ToBgra(bitmap, out owns);
        try
        {
            byte[] pixels = ReadPixels(bmp);
            int total = pixels.Length / 4;
            int step = Math.Max(1, total / 4096);
            for (int p = 0; p < total; p += step)
            {
                if (pixels[p * 4 + 3] < 255)
                    return true;
            }
            return false;
        }
        finally
        {
            if (owns) bmp.Dispose();
        }
    }

    // ---------------- Ridimensionamento ----------------

    /// <summary>
    /// Ridimensiona la bitmap per farla entrare in una tela quadrata di lato "size",
    /// centrata e su sfondo trasparente, preservando le proporzioni.
    /// </summary>
    public static SKBitmap ScaleToSquare(SKBitmap source, int size)
    {
        double scale = Math.Min(
            (double)size / Math.Max(1, source.Width),
            (double)size / Math.Max(1, source.Height));
        int dw = Math.Max(1, (int)Math.Round(source.Width * scale));
        int dh = Math.Max(1, (int)Math.Round(source.Height * scale));

        var result = new SKBitmap(size, size, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(result))
        {
            canvas.Clear(SKColors.Transparent);
            float x = (size - dw) / 2f;
            float y = (size - dh) / 2f;
            canvas.DrawBitmap(
                source,
                new SKRect(0, 0, source.Width, source.Height),
                new SKRect(x, y, x + dw, y + dh),
                Sampling);
        }
        return result;
    }

    // ---------------- Helper interni ----------------

    /// <summary>Converte la bitmap in Bgra8888 se necessario. Se non converte, non possiede la copia.</summary>
    private static SKBitmap ToBgra(SKBitmap source, out bool owned)
    {
        if (source.ColorType == SKColorType.Bgra8888)
        {
            owned = false;
            return source;
        }
        owned = true;
        var copy = new SKBitmap(source.Width, source.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(copy))
        {
            canvas.DrawBitmap(
                source,
                new SKRect(0, 0, source.Width, source.Height),
                new SKRect(0, 0, source.Width, source.Height),
                Sampling);
        }
        return copy;
    }

    private static byte[] ReadPixels(SKBitmap bmp)
    {
        var buffer = new byte[bmp.ByteCount];
        Marshal.Copy(bmp.GetPixels(), buffer, 0, buffer.Length);
        return buffer;
    }

    /// <summary>Converte i pixel premoltiplicati in alpha diretto (richiesto dal formato ICO).</summary>
    private static void Unpremultiply(byte[] pixels)
    {
        for (int i = 0; i + 3 < pixels.Length; i += 4)
        {
            int a = pixels[i + 3];
            if (a == 0 || a == 255)
                continue;
            pixels[i] = (byte)Math.Min(255, pixels[i] * 255 / a);
            pixels[i + 1] = (byte)Math.Min(255, pixels[i + 1] * 255 / a);
            pixels[i + 2] = (byte)Math.Min(255, pixels[i + 2] * 255 / a);
        }
    }
}
