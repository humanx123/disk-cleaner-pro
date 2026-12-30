using System.ComponentModel;
using System.IO;
using System.IO.Enumeration;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace DiskCleanerPro;

public abstract class Selectable : INotifyPropertyChanged
{
    private bool _selected;
    public bool Selected
    {
        get => _selected;
        set { _selected = value; PropertyChanged?.Invoke(this, new(nameof(Selected))); }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
}

public class Item(string path, long size, DateTime modified, string group = "") : Selectable
{
    public string Path { get; } = path;
    public long Size { get; } = size;
    public DateTime Modified { get; } = modified;
    public string Group { get; } = group;
    public string SizeText => Engine.Human(Size);
}

public record Root(string Path, string Pattern = "*", int MinAgeDays = 7, bool Recurse = true);

public class Category(string name, string description, params Root[] roots) : Selectable
{
    public string Name { get; } = name;
    public string Description { get; } = description;
    public Root[] Roots { get; } = roots;
    public bool IsRecycleBin { get; init; }
    public List<Item> Files { get; set; } = [];
    public long Size { get; set; }
    public long Count { get; set; }
    public string SizeText => $"{Engine.Human(Size)} · {Count:N0} archivos";
}

public record DeleteResult(int Deleted, long Freed, int Skipped);

public static class Engine
{
    // RecallOnDataAccess: archivos de OneDrive que se descargarían al leerlos
    private const FileAttributes CloudOnly = (FileAttributes)0x400000 | FileAttributes.Offline;

    private static readonly HashSet<string> SkippedFolders = new(StringComparer.OrdinalIgnoreCase)
        { "AppData", "node_modules", "$RECYCLE.BIN", "System Volume Information", "Windows", "Windows.old",
          "Program Files", "Program Files (x86)", "ProgramData", "Recovery" };

    private static readonly HashSet<string> SkippedExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".sys", ".dll", ".vhd", ".vhdx", ".vmdk", ".vdi" };

    public static string Human(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double n = bytes;
        int i = 0;
        while (n >= 1024 && i < units.Length - 1) { n /= 1024; i++; }
        return $"{n:0.##} {units[i]}";
    }

    // ---------- Limpieza por categorías ----------

    public static List<Category> Categories()
    {
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        return
        [
            new("Archivos temporales", "De Windows y de tus programas, con más de 7 días",
                new(System.IO.Path.Combine(local, "Temp")), new(System.IO.Path.Combine(win, "Temp"))) { Selected = true },
            new("Caché de navegadores", "Edge, Chrome, Brave, Vivaldi, Opera y Firefox. Ciérralos antes de limpiar",
                BrowserCaches(local).ToArray()) { Selected = true },
            new("Descargas de Windows Update", "Instaladores de actualizaciones con más de 7 días",
                new Root(System.IO.Path.Combine(win, @"SoftwareDistribution\Download"))) { Selected = true },
            new("Registros y volcados", "Logs y volcados de memoria con más de 7 días",
                new(System.IO.Path.Combine(win, "Logs"), "*.log"), new(System.IO.Path.Combine(win, "Logs"), "*.etl"),
                new(System.IO.Path.Combine(win, "Minidump"), "*.dmp"),
                new(win, "MEMORY.DMP", Recurse: false),
                new(System.IO.Path.Combine(local, "CrashDumps"), "*.dmp")) { Selected = true },
            new("Informes de errores", "Reportes de fallos de Windows con más de 7 días",
                new(System.IO.Path.Combine(common, @"Microsoft\Windows\WER")),
                new(System.IO.Path.Combine(local, @"Microsoft\Windows\WER"))) { Selected = true },
            new("Miniaturas y sombreadores", "Windows los vuelve a crear cuando hacen falta",
                new(System.IO.Path.Combine(local, @"Microsoft\Windows\Explorer"), "thumbcache_*.db", 0),
                new(System.IO.Path.Combine(local, "D3DSCache"), MinAgeDays: 0)) { Selected = true },
            new("Papelera de reciclaje", "Vaciarla no se puede deshacer") { IsRecycleBin = true },
        ];
    }

