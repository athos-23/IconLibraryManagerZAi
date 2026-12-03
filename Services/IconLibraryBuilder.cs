using System.IO;
using IconLibraryManager.Models;

namespace IconLibraryManager.Services;

/// <summary>Immagine singola da includere come risorsa RT_ICON nel file .icl.</summary>
public sealed class IclImage
{
    /// <summary>Identificativo della risorsa RT_ICON (stabile).</summary>
    public int ResourceId { get; set; }

    /// <summary>Larghezza in pixel (256 = 0 nel byte della directory di gruppo).</summary>
    public int Width { get; set; }

    /// <summary>Altezza in pixel (256 = 0 nel byte della directory di gruppo).</summary>
    public int Height { get; set; }

    /// <summary>Numero di colori della palette (0 per 32 bit).</summary>
    public byte ColorCount { get; set; }

    public ushort Planes { get; set; } = 1;

    public ushort BitCount { get; set; } = 32;

    /// <summary>Dati dell'immagine (BITMAPINFOHEADER + XOR + AND, oppure PNG).</summary>
    public byte[] Data { get; set; } = Array.Empty<byte>();
}

/// <summary>Gruppo icone (risorsa RT_GROUP_ICON) che fa riferimento alle immagini RT_ICON.</summary>
public sealed class IclIconGroup
{
    /// <summary>Identificativo del gruppo (stabile, uno per icona del catalogo).</summary>
    public int GroupResourceId { get; set; }

    public List<IclImage> Images { get; } = new();
}

/// <summary>
/// Motore di generazione delle librerie .icl.
/// Costruisce da zero un file PE (Portable Executable) valido con una sezione .rsrc
/// contenente risorse RT_ICON (singole immagini) e RT_GROUP_ICON (gruppi),
/// compatibile con la finestra di selezione icone di Windows 11.
/// Non usa Resource Hacker né altri strumenti esterni.
/// </summary>
public static class IconLibraryBuilder
{
    private const ushort MachineI386 = 0x014C;
    private const int ResourceTypeIcon = 3;        // RT_ICON
    private const int ResourceTypeGroupIcon = 14;  // RT_GROUP_ICON
    private const int SectionAlignment = 0x1000;
    private const int FileAlignment = 0x200;
    private const int SizeOfHeaders = 0x200;
    private const int ResourceSectionRva = 0x1000;
    private const int ImageBase = 0x10000000;
    private const ushort LangId = 0x0409;

    /// <summary>Costruisce il file .icl a partire dai gruppi di icone.</summary>
    public static byte[] Build(IEnumerable<IclIconGroup> groups)
    {
        var list = (groups ?? Enumerable.Empty<IclIconGroup>())
            .Where(g => g.Images.Count > 0)
            .OrderBy(g => g.GroupResourceId)
            .ToList();
        foreach (var g in list)
            g.Images.Sort((a, b) => a.ResourceId.CompareTo(b.ResourceId));

        int totalImages = list.Sum(g => g.Images.Count);
        byte[] blob = totalImages == 0 ? BuildEmptyResourceBlob() : BuildResourceBlob(list, totalImages);
        return BuildPeFile(blob);
    }

    /// <summary>Costruisce il file .icl della libreria a partire dal catalogo e dai file ICO convertiti.</summary>
    public static byte[] BuildFromLibrary(IconLibrary library)
    {
        var groups = new List<IclIconGroup>();
        foreach (var icon in library.Icons.OrderBy(i => i.GroupResourceId))
        {
            try
            {
                string path = Path.Combine(library.DirectoryPath, icon.ConvertedFile.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(path))
                    continue;

                var doc = IcoDocument.Parse(File.ReadAllBytes(path));
                if (doc.Entries.Count == 0)
                    continue;
                doc.SortBySize();

                var group = new IclIconGroup { GroupResourceId = icon.GroupResourceId };
                for (int i = 0; i < doc.Entries.Count; i++)
                {
                    var entry = doc.Entries[i];
                    int size = Math.Max(entry.Width, entry.Height);

                    // l'ID risorsa stabile è quello registrato nel catalogo
                    var match = icon.Images.FirstOrDefault(m => m.Size == size);
                    int resourceId = match?.ResourceId
                        ?? (i < icon.Images.Count ? icon.Images[i].ResourceId : library.NextImageResourceId++);

                    group.Images.Add(new IclImage
                    {
                        ResourceId = resourceId,
                        Width = entry.Width,
                        Height = entry.Height,
                        ColorCount = entry.ColorCount,
                        Planes = entry.Planes == 0 ? (ushort)1 : entry.Planes,
                        BitCount = entry.BitCount == 0 ? (ushort)32 : entry.BitCount,
                        Data = entry.Data,
                    });
                }
                groups.Add(group);
            }
            catch
            {
                // icona corrotta o mancante: si salta senza bloccare la generazione dell'intera libreria
            }
        }
        return Build(groups);
    }

