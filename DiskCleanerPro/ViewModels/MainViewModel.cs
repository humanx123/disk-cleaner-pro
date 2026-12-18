using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using DiskCleanerPro.Models;
using DiskCleanerPro.Services;

namespace DiskCleanerPro.ViewModels
{
    public class MainViewModel : BaseViewModel
    {
        private readonly IScannerService _scannerService;
        private readonly ICleanerService _cleanerService;
        private readonly IDriveService _driveService;
        private readonly ISettingsService _settingsService;
        private readonly INotificationService _notificationService;

        private ObservableCollection<ScanCategory> _categories;
        private ObservableCollection<DriveInfoModel> _drives;
        private ObservableCollection<LargeFileItem> _largeFiles;
        private ObservableCollection<DuplicateFileGroup> _duplicateGroups;
        private ObservableCollection<EmptyFolderItem> _emptyFolders;
        private ObservableCollection<ScanResult> _foundFiles;

        private ScanState _currentScanState;
        private double _overallProgress;
        private string _statusMessage;
        private string _currentCategory;
        private long _totalSpaceFound;
        private int _totalFilesFound;
        private bool _isScanning;
        private bool _isCleaning;
        private bool _showDetails;
        private ScanCategory _selectedCategory;
        private DriveInfoModel _selectedDrive;
        private CleanupSettings _settings;
        private CancellationTokenSource _cancellationTokenSource;

        public MainViewModel(
            IScannerService scannerService,
            ICleanerService cleanerService,
            IDriveService driveService,
            ISettingsService settingsService,
            INotificationService notificationService)
        {
            _scannerService = scannerService;
            _cleanerService = cleanerService;
            _driveService = driveService;
            _settingsService = settingsService;
            _notificationService = notificationService;

            _categories = new ObservableCollection<ScanCategory>();
            _drives = new ObservableCollection<DriveInfoModel>();
            _largeFiles = new ObservableCollection<LargeFileItem>();
            _duplicateGroups = new ObservableCollection<DuplicateFileGroup>();
            _emptyFolders = new ObservableCollection<EmptyFolderItem>();
            _foundFiles = new ObservableCollection<ScanResult>();

            _scannerService.CategoryProgressChanged += OnCategoryProgressChanged;
            _scannerService.StatusChanged += OnStatusChanged;
            _scannerService.OverallProgressChanged += OnOverallProgressChanged;
            _scannerService.FileFound += OnFileFound;

            _cleanerService.StatusChanged += OnCleanerStatusChanged;
            _cleanerService.ProgressChanged += OnCleanerProgressChanged;
            _cleanerService.CategoryCompleted += OnCategoryCompleted;

            _driveService.DrivesChanged += OnDrivesChanged;

            // Commands
            StartScanCommand = new AsyncRelayCommand(StartScanAsync, _ => !_isScanning && !_isCleaning);
            CancelScanCommand = new AsyncRelayCommand(CancelScanAsync, _ => _isScanning);
            StartCleanupCommand = new AsyncRelayCommand(StartCleanupAsync, _ => !_isScanning && !_isCleaning && _categories.Any(c => c.IsSelected && c.TotalSize > 0));
            CancelCleanupCommand = new AsyncRelayCommand(CancelCleanupAsync, _ => _isCleaning);
            SelectAllCategoriesCommand = new RelayCommand(SelectAllCategories);
            DeselectAllCategoriesCommand = new RelayCommand(DeselectAllCategories);
            ToggleCategoryCommand = new RelayCommand<ScanCategory>(ToggleCategory);
            OpenSettingsCommand = new RelayCommand(OpenSettings);
            RefreshDrivesCommand = new AsyncRelayCommand(RefreshDrivesAsync);
            FindLargeFilesCommand = new AsyncRelayCommand(FindLargeFilesAsync);
            FindDuplicatesCommand = new AsyncRelayCommand(FindDuplicatesAsync);
            FindEmptyFoldersCommand = new AsyncRelayCommand(FindEmptyFoldersAsync);
            SelectAllLargeFilesCommand = new RelayCommand(SelectAllLargeFiles);
            DeselectAllLargeFilesCommand = new RelayCommand(DeselectAllLargeFiles);
            DeleteSelectedLargeFilesCommand = new AsyncRelayCommand(DeleteSelectedLargeFilesAsync);
            SelectAllDuplicatesCommand = new RelayCommand(SelectAllDuplicates);
            DeselectAllDuplicatesCommand = new RelayCommand(DeselectAllDuplicates);
            DeleteSelectedDuplicatesCommand = new AsyncRelayCommand(DeleteSelectedDuplicatesAsync);
            SelectAllEmptyFoldersCommand = new RelayCommand(SelectAllEmptyFolders);
            DeselectAllEmptyFoldersCommand = new RelayCommand(DeselectAllEmptyFolders);
            DeleteSelectedEmptyFoldersCommand = new AsyncRelayCommand(DeleteSelectedEmptyFoldersAsync);
            OpenFileLocationCommand = new RelayCommand<string>(OpenFileLocation);
            OpenFolderLocationCommand = new RelayCommand<string>(OpenFolderLocation);

            _ = InitializeAsync();
        }

