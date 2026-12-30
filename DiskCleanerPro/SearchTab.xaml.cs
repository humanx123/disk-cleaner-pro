using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DiskCleanerPro;

public enum SearchMode { LargeFiles, Duplicates, EmptyFolders }

public partial class SearchTab : UserControl
{
    private List<Item> _items = [];
    private SearchMode _mode;

    public SearchTab()
    {
        InitializeComponent();
        Folder.Text = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    public SearchMode Mode
    {
        get => _mode;
        set
        {
            _mode = value;
            MinSize.Text = value == SearchMode.LargeFiles ? "100" : "1";
            SizePanel.Visibility = value == SearchMode.EmptyFolders ? Visibility.Collapsed : Visibility.Visible;
            MarkButton.Content = value == SearchMode.Duplicates ? "Marcar copias (deja la más antigua)" : "Marcar todo";
            RecycleButton.Content = value == SearchMode.EmptyFolders ? "Eliminar marcadas" : "Enviar marcados a la Papelera";
        }
    }

    private MainWindow Main => (MainWindow)Window.GetWindow(this);

    private void ChooseFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog();
        if (dialog.ShowDialog() == true) Folder.Text = dialog.FolderName;
    }

    private async void Search(object sender, RoutedEventArgs e)
    {
        string root = Folder.Text.Trim();
        double mb = 0;
        if (!Path.IsPathFullyQualified(root) || !Directory.Exists(root)) { Main.Warn("La carpeta no existe."); return; }
        if (Engine.IsSystemPath(root)) { Main.Warn("Esa carpeta es de Windows o de tus programas. Elige otra."); return; }
        if (Mode != SearchMode.EmptyFolders && (!double.TryParse(MinSize.Text, out mb) || mb <= 0 || mb > 1e9))
        {
            Main.Warn("El tamaño mínimo no es válido.");
            return;
        }
        long min = (long)(mb * 1024 * 1024);
        Results.ItemsSource = _items = [];
        await Main.Run("Buscando…", token =>
        {
            var found = Mode switch
            {
                SearchMode.LargeFiles => Engine.LargeFiles(root, min, token),
                SearchMode.Duplicates => Engine.Duplicates(root, min, token),
                _ => Engine.EmptyFolders(root, token),
            };
            Dispatcher.Invoke(() => Results.ItemsSource = _items = found);
            return $"{found.Count:N0} resultados" + (Mode == SearchMode.EmptyFolders ? "" : $" ({Engine.Human(found.Sum(f => f.Size))})");
        });
    }

    private void MarkAll(object sender, RoutedEventArgs e)
    {
        string group = "";
        foreach (var item in _items)
        {
            item.Selected = Mode != SearchMode.Duplicates || item.Group == group;
            group = item.Group;
        }
    }

    private void UnmarkAll(object sender, RoutedEventArgs e) => _items.ForEach(i => i.Selected = false);

    private async void RecycleItems(object sender, RoutedEventArgs e)
    {
        var selected = _items.Where(i => i.Selected).ToList();
        if (selected.Count == 0) { Main.Warn("No hay nada marcado."); return; }
        string question = Mode == SearchMode.EmptyFolders
            ? $"¿Eliminar {selected.Count:N0} carpetas vacías?"
            : $"¿Enviar {selected.Count:N0} archivos ({Engine.Human(selected.Sum(i => i.Size))}) a la Papelera?";
        if (!Main.Confirm(question)) return;
        await Main.Run("Eliminando…", _ =>
        {
            var removed = new List<Item>();
            var r = Engine.RecycleSelected(_items, removed);
            Dispatcher.Invoke(() => Results.ItemsSource = _items = _items.Except(removed).ToList());
            return $"Eliminados: {r.Deleted:N0}. Omitidos: {r.Skipped:N0}."
                + (Mode == SearchMode.EmptyFolders ? "" : " Vacía la Papelera para recuperar el espacio.");
        });
    }

    private void OpenLocation(object sender, MouseButtonEventArgs e)
    {
        if (Results.SelectedItem is Item item) Process.Start("explorer.exe", $"/select,\"{item.Path}\"");
    }
}