    /// <summary>Genera (o rigenera) il file .icl della libreria sul disco.</summary>
    public static void WriteLibraryIcl(IconLibrary library)
    {
        Directory.CreateDirectory(library.DirectoryPath);
        byte[] pe = BuildFromLibrary(library);
        File.WriteAllBytes(library.IclPath, pe);
    }

    // ---------------- Blocco risorse ----------------

    private static byte[] BuildEmptyResourceBlob()
    {
        using var ms = new MemoryStream();
        WriteDirectoryHeader(ms, 0);
        return ms.ToArray();
    }

    private static byte[] BuildResourceBlob(List<IclIconGroup> groups, int totalImages)
    {
        // dati dei gruppi (GRPICONDIR), necessari prima del calcolo degli offset
        var groupDatas = groups.Select(BuildGroupData).ToArray();

        // ---- 1. calcolo degli offset di tutte le strutture ----
        // Albero standard a tre livelli: ROOT → TIPO → NOME/ID → LINGUA → data entry.
        // Per ogni immagine/gruppo esiste una sola directory di lingua con una voce
        // che punta alla data entry. I nomi delle risorse sono gli ID del catalogo.
        int cursor = 0;
        cursor += DirectorySize(2);                    // directory radice (2 tipi)
        int iconTypeDir = cursor; cursor += DirectorySize(totalImages);
        int groupTypeDir = cursor; cursor += DirectorySize(groups.Count);

        var imageLangDirs = new int[totalImages];      // una directory di lingua per immagine
        int idx = 0;
        foreach (var g in groups)
        {
            foreach (var _ in g.Images)
            {
                imageLangDirs[idx] = cursor; cursor += DirectorySize(1);
                idx++;
            }
        }

        var groupLangDirs = new int[groups.Count];     // una directory di lingua per gruppo
        for (int i = 0; i < groups.Count; i++)
        {
            groupLangDirs[i] = cursor; cursor += DirectorySize(1);
        }

        int dataEntriesOffset = cursor;
        cursor += 16 * (totalImages + groups.Count);

        var imageDataOffsets = new int[totalImages];
        idx = 0;
        foreach (var g in groups)
        {
            foreach (var img in g.Images)
            {
                cursor = Align4(cursor);
                imageDataOffsets[idx++] = cursor;
                cursor += img.Data.Length;
            }
        }

        var groupDataOffsets = new int[groups.Count];
        for (int i = 0; i < groups.Count; i++)
        {
            cursor = Align4(cursor);
            groupDataOffsets[i] = cursor;
            cursor += groupDatas[i].Length;
        }

        // ---- 2. scrittura del blob (l'ordine deve coincidere con gli offset calcolati) ----
        using var ms = new MemoryStream();

        // directory radice: due tipi (RT_ICON prima, RT_GROUP_ICON dopo — ordine crescente per ID)
        WriteDirectoryHeader(ms, 2);
        WriteDirectoryEntry(ms, ResourceTypeIcon, 0x80000000u | (uint)iconTypeDir);
        WriteDirectoryEntry(ms, ResourceTypeGroupIcon, 0x80000000u | (uint)groupTypeDir);

        // directory del tipo RT_ICON: le voci (ID delle immagini) puntano alle directory di lingua
        WriteDirectoryHeader(ms, totalImages);
        idx = 0;
        foreach (var g in groups)
        {
            foreach (var img in g.Images)
            {
                WriteDirectoryEntry(ms, img.ResourceId, 0x80000000u | (uint)imageLangDirs[idx]);
                idx++;
            }
        }

        // directory del tipo RT_GROUP_ICON
        WriteDirectoryHeader(ms, groups.Count);
        for (int i = 0; i < groups.Count; i++)
            WriteDirectoryEntry(ms, groups[i].GroupResourceId, 0x80000000u | (uint)groupLangDirs[i]);

        // directory di lingua delle immagini: una voce (LANGID) che punta alla data entry
        idx = 0;
        foreach (var g in groups)
        {
            foreach (var _ in g.Images)
            {
                WriteDirectoryHeader(ms, 1);
                WriteDirectoryEntry(ms, LangId, (uint)(dataEntriesOffset + idx * 16));
                idx++;
            }
        }

        // directory di lingua dei gruppi: una voce (LANGID) che punta alla data entry
        for (int i = 0; i < groups.Count; i++)
        {
            WriteDirectoryHeader(ms, 1);
            WriteDirectoryEntry(ms, LangId, (uint)(dataEntriesOffset + (totalImages + i) * 16));
        }

        // data entries (16 byte ciascuna): immagini prima, gruppi dopo.
        // Il campo OffsetToData è un RVA nella spazio indirizzi della sezione:
        // come nei PE reali NON include l'ImageBase.
        idx = 0;
        foreach (var g in groups)
        {
            foreach (var img in g.Images)
            {
                WriteDataEntry(ms, (uint)(ResourceSectionRva + imageDataOffsets[idx]), (uint)img.Data.Length);
                idx++;
            }
        }
        for (int i = 0; i < groups.Count; i++)
            WriteDataEntry(ms, (uint)(ResourceSectionRva + groupDataOffsets[i]), (uint)groupDatas[i].Length);

        // blocchi dati (allineati a 4 byte)
        foreach (var g in groups)
        {
            foreach (var img in g.Images)
            {
                PadToAlign4(ms);
                ms.Write(img.Data, 0, img.Data.Length);
            }
        }
        for (int i = 0; i < groups.Count; i++)
        {
            PadToAlign4(ms);
            ms.Write(groupDatas[i], 0, groupDatas[i].Length);
        }

        return ms.ToArray();
    }