        public ObservableCollection<ScanCategory> Categories
        {
            get => _categories;
            set => SetProperty(ref _categories, value);
        }

        public ObservableCollection<DriveInfoModel> Drives
        {
            get => _drives;
            set => SetProperty(ref _drives, value);
        }

        public ObservableCollection<LargeFileItem> LargeFiles
        {
            get => _largeFiles;
            set => SetProperty(ref _largeFiles, value);
        }

        public ObservableCollection<DuplicateFileGroup> DuplicateGroups
        {
            get => _duplicateGroups;
            set => SetProperty(ref _duplicateGroups, value);
        }

        public ObservableCollection<EmptyFolderItem> EmptyFolders
        {
            get => _emptyFolders;
            set => SetProperty(ref _emptyFolders, value);
        }

        public ObservableCollection<ScanResult> FoundFiles
        {
            get => _foundFiles;
            set => SetProperty(ref _foundFiles, value);
        }

        public ScanState CurrentScanState
        {
            get => _currentScanState;
            set => SetProperty(ref _currentScanState, value);
        }

        public double OverallProgress
        {
            get => _overallProgress;
            set => SetProperty(ref _overallProgress, value);
        }

        public string StatusMessage
        {
            get => _statusMessage;
            set => SetProperty(ref _statusMessage, value);
        }

        public string CurrentCategory
        {
            get => _currentCategory;
            set => SetProperty(ref _currentCategory, value);
        }

        public long TotalSpaceFound
        {
            get => _totalSpaceFound;
            set => SetProperty(ref _totalSpaceFound, value);
        }

        public string FormattedTotalSpaceFound => ByteSizeConverter.FormatBytes(TotalSpaceFound);

        public int TotalFilesFound
        {
            get => _totalFilesFound;
            set => SetProperty(ref _totalFilesFound, value);
        }

        public bool IsScanning
        {
            get => _isScanning;
            set => SetProperty(ref _isScanning, value);
        }

        public bool IsCleaning
        {
            get => _isCleaning;
            set => SetProperty(ref _isCleaning, value);
        }

        public bool ShowDetails
        {
            get => _showDetails;
            set => SetProperty(ref _showDetails, value);
        }

        public ScanCategory SelectedCategory
        {
            get => _selectedCategory;
            set
            {
                if (SetProperty(ref _selectedCategory, value))
                {
                    if (value != null)
                    {
                        LoadCategoryFiles(value);
                    }
                }
            }
        }

        public DriveInfoModel SelectedDrive
        {
            get => _selectedDrive;
            set => SetProperty(ref _selectedDrive, value);
        }

        public CleanupSettings Settings
        {
            get => _settings;
            set => SetProperty(ref _settings, value);
        }

        // Commands
        public ICommand StartScanCommand { get; }
        public ICommand CancelScanCommand { get; }
        public ICommand StartCleanupCommand { get; }
        public ICommand CancelCleanupCommand { get; }
        public ICommand SelectAllCategoriesCommand { get; }
        public ICommand DeselectAllCategoriesCommand { get; }
        public ICommand ToggleCategoryCommand { get; }
        public ICommand OpenSettingsCommand { get; }
        public ICommand RefreshDrivesCommand { get; }
        public ICommand FindLargeFilesCommand { get; }
        public ICommand FindDuplicatesCommand { get; }
        public ICommand FindEmptyFoldersCommand { get; }
        public ICommand SelectAllLargeFilesCommand { get; }
        public ICommand DeselectAllLargeFilesCommand { get; }
        public ICommand DeleteSelectedLargeFilesCommand { get; }
        public ICommand SelectAllDuplicatesCommand { get; }
        public ICommand DeselectAllDuplicatesCommand { get; }
        public ICommand DeleteSelectedDuplicatesCommand { get; }
        public ICommand SelectAllEmptyFoldersCommand { get; }
        public ICommand DeselectAllEmptyFoldersCommand { get; }
        public ICommand DeleteSelectedEmptyFoldersCommand { get; }
        public ICommand OpenFileLocationCommand { get; }
        public ICommand OpenFolderLocationCommand { get; }

