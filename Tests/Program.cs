// Prueba del motor en una carpeta temporal propia: dotnet run --project Tests
using System.Diagnostics;
using DiskCleanerPro;

static void Check(bool ok, string what) { if (!ok) throw new Exception("FALLO: " + what); }

string root = Path.Combine(AppContext.BaseDirectory, "prueba-" + Guid.NewGuid().ToString("N"));
string P(string p) => Path.Combine(root, p);
void Make(string p, string text, int ageDays = 0)
{
    Directory.CreateDirectory(Path.GetDirectoryName(P(p))!);
    File.WriteAllText(P(p), text);
    File.SetCreationTime(P(p), DateTime.Now.AddDays(-ageDays));
    File.SetLastWriteTime(P(p), DateTime.Now.AddDays(-ageDays));
}
try
{
    // Limpieza: respeta edad, archivos en uso y enlaces hacia fuera
    Make(@"temp\sub\viejo.tmp", "x", 30);
    Make(@"temp\nuevo.tmp", "x");
    Make(@"temp\extraido.tmp", "x"); File.SetLastWriteTime(P(@"temp\extraido.tmp"), DateTime.Now.AddDays(-99));
    Make(@"temp\enuso.tmp", "x", 30);
    Make(@"fuera\documento.txt", "x", 30);
    Process.Start(new ProcessStartInfo("cmd", $"/c mklink /J \"{P(@"temp\enlace")}\" \"{P("fuera")}\"") { CreateNoWindow = true })!.WaitForExit();
    Check(Directory.Exists(P(@"temp\enlace")), "crear junction");
    var category = new Category("t", "", new Root(P("temp")));
    Engine.Scan(category, default);
    Check(category.Count == 2, $"solo viejo y enuso ({category.Count})");
    using (File.Open(P(@"temp\enuso.tmp"), FileMode.Open, FileAccess.Read, FileShare.None))
        Check(Engine.Clean(category, default) == new DeleteResult(1, 1, 1), "borra 1 y omite 1");
    Check(!Directory.Exists(P(@"temp\sub")) && Directory.Exists(P("temp")), "quita la subcarpeta vacía, no la raíz");
    Check(File.Exists(P(@"fuera\documento.txt")) && File.Exists(P(@"temp\nuevo.tmp")) && File.Exists(P(@"temp\extraido.tmp")), "conserva lo demás");

    // Duplicados: siempre queda una copia aunque se marquen todas
    Make(@"u\a.txt", "igual", 5); Make(@"u\b.txt", "igual"); Make(@"u\c.txt", "otro!"); Make(@"u\AppData\d.txt", "igual"); Make(@"u\.git\e.txt", "igual");
    var dup = Engine.Duplicates(P("u"), 1, default);
    Check(dup.Count == 2 && dup[0].Path.EndsWith("a.txt"), "duplicados sin AppData ni .git");
    dup.ForEach(i => i.Selected = true);
    var removed = new List<Item>();
    Engine.RecycleSelected(dup, removed);
    Check(removed.Count == 1 && File.Exists(P(@"u\a.txt")) && !File.Exists(P(@"u\b.txt")), "queda la más antigua");
    Check(Engine.LargeFiles(P("u"), 5, default).Count == 2, "archivos grandes");

    // Carpetas vacías: no borra una que dejó de estarlo
    Directory.CreateDirectory(P(@"u\v1")); Directory.CreateDirectory(P(@"u\v2"));
    var empty = Engine.EmptyFolders(P("u"), default);
    Check(empty.Count == 2, "carpetas vacías");
    empty.ForEach(i => i.Selected = true);
    Make(@"u\v2\x.txt", "x");
    Check(Engine.RecycleSelected(empty, []) == new DeleteResult(1, 0, 1), "omite la que ya no está vacía");

    foreach (string s in (string[])[@"C:\Windows", @"C:\Program Files\X", @"C:\Users\x\AppData\Local"]) Check(Engine.IsSystemPath(s), s);
    Check(!Engine.IsSystemPath(@"C:\Users\x\Documents"), "documentos permitidos");
    Console.WriteLine("OK");
}
finally
{
    if (Directory.Exists(P(@"temp\enlace"))) Directory.Delete(P(@"temp\enlace"));
    Directory.Delete(root, true);
}