    /// <summary>Costruisce la struttura GRPICONDIR (header + 14 byte per immagine).</summary>
    private static byte[] BuildGroupData(IclIconGroup group)
    {
        using var ms = new MemoryStream();
        WriteU16(ms, 0);                                   // riservato
        WriteU16(ms, 1);                                   // tipo = icona
        WriteU16(ms, (ushort)group.Images.Count);
        foreach (var img in group.Images)
        {
            ms.WriteByte(img.Width >= 256 ? (byte)0 : (byte)Math.Clamp(img.Width, 1, 255));
            ms.WriteByte(img.Height >= 256 ? (byte)0 : (byte)Math.Clamp(img.Height, 1, 255));
            ms.WriteByte(img.ColorCount);
            ms.WriteByte(0);                               // riservato
            WriteU16(ms, img.Planes);
            WriteU16(ms, img.BitCount);
            WriteU32(ms, (uint)img.Data.Length);
            WriteU16(ms, (ushort)img.ResourceId);
        }
        return ms.ToArray();
    }

    // ---------------- File PE ----------------

    /// <summary>Assembla il file PE completo: header DOS, header PE, opzionale PE32, tabella sezioni, .rsrc.</summary>
    private static byte[] BuildPeFile(byte[] blob)
    {
        int rawSize = Align(blob.Length, FileAlignment);
        int virtualSize = Align(blob.Length, SectionAlignment);
        int sizeOfImage = ResourceSectionRva + virtualSize;
        uint timestamp = (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        using var ms = new MemoryStream();

        // ---- header DOS (0x80 byte) con stub classico ----
        var dos = new byte[0x80];
        dos[0] = (byte)'M';
        dos[1] = (byte)'Z';
        dos[0x3C] = 0x80; // e_lfanew
        byte[] stub = System.Text.Encoding.ASCII.GetBytes("This program cannot be run in DOS mode.\r\r\n$");
        Array.Copy(stub, 0, dos, 0x40, stub.Length);
        ms.Write(dos, 0, dos.Length);

        // ---- firma PE ----
        ms.Write(new byte[] { (byte)'P', (byte)'E', 0, 0 });

        // ---- COFF header (20 byte) ----
        WriteU16(ms, MachineI386);
        WriteU16(ms, 1);              // NumberOfSections
        WriteU32(ms, timestamp);      // TimeDateStamp
        WriteU32(ms, 0);              // PointerToSymbolTable
        WriteU32(ms, 0);              // NumberOfSymbols
        WriteU16(ms, 0xE0);           // SizeOfOptionalHeader (PE32)
        WriteU16(ms, 0x2102);         // Characteristics: EXECUTABLE_IMAGE | DLL | 32BIT_MACHINE

        // ---- Optional header PE32 (224 byte) ----
        WriteU16(ms, 0x010B);         // Magic = PE32
        ms.WriteByte(14);             // MajorLinkerVersion
        ms.WriteByte(0);              // MinorLinkerVersion
        WriteU32(ms, 0);              // SizeOfCode
        WriteU32(ms, (uint)rawSize);  // SizeOfInitializedData
        WriteU32(ms, 0);              // SizeOfUninitializedData
        WriteU32(ms, 0);              // AddressOfEntryPoint (nessun punto d'ingresso: libreria di sole risorse)
        WriteU32(ms, ResourceSectionRva); // BaseOfCode
        WriteU32(ms, ResourceSectionRva); // BaseOfData
        WriteU32(ms, ImageBase);
        WriteU32(ms, SectionAlignment);
        WriteU32(ms, FileAlignment);
        WriteU16(ms, 6); WriteU16(ms, 0);   // Major/MinorOperatingSystemVersion (6.0)
        WriteU16(ms, 1); WriteU16(ms, 0);   // Major/MinorImageVersion (1.0)
        WriteU16(ms, 6); WriteU16(ms, 0);   // Major/MinorSubsystemVersion (6.0)
        WriteU32(ms, 0);              // Win32VersionValue
        WriteU32(ms, (uint)sizeOfImage);
        WriteU32(ms, SizeOfHeaders);
        WriteU32(ms, 0);              // CheckSum (non verificato dal loader per le DLL)
        WriteU16(ms, 2);              // Subsystem = Windows GUI
        WriteU16(ms, 0);              // DllCharacteristics
        WriteU32(ms, 0x100000); WriteU32(ms, 0x1000);   // Stack reserve/commit
        WriteU32(ms, 0x100000); WriteU32(ms, 0x1000);   // Heap reserve/commit
        WriteU32(ms, 0);              // LoaderFlags
        WriteU32(ms, 16);             // NumberOfRvaAndSizes

        // data directories (16 x 8 byte): solo la directory risorse (indice 2) è valorizzata
        for (int i = 0; i < 16; i++)
        {
            if (i == 2)
            {
                WriteU32(ms, ResourceSectionRva);
                WriteU32(ms, (uint)blob.Length);
            }
            else
            {
                WriteU32(ms, 0);
                WriteU32(ms, 0);
            }
        }

        // ---- tabella delle sezioni: una sola sezione .rsrc ----
        ms.Write(new byte[] { 0x2E, 0x72, 0x73, 0x72, 0x63, 0, 0, 0 }); // ".rsrc"
        WriteU32(ms, (uint)blob.Length);   // VirtualSize
        WriteU32(ms, ResourceSectionRva);  // VirtualAddress
        WriteU32(ms, (uint)rawSize);       // SizeOfRawData
        WriteU32(ms, SizeOfHeaders);       // PointerToRawData
        WriteU32(ms, 0);                   // PointerToRelocations
        WriteU32(ms, 0);                   // PointerToLinenumbers
        WriteU16(ms, 0);                   // NumberOfRelocations
        WriteU16(ms, 0);                   // NumberOfLinenumbers
        WriteU32(ms, 0x40000040);          // Characteristics: CNT_INITIALIZED_DATA | MEM_READ

        // ---- riempimento fino a SizeOfHeaders ----
        while (ms.Position < SizeOfHeaders)
            ms.WriteByte(0);

        // ---- blocco risorse ----
        ms.Write(blob, 0, blob.Length);

        // ---- riempimento fino a SizeOfRawData ----
        while (ms.Position < SizeOfHeaders + rawSize)
            ms.WriteByte(0);

        return ms.ToArray();
    }

    // ---------------- Primitive di scrittura (little-endian) ----------------

    private static int DirectorySize(int entries) => 16 + 8 * entries;

    private static int Align(int value, int alignment) => (value + alignment - 1) / alignment * alignment;

    private static int Align4(int value) => (value + 3) & ~3;

    private static void PadToAlign4(MemoryStream ms)
    {
        int pad = Align4((int)ms.Position) - (int)ms.Position;
        for (int i = 0; i < pad; i++)
            ms.WriteByte(0);
    }

    private static void WriteDirectoryHeader(MemoryStream ms, int idEntries)
    {
        WriteU32(ms, 0);                     // Characteristics
        WriteU32(ms, 0);                     // TimeDateStamp
        WriteU16(ms, 0);                     // MajorVersion
        WriteU16(ms, 0);                     // MinorVersion
        WriteU16(ms, 0);                     // NumberOfNamedEntries
        WriteU16(ms, (ushort)idEntries);     // NumberOfIdEntries
    }

    private static void WriteDirectoryEntry(MemoryStream ms, int id, uint offsetOrRva)
    {
        WriteU32(ms, (uint)id);
        WriteU32(ms, offsetOrRva);
    }

    private static void WriteDataEntry(MemoryStream ms, uint rva, uint size)
    {
        WriteU32(ms, rva);
        WriteU32(ms, size);
        WriteU32(ms, 0); // CodePage
        WriteU32(ms, 0); // Reserved
    }

    private static void WriteU16(MemoryStream ms, ushort v)
    {
        ms.WriteByte((byte)v);
        ms.WriteByte((byte)(v >> 8));
    }

    private static void WriteU32(MemoryStream ms, uint v)
    {
        ms.WriteByte((byte)v);
        ms.WriteByte((byte)(v >> 8));
        ms.WriteByte((byte)(v >> 16));
        ms.WriteByte((byte)(v >> 24));
    }
}