        private async Task InitializeAsync()
        {
            await _settingsService.LoadAsync();
            Settings = _settingsService.Settings;
            await RefreshDrivesAsync();
        }

        private async Task RefreshDrivesAsync()
        {
            var drives = await _driveService.GetDrivesAsync();
            Drives.Clear();
            foreach (var drive in drives)
                Drives.Add(drive);

            if (SelectedDrive == null && Drives.Any())
                SelectedDrive = Drives.First();
        }

        private async Task StartScanAsync(object parameter)
        {
            _cancellationTokenSource = new CancellationTokenSource();
            IsScanning = true;
            CurrentScanState = ScanState.Scanning;
            OverallProgress = 0;
            TotalSpaceFound = 0;
            TotalFilesFound = 0;
            FoundFiles.Clear();
            StatusMessage = "Iniciando escaneo...";

            foreach (var cat in Categories)
            {
                cat.State = ScanState.Idle;
                cat.TotalSize = 0;
                cat.FileCount = 0;
            }

            try
            {
                var categories = await _scannerService.ScanAsync(Settings, _cancellationTokenSource.Token);

                Categories.Clear();
                foreach (var cat in categories)
                    Categories.Add(cat);

                TotalSpaceFound = Categories.Where(c => c.IsSelected).Sum(c => c.TotalSize);
                TotalFilesFound = Categories.Where(c => c.IsSelected).Sum(c => c.FileCount);

                CurrentScanState = ScanState.Completed;
                StatusMessage = "Escaneo completado";

                _notificationService.ShowScanCompleted(
                    $"Se encontraron {TotalFilesFound} archivos",
                    TotalSpaceFound);
            }
            catch (OperationCanceledException)
            {
                CurrentScanState = ScanState.Cancelled;
                StatusMessage = "Escaneo cancelado";
            }
            catch (Exception ex)
            {
                CurrentScanState = ScanState.Error;
                StatusMessage = $"Error: {ex.Message}";
                _notificationService.ShowError("Error de escaneo", ex.Message);
            }
            finally
            {
                IsScanning = false;
                _cancellationTokenSource?.Dispose();
                _cancellationTokenSource = null;
            }
        }

        private async Task CancelScanAsync(object parameter)
        {
            _scannerService.Cancel();
            _cancellationTokenSource?.Cancel();
        }

        private async Task StartCleanupAsync(object parameter)
        {
            var selectedCategories = Categories.Where(c => c.IsSelected && c.TotalSize > 0).ToList();
            if (!selectedCategories.Any())
            {
                MessageBox.Show("No hay categorías seleccionadas con archivos para limpiar.", "Advertencia", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var result = MessageBox.Show(
                $"Se van a limpiar {selectedCategories.Sum(c => c.FileCount)} archivos ({ByteSizeConverter.FormatBytes(selectedCategories.Sum(c => c.TotalSize))}). ¿Continuar?",
                "Confirmar limpieza",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
                return;

            _cancellationTokenSource = new CancellationTokenSource();
            IsCleaning = true;
            OverallProgress = 0;
            StatusMessage = "Iniciando limpieza...";

            try
            {
                var cleanupResult = await _cleanerService.CleanAsync(selectedCategories, Settings, _cancellationTokenSource.Token);

                StatusMessage = cleanupResult.Success
                    ? $"Limpieza completada: {cleanupResult.FormattedSpaceFreed} liberados"
                    : $"Limpieza completada con {cleanupResult.TotalErrors} errores";

                _notificationService.ShowCleanupCompleted(cleanupResult);

                // Refresh scan after cleanup
                await StartScanAsync(null);
            }
            catch (OperationCanceledException)
            {
                StatusMessage = "Limpieza cancelada";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error: {ex.Message}";
                _notificationService.ShowError("Error de limpieza", ex.Message);
            }
            finally
            {
                IsCleaning = false;
                _cancellationTokenSource?.Dispose();
                _cancellationTokenSource = null;
            }
        }

        private async Task CancelCleanupAsync(object parameter)
        {
            _cancellationTokenSource?.Cancel();
        }

        private void SelectAllCategories(object parameter)
        {
            foreach (var cat in Categories.Where(c => c.IsEnabled))
                cat.IsSelected = true;
        }

        private void DeselectAllCategories(object parameter)
        {
            foreach (var cat in Categories)
                cat.IsSelected = false;
        }

        private void ToggleCategory(ScanCategory category)
        {
            if (category != null)
                category.IsSelected = !category.IsSelected;
        }

        private void OpenSettings(object parameter)
        {
            // TODO: Open settings window
            MessageBox.Show("Configuración - Por implementar", "Configuración", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void OnCategoryProgressChanged(ScanCategory category)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                var existing = Categories.FirstOrDefault(c => c.Category == category.Category);
                if (existing != null)
                {
                    existing.State = category.State;
                    existing.TotalSize = category.TotalSize;
                    existing.FileCount = category.FileCount;
                }
            });
        }

        private void OnStatusChanged(string message)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                StatusMessage = message;
            });
        }