    private static IEnumerable<Root> BrowserCaches(string local)
    {
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string[] chromium = [@"Microsoft\Edge\User Data", @"Google\Chrome\User Data",
                             @"BraveSoftware\Brave-Browser\User Data", @"Vivaldi\User Data"];
        var profiles = chromium.SelectMany(b => Subfolders(System.IO.Path.Combine(local, b)))
            .Append(System.IO.Path.Combine(local, @"Opera Software\Opera Stable"))
            .Append(System.IO.Path.Combine(roaming, @"Opera Software\Opera Stable"));
        foreach (string profile in profiles)
            foreach (string cache in (string[])["Cache", "Code Cache", "GPUCache"])
                yield return new(System.IO.Path.Combine(profile, cache), MinAgeDays: 0);
        foreach (string profile in Subfolders(System.IO.Path.Combine(local, @"Mozilla\Firefox\Profiles")))
            yield return new(System.IO.Path.Combine(profile, "cache2"), MinAgeDays: 0);
    }

    private static string[] Subfolders(string path)
    {
        try { return Directory.GetDirectories(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    public static void Scan(Category category, CancellationToken token)
    {
        category.Files = [];
        if (category.IsRecycleBin)
        {
            var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() };
            if (SHQueryRecycleBin(null, ref info) == 0) (category.Size, category.Count) = (info.i64Size, info.i64NumItems);
            return;
        }
        foreach (var root in category.Roots.Where(r => Directory.Exists(r.Path)))
        {
            // Sin seguir enlaces: una junction dentro de Temp podría apuntar a tus documentos
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = root.Recurse, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint
            };
            var limit = DateTime.Now.AddDays(-root.MinAgeDays);
            foreach (var file in new DirectoryInfo(root.Path).EnumerateFiles(root.Pattern, options))
            {
                token.ThrowIfCancellationRequested();
                // Un archivo recién extraído conserva su fecha vieja de modificación; la de creación es la real
                var newest = file.CreationTime > file.LastWriteTime ? file.CreationTime : file.LastWriteTime;
                if (newest <= limit) category.Files.Add(new(file.FullName, file.Length, file.LastWriteTime));
            }
        }
        category.Size = category.Files.Sum(f => f.Size);
        category.Count = category.Files.Count;
    }

    /// <summary>Borra solo los archivos que se escanearon. Los que están en uso se omiten.</summary>
    public static DeleteResult Clean(Category category, CancellationToken token)
    {
        if (category.IsRecycleBin)
        {
            if (category.Count == 0) return new(0, 0, 0);
            return SHEmptyRecycleBin(0, null, 1 | 2 | 4) == 0
                ? new((int)category.Count, category.Size, 0) : new(0, 0, (int)category.Count);
        }
        int deleted = 0, skipped = 0;
        long freed = 0;
        var roots = category.Roots.Select(r => r.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var file in category.Files)
        {
            if (token.IsCancellationRequested) break;
            try
            {
                File.Delete(file.Path);
                deleted++;
                freed += file.Size;
                string? parent = System.IO.Path.GetDirectoryName(file.Path);
                while (parent != null && !roots.Contains(parent) && !Directory.EnumerateFileSystemEntries(parent).Any())
                {
                    Directory.Delete(parent);
                    parent = System.IO.Path.GetDirectoryName(parent);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (File.Exists(file.Path)) skipped++;
            }
        }
        return new(deleted, freed, skipped);
    }

    // ---------- Búsquedas en carpetas del usuario ----------

    public static bool IsSystemPath(string path) =>
        System.IO.Path.GetFullPath(path).Split('\\').Any(SkippedFolders.Contains);

    private static IEnumerable<T> Walk<T>(string root, FileSystemEnumerable<T>.FindTransform transform,
        FileSystemEnumerable<T>.FindPredicate include) =>
        new FileSystemEnumerable<T>(root, transform, new EnumerationOptions
        {
            RecurseSubdirectories = true, IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System
        })
        {
            ShouldIncludePredicate = include,
            ShouldRecursePredicate = (ref FileSystemEntry e) => !Skip(e.FileName)
        };

    private static bool Skip(ReadOnlySpan<char> folder) => folder.StartsWith(".") || SkippedFolders.Contains(folder.ToString());

    private static IEnumerable<Item> Files(string root, long minSize) =>
        Walk(root, (ref FileSystemEntry e) => new Item(e.ToFullPath(), e.Length, e.LastWriteTimeUtc.LocalDateTime),
            (ref FileSystemEntry e) => !e.IsDirectory && e.Length >= minSize && (e.Attributes & CloudOnly) == 0
                && !SkippedExtensions.Contains(System.IO.Path.GetExtension(e.FileName).ToString()));

    public static List<Item> LargeFiles(string root, long minSize, CancellationToken token) =>
        Files(root, minSize).TakeWhile(_ => !token.IsCancellationRequested).OrderByDescending(f => f.Size).ToList();

    public static List<Item> Duplicates(string root, long minSize, CancellationToken token)
    {
        var result = new List<Item>();
        int group = 0;
        var sameSize = Files(root, minSize).TakeWhile(_ => !token.IsCancellationRequested)
            .GroupBy(f => f.Size).Where(g => g.Count() > 1).OrderByDescending(g => g.Key).ToList();
        foreach (var candidates in sameSize)
        {
            if (token.IsCancellationRequested) break;
            foreach (var same in candidates.GroupBy(f => Hash(f.Path)).Where(g => g.Key != "" && g.Count() > 1))
            {
                group++;
                result.AddRange(same.OrderBy(f => f.Modified).Select(f => new Item(f.Path, f.Size, f.Modified, $"{group}")));
            }
        }
        return result;
    }

    private static string Hash(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return ""; }
    }

    public static List<Item> EmptyFolders(string root, CancellationToken token) =>
        Walk(root, (ref FileSystemEntry e) => new Item(e.ToFullPath(), 0, e.LastWriteTimeUtc.LocalDateTime),
            (ref FileSystemEntry e) => e.IsDirectory && !Skip(e.FileName))
        .TakeWhile(_ => !token.IsCancellationRequested).Where(f => IsEmpty(f.Path)).ToList();

    private static bool IsEmpty(string path)
    {
        try { return !Directory.EnumerateFileSystemEntries(path).Any(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Manda los marcados a la Papelera. De cada grupo de duplicados siempre queda una copia.</summary>
    public static DeleteResult RecycleSelected(IReadOnlyCollection<Item> all, List<Item> removed)
    {
        var protectedCopies = all.Where(i => i.Group != "").GroupBy(i => i.Group)
            .Where(g => !g.Any(i => !i.Selected && File.Exists(i.Path)))
            .Select(g => g.First(i => i.Selected)).ToHashSet();
        int skipped = 0;
        foreach (var item in all.Where(i => i.Selected))
        {
            if (protectedCopies.Contains(item)) { skipped++; continue; }
            try
            {
                // Directory.Delete falla si la carpeta ya no está vacía
                if (Directory.Exists(item.Path)) Directory.Delete(item.Path);
                else Recycle(item.Path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            if (File.Exists(item.Path) || Directory.Exists(item.Path)) skipped++;
            else removed.Add(item);
        }
        return new(removed.Count, removed.Sum(i => i.Size), skipped);
    }

    private static void Recycle(string path)
    {
        var op = new SHFILEOPSTRUCT
        {
            wFunc = 3,
            pFrom = path + "\0\0",
            // ALLOWUNDO | NOCONFIRMATION | SILENT | NOERRORUI | WANTNUKEWARNING (avisa si no cabe en la Papelera)
            fFlags = 0x40 | 0x10 | 0x4 | 0x400 | 0x4000
        };
        SHFileOperation(ref op);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public nint hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;
        public int fAnyOperationsAborted;
        public nint hNameMappings;
        public string? lpszProgressTitle;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SHQUERYRBINFO { public int cbSize; public long i64Size; public long i64NumItems; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBin(string? root, ref SHQUERYRBINFO info);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(nint hwnd, string? root, uint flags);
}
