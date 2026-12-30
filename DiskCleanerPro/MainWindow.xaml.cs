using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace DiskCleanerPro;

public partial class MainWindow : Window
{
    private readonly List<Category> _categories = Engine.Categories();
    private CancellationTokenSource? _cancel;

    public MainWindow()
    {
        InitializeComponent();
        CategoryList.ItemsSource = _categories;
        if (Environment.IsPrivilegedProcess) AdminButton.Visibility = Visibility.Collapsed;
        ShowDrives();
    }

    private void ShowDrives() => Drives.Text = string.Join("     ", DriveInfo.GetDrives()
        .Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable)
        .Select(d => { try { return $"{d.Name}  {Engine.Human(d.AvailableFreeSpace)} libres de {Engine.Human(d.TotalSize)}"; }
                       catch (IOException) { return d.Name; } }));

    public void Warn(string message) => MessageBox.Show(this, message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);

    public bool Confirm(string message) => MessageBox.Show(this, message, Title, MessageBoxButton.YesNo,
        MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    /// <summary>Ejecuta un trabajo en segundo plano con la interfaz bloqueada y muestra su resumen.</summary>
    public async Task Run(string message, Func<CancellationToken, string> work)
    {
        using var cancel = _cancel = new CancellationTokenSource();
        Tabs.IsEnabled = false;
        CancelButton.IsEnabled = Progress.IsIndeterminate = true;
        Status.Text = message;
        try
        {
            string summary = await Task.Run(() => work(cancel.Token));
            Status.Text = cancel.IsCancellationRequested ? $"Detenido. {summary}" : summary;
        }
        catch (OperationCanceledException) { Status.Text = "Detenido."; }
        catch (Exception e) { Status.Text = $"Error: {e.Message}"; }
        _cancel = null;
        Tabs.IsEnabled = true;
        CancelButton.IsEnabled = Progress.IsIndeterminate = false;
        ShowDrives();
    }

    private void Cancel(object sender, RoutedEventArgs e) => _cancel?.Cancel();

    private async void ScanCategories(object sender, RoutedEventArgs e)
    {
        CleanButton.IsEnabled = false;
        await Run("Analizando…", token =>
        {
            foreach (var category in _categories) Engine.Scan(category, token);
            return $"Puedes recuperar hasta {Engine.Human(_categories.Sum(c => c.Size))}.";
        });
        CategoryList.Items.Refresh();
        CleanButton.IsEnabled = true;
    }

    private async void CleanCategories(object sender, RoutedEventArgs e)
    {
        var selected = _categories.Where(c => c.Selected && c.Count > 0).ToList();
        if (selected.Count == 0) { Warn("No hay nada que limpiar en lo marcado."); return; }
        if (!Confirm($"Se borrarán {selected.Sum(c => c.Count):N0} archivos ({Engine.Human(selected.Sum(c => c.Size))}) "
            + $"de forma permanente:\n\n{string.Join("\n", selected.Select(c => "• " + c.Name))}\n\n¿Continuar?")) return;
        CleanButton.IsEnabled = false;
        await Run("Limpiando…", token =>
        {
            var results = selected.Select(c => Engine.Clean(c, token)).ToList();
            foreach (var category in selected) Engine.Scan(category, CancellationToken.None);
            return $"Liberados {Engine.Human(results.Sum(r => r.Freed))} en {results.Sum(r => r.Deleted):N0} archivos. "
                + $"Omitidos por estar en uso o sin permiso: {results.Sum(r => r.Skipped):N0}.";
        });
        CategoryList.Items.Refresh();
        CleanButton.IsEnabled = true;
    }

    private void RestartAsAdmin(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" });
            Close();
        }
        catch (Win32Exception) { }  // el usuario rechazó el permiso
    }
}