        private void OnOverallProgressChanged(double progress)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                OverallProgress = progress;
            });
        }

        private void OnFileFound(ScanResult file)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                FoundFiles.Add(file);
                TotalFilesFound = FoundFiles.Count;
                TotalSpaceFound = FoundFiles.Sum(f => f.Size);
            });
        }

        private void OnCleanerStatusChanged(string message)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                StatusMessage = message;
            });
        }

        private void OnCleanerProgressChanged(double progress)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                OverallProgress = progress;
            });
        }

        private void OnCategoryCompleted(CleanupItemResult result)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                var category = Categories.FirstOrDefault(c => c.Name == result.CategoryName);
                if (category != null)
                {
                    category.TotalSize -= result.SpaceFreed;
                    category.FileCount -= result.FilesDeleted;
                }
            });
        }

        private void OnDrivesChanged(List<DriveInfoModel> drives)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                Drives.Clear();
                foreach (var drive in drives)
                    Drives.Add(drive);
            });
        }

        private async Task FindLargeFilesAsync(object parameter)
        {
            if (SelectedDrive == null) return;

            IsScanning = true;
            StatusMessage = "Buscando archivos grandes...";
            LargeFiles.Clear();

            try
            {
                var drives = new[] { SelectedDrive.Name };
                var minSize = Settings.MinFileSizeBytes > 0 ? Settings.MinFileSizeBytes : 100 * 1024 * 1024; // 100MB default
                var files = await _scannerService.FindLargeFilesAsync(minSize, drives, _cancellationTokenSource?.Token ?? CancellationToken.None);

                foreach (var file in files)
                    LargeFiles.Add(file);

                StatusMessage = $"Encontrados {LargeFiles.Count} archivos grandes";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error: {ex.Message}";
            }
            finally
            {
                IsScanning = false;
            }
        }

        private async Task FindDuplicatesAsync(object parameter)
        {
            if (SelectedDrive == null) return;

            IsScanning = true;
            StatusMessage = "Buscando archivos duplicados...";
            DuplicateGroups.Clear();

            try
            {
                var drives = new[] { SelectedDrive.Name };
                var groups = await _scannerService.FindDuplicatesAsync(drives, _cancellationTokenSource?.Token ?? CancellationToken.None);

                foreach (var group in groups)
                    DuplicateGroups.Add(group);

                StatusMessage = $"Encontrados {DuplicateGroups.Count} grupos de duplicados";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error: {ex.Message}";
            }
            finally
            {
                IsScanning = false;
            }
        }

        private async Task FindEmptyFoldersAsync(object parameter)
        {
            if (SelectedDrive == null) return;

            IsScanning = true;
            StatusMessage = "Buscando carpetas vacías...";
            EmptyFolders.Clear();

            try
            {
                var drives = new[] { SelectedDrive.Name };
                var folders = await _scannerService.FindEmptyFoldersAsync(drives, _cancellationTokenSource?.Token ?? CancellationToken.None);

                foreach (var folder in folders)
                    EmptyFolders.Add(folder);

                StatusMessage = $"Encontradas {EmptyFolders.Count} carpetas vacías";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error: {ex.Message}";
            }
            finally
            {
                IsScanning = false;
            }
        }

        private void LoadCategoryFiles(ScanCategory category)
        {
            FoundFiles.Clear();
            // In a real implementation, this would load the files for the selected category
            // For now, we just show the summary
        }

        private void SelectAllLargeFiles(object parameter)
        {
            foreach (var file in LargeFiles)
                file.IsSelected = true;
        }

        private void DeselectAllLargeFiles(object parameter)
        {
            foreach (var file in LargeFiles)
                file.IsSelected = false;
        }

        private async Task DeleteSelectedLargeFilesAsync(object parameter)
        {
            var selected = LargeFiles.Where(f => f.IsSelected).ToList();
            if (!selected.Any()) return;

            var result = MessageBox.Show(
                $"Eliminar {selected.Count} archivos seleccionados ({ByteSizeConverter.FormatBytes(selected.Sum(f => f.Size))})?",
                "Confirmar eliminación",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes) return;

            IsCleaning = true;
            StatusMessage = "Eliminando archivos...";

            try
            {
                foreach (var file in selected)
                {
                    try
                    {
                        if (Settings.MoveToRecycleBin)
                        {
                            MoveToRecycleBin(file.Path);
                        }
                        else
                        {
                            File.Delete(file.Path);
                        }
                        LargeFiles.Remove(file);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Error deleting {file.Path}: {ex.Message}");
                    }
                }
                StatusMessage = "Archivos eliminados";
            }
            finally
            {
                IsCleaning = false;
            }
        }

        private void SelectAllDuplicates(object parameter)
        {
            foreach (var group in DuplicateGroups)
            {
                foreach (var file in group.Files.Skip(1)) // Keep first (original)
                    file.IsSelected = true;
            }
        }

        private void DeselectAllDuplicates(object parameter)
        {
            foreach (var group in DuplicateGroups)
            {
                foreach (var file in group.Files)
                    file.IsSelected = false;
            }
        }

        private async Task DeleteSelectedDuplicatesAsync(object parameter)
        {
            var selected = DuplicateGroups.SelectMany(g => g.Files.Where(f => f.IsSelected)).ToList();
            if (!selected.Any()) return;

            var result = MessageBox.Show(
                $"Eliminar {selected.Count} archivos duplicados seleccionados?",
                "Confirmar eliminación",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes) return;

            IsCleaning = true;
            StatusMessage = "Eliminando duplicados...";

            try
            {
                foreach (var file in selected)
                {
                    try
                    {
                        if (Settings.MoveToRecycleBin)
                        {
                            MoveToRecycleBin(file.Path);
                        }
                        else
                        {
                            File.Delete(file.Path);
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Error deleting duplicate {file.Path}: {ex.Message}");
                    }
                }

                // Refresh duplicates list
                await FindDuplicatesAsync(null);
                StatusMessage = "Duplicados eliminados";
            }
            finally
            {
                IsCleaning = false;
            }
        }

        private void SelectAllEmptyFolders(object parameter)
        {
            foreach (var folder in EmptyFolders)
                folder.IsSelected = true;
        }

        private void DeselectAllEmptyFolders(object parameter)
        {
            foreach (var folder in EmptyFolders)
                folder.IsSelected = false;
        }

        private async Task DeleteSelectedEmptyFoldersAsync(object parameter)
        {
            var selected = EmptyFolders.Where(f => f.IsSelected).ToList();
            if (!selected.Any()) return;

            var result = MessageBox.Show(
                $"Eliminar {selected.Count} carpetas vacías seleccionadas?",
                "Confirmar eliminación",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes) return;

            IsCleaning = true;
            StatusMessage = "Eliminando carpetas vacías...";

            try
            {
                foreach (var folder in selected)
                {
                    try
                    {
                        Directory.Delete(folder.Path);
                        EmptyFolders.Remove(folder);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Error deleting empty folder {folder.Path}: {ex.Message}");
                    }
                }
                StatusMessage = "Carpetas vacías eliminadas";
            }
            finally
            {
                IsCleaning = false;
            }
        }

        private void OpenFileLocation(string path)
        {
            if (string.IsNullOrEmpty(path)) return;

            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{path}\"",
                    UseShellExecute = true
                };
                System.Diagnostics.Process.Start(psi);
            }
            catch { }
        }

        private void OpenFolderLocation(string path)
        {
            if (string.IsNullOrEmpty(path)) return;

            try
            {
                var directory = System.IO.Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
                {
                    System.Diagnostics.Process.Start("explorer.exe", directory);
                }
            }
            catch { }
        }

        private void MoveToRecycleBin(string filePath)
        {
            try
            {
                var fileOp = new SHFILEOPSTRUCT
                {
                    wFunc = FO_DELETE,
                    pFrom = filePath + '\0' + '\0',
                    fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_NOERRORUI | FOF_SILENT
                };
                SHFileOperation(ref fileOp);
            }
            catch
            {
                try { File.Delete(filePath); } catch { }
            }
        }

        // P/Invoke for SHFileOperation
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        private struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }

        private const uint FO_DELETE = 3;
        private const ushort FOF_ALLOWUNDO = 0x40;
        private const ushort FOF_NOCONFIRMATION = 0x10;
        private const ushort FOF_NOERRORUI = 0x400;
        private const ushort FOF_SILENT = 0x4;

        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);
    }
}