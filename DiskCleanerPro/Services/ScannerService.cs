using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using DiskCleanerPro.Models;
using Microsoft.Win32;
using Serilog;

namespace DiskCleanerPro.Services
{
    public interface IScannerService
    {
        event Action<ScanCategory> CategoryProgressChanged;
        event Action<string> StatusChanged;
        event Action<double> OverallProgressChanged;
        event Action<ScanResult> FileFound;

        Task<List<ScanCategory>> ScanAsync(CleanupSettings settings, CancellationToken cancellationToken = default);
        Task<List<LargeFileItem>> FindLargeFilesAsync(long minSize, string[] drives, CancellationToken cancellationToken = default);
        Task<List<DuplicateFileGroup>> FindDuplicatesAsync(string[] paths, CancellationToken cancellationToken = default);
        Task<List<EmptyFolderItem>> FindEmptyFoldersAsync(string[] paths, CancellationToken cancellationToken = default);
        void Cancel();
    }

    public class ScannerService : IScannerService
    {
        private readonly object _lock = new();
        private CancellationTokenSource _cancellationTokenSource;
        private bool _isScanning;

        public event Action<ScanCategory> CategoryProgressChanged;
        public event Action<string> StatusChanged;
        public event Action<double> OverallProgressChanged;
        public event Action<ScanResult> FileFound;

        public bool IsScanning => _isScanning;

        public async Task<List<ScanCategory>> ScanAsync(CleanupSettings settings, CancellationToken cancellationToken = default)
        {
            _cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _isScanning = true;

            var categories = InitializeCategories(settings);
            var totalCategories = categories.Count(c => c.IsEnabled);
            var completedCategories = 0;

            try
            {
                foreach (var category in categories.Where(c => c.IsEnabled))
                {
                    _cancellationTokenSource.Token.ThrowIfCancellationRequested();

                    category.State = ScanState.Scanning;
                    CategoryProgressChanged?.Invoke(category);
                    StatusChanged?.Invoke($"Escaneando: {category.Name}...");

                    await ScanCategoryAsync(category, settings, _cancellationTokenSource.Token);

                    category.State = ScanState.Completed;
                    CategoryProgressChanged?.Invoke(category);

                    completedCategories++;
                    OverallProgressChanged?.Invoke((double)completedCategories / totalCategories * 100);
                }

                StatusChanged?.Invoke("Escaneo completado");
                OverallProgressChanged?.Invoke(100);
            }
            catch (OperationCanceledException)
            {
                foreach (var cat in categories.Where(c => c.State == ScanState.Scanning))
                {
                    cat.State = ScanState.Cancelled;
                    CategoryProgressChanged?.Invoke(cat);
                }
                StatusChanged?.Invoke("Escaneo cancelado");
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error during scan");
                StatusChanged?.Invoke($"Error: {ex.Message}");
                foreach (var cat in categories.Where(c => c.State == ScanState.Scanning))
                {
                    cat.State = ScanState.Error;
                    CategoryProgressChanged?.Invoke(cat);
                }
            }
            finally
            {
                _isScanning = false;
            }

            return categories;
        }

        private List<ScanCategory> InitializeCategories(CleanupSettings settings)
        {
            var categories = new List<ScanCategory>
            {
                new ScanCategory
                {
                    Name = "Archivos temporales del sistema",
                    Description = "Archivos temporales creados por Windows y aplicaciones del sistema",
                    Category = FileCategory.SystemTemp,
                    Icon = "\xE770",
                    Path = Environment.GetEnvironmentVariable("TEMP") ?? @"C:\Windows\Temp",
                    IsSelected = true,
                    IsEnabled = true
                },
                new ScanCategory
                {
                    Name = "Archivos temporales del usuario",
                    Description = "Archivos temporales de la cuenta de usuario actual",
                    Category = FileCategory.UserTemp,
                    Icon = "\xE770",
                    Path = Path.GetTempPath(),
                    IsSelected = true,
                    IsEnabled = true
                },
                new ScanCategory
                {
                    Name = "Caché de navegadores",
                    Description = "Caché de Edge, Chrome, Firefox y otros navegadores",
                    Category = FileCategory.BrowserCache,
                    Icon = "\xE774",
                    Path = "",
                    IsSelected = true,
                    IsEnabled = true
                },
                new ScanCategory
                {
                    Name = "Archivos de actualización de Windows",
                    Description = "Archivos descargados de Windows Update que ya no se necesitan",
                    Category = FileCategory.WindowsUpdate,
                    Icon = "\xE896",
                    Path = @"C:\Windows\SoftwareDistribution\Download",
                    IsSelected = true,
                    IsEnabled = true
                },
                new ScanCategory
                {
                    Name = "Papelera de reciclaje",
                    Description = "Archivos eliminados que aún ocupan espacio",
                    Category = FileCategory.RecycleBin,
                    Icon = "\xE74D",
                    Path = "",
                    IsSelected = true,
                    IsEnabled = true
                },
                new ScanCategory
                {
                    Name = "Miniaturas (Thumbnails)",
                    Description = "Caché de miniaturas de imágenes y videos",
                    Category = FileCategory.Thumbnails,
                    Icon = "\xE91B",
                    Path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Explorer"),
                    IsSelected = true,
                    IsEnabled = true
                },
                new ScanCategory
                {
                    Name = "Archivos de registro (Logs)",
                    Description = "Archivos de registro del sistema y aplicaciones",
                    Category = FileCategory.LogFiles,
                    Icon = "\xE8A5",
                    Path = @"C:\Windows\Logs",
                    IsSelected = true,
                    IsEnabled = true
                },
                new ScanCategory
                {
                    Name = "Volcados de memoria",
                    Description = "Archivos de volcado de memoria del sistema (.dmp)",
                    Category = FileCategory.MemoryDumps,
                    Icon = "\xE9F5",
                    Path = @"C:\Windows\Minidump",
                    IsSelected = true,
                    IsEnabled = true
                },
                new ScanCategory
                {
                    Name = "Archivos Prefetch",
                    Description = "Archivos de precarga de aplicaciones para inicio rápido",
                    Category = FileCategory.Prefetch,
                    Icon = "\xE7E8",
                    Path = @"C:\Windows\Prefetch",
                    IsSelected = false,
                    IsEnabled = true
                },
                new ScanCategory
                {
                    Name = "Instalaciones anteriores de Windows",
                    Description = "Carpeta Windows.old de actualizaciones mayores",
                    Category = FileCategory.OldWindows,
                    Icon = "\xE771",
                    Path = @"C:\Windows.old",
                    IsSelected = false,
                    IsEnabled = true
                },
                new ScanCategory
                {
                    Name = "Delivery Optimization",
                    Description = "Archivos de optimización de entrega de actualizaciones",
                    Category = FileCategory.DeliveryOptimization,
                    Icon = "\xE896",
                    Path = @"C:\Windows\ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization",
                    IsSelected = true,
                    IsEnabled = true
                },
                new ScanCategory
                {
                    Name = "Caché de shaders DirectX",
                    Description = "Caché de shaders compilados de DirectX",
                    Category = FileCategory.DirectXShaderCache,
                    Icon = "\xE7E8",
                    Path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"D3DSCache"),
                    IsSelected = true,
                    IsEnabled = true
                },
                new ScanCategory
                {
                    Name = "Archivos de Windows Defender",
                    Description = "Archivos temporales y de cuarentena de Windows Defender",
                    Category = FileCategory.WindowsDefender,
                    Icon = "\xE72E",
                    Path = @"C:\ProgramData\Microsoft\Windows Defender\Scans\History",
                    IsSelected = false,
                    IsEnabled = true
                },
                new ScanCategory
                {
                    Name = "Paquetes de controladores",
                    Description = "Controladores antiguos en el almacén de controladores",
                    Category = FileCategory.DriverPackages,
                    Icon = "\xE7AF",
                    Path = @"C:\Windows\System32\DriverStore\FileRepository",
                    IsSelected = false,
                    IsEnabled = true
                },
                new ScanCategory
                {
                    Name = "Informes de errores del sistema",
                    Description = "Reportes de errores y colgadas del sistema",
                    Category = FileCategory.SystemErrorReports,
                    Icon = "\xE783",
                    Path = @"C:\ProgramData\Microsoft\Windows\WER",
                    IsSelected = true,
                    IsEnabled = true
                },
                new ScanCategory
                {
                    Name = "Archivos temporales varios",
                    Description = "Otros archivos temporales en ubicaciones comunes",
                    Category = FileCategory.TemporaryFiles,
                    Icon = "\xE770",
                    Path = "",
                    IsSelected = true,
                    IsEnabled = true
                }
            };

            return categories;
        }

        private async Task ScanCategoryAsync(ScanCategory category, CleanupSettings settings, CancellationToken cancellationToken)
        {
            var files = new List<ScanResult>();
            long totalSize = 0;
            int fileCount = 0;

            try
            {
                switch (category.Category)
                {
                    case FileCategory.SystemTemp:
                    case FileCategory.UserTemp:
                        await ScanDirectoryAsync(category.Path, files, settings, cancellationToken);
                        break;
                    case FileCategory.BrowserCache:
                        await ScanBrowserCachesAsync(files, settings, cancellationToken);
                        break;
                    case FileCategory.WindowsUpdate:
                        await ScanDirectoryAsync(category.Path, files, settings, cancellationToken);
                        break;
                    case FileCategory.RecycleBin:
                        await ScanRecycleBinAsync(files, settings, cancellationToken);
                        break;
                    case FileCategory.Thumbnails:
                        await ScanThumbnailsAsync(files, settings, cancellationToken);
                        break;
                    case FileCategory.LogFiles:
                        await ScanLogsAsync(files, settings, cancellationToken);
                        break;
                    case FileCategory.MemoryDumps:
                        await ScanDirectoryAsync(category.Path, files, settings, cancellationToken, "*.dmp");
                        await ScanDirectoryAsync(@"C:\Windows", files, settings, cancellationToken, "MEMORY.DMP");
                        break;
                    case FileCategory.Prefetch:
                        await ScanDirectoryAsync(category.Path, files, settings, cancellationToken, "*.pf");
                        break;
                    case FileCategory.OldWindows:
                        await ScanDirectoryAsync(category.Path, files, settings, cancellationToken);
                        break;
                    case FileCategory.DeliveryOptimization:
                        await ScanDirectoryAsync(category.Path, files, settings, cancellationToken);
                        break;
                    case FileCategory.DirectXShaderCache:
                        await ScanDirectoryAsync(category.Path, files, settings, cancellationToken);
                        break;
                    case FileCategory.WindowsDefender:
                        await ScanDirectoryAsync(category.Path, files, settings, cancellationToken);
                        break;
                    case FileCategory.DriverPackages:
                        await ScanDriverStoreAsync(files, settings, cancellationToken);
                        break;
                    case FileCategory.SystemErrorReports:
                        await ScanDirectoryAsync(category.Path, files, settings, cancellationToken);
                        break;
                    case FileCategory.TemporaryFiles:
                        await ScanAdditionalTempLocationsAsync(files, settings, cancellationToken);
                        break;
                }

                foreach (var file in files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    totalSize += file.Size;
                    fileCount++;
                    FileFound?.Invoke(file);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Error scanning category {Category}", category.Name);
            }

            category.TotalSize = totalSize;
            category.FileCount = fileCount;
        }

        private async Task ScanDirectoryAsync(string path, List<ScanResult> files, CleanupSettings settings, CancellationToken cancellationToken, string pattern = "*")
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
                return;

            if (settings.ExcludePaths.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                return;

            await Task.Run(() =>
            {
                try
                {
                    var dirInfo = new DirectoryInfo(path);
                    var fileInfos = dirInfo.EnumerateFiles(pattern, SearchOption.AllDirectories);

                    foreach (var fileInfo in fileInfos)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        if (settings.ExcludeExtensions.Any(ext => fileInfo.Extension.Equals(ext, StringComparison.OrdinalIgnoreCase)))
                            continue;

                        if (fileInfo.Length < settings.MinFileSizeBytes)
                            continue;

                        if (fileInfo.LastAccessTime < DateTime.Now.AddDays(-settings.MinFileAgeDays) || settings.MinFileAgeDays <= 0)
                        {
                            var result = new ScanResult
                            {
                                Name = fileInfo.Name,
                                Path = fileInfo.FullName,
                                Size = fileInfo.Length,
                                LastAccessed = fileInfo.LastAccessTime,
                                Created = fileInfo.CreationTime,
                                Extension = fileInfo.Extension,
                                IsSystemFile = (fileInfo.Attributes & FileAttributes.System) != 0,
                                IsHidden = (fileInfo.Attributes & FileAttributes.Hidden) != 0
                            };
                            files.Add(result);
                        }
                    }
                }
                catch (UnauthorizedAccessException)
                {
                    // Skip inaccessible directories
                }
                catch (Exception ex)
                {
                    Log.Debug(ex, "Error scanning directory {Path}", path);
                }
            }, cancellationToken);
        }

        private async Task ScanBrowserCachesAsync(List<ScanResult> files, CleanupSettings settings, CancellationToken cancellationToken)
        {
            var browserPaths = new[]
            {
                // Edge
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Edge\User Data\Default\Cache"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Edge\User Data\Default\Code Cache"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Edge\User Data\Default\GPUCache"),
                // Chrome
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\User Data\Default\Cache"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\User Data\Default\Code Cache"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\User Data\Default\GPUCache"),
                // Firefox
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Mozilla\Firefox\Profiles"),
                // Brave
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"BraveSoftware\Brave-Browser\User Data\Default\Cache"),
                // Opera
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Opera Software\Opera Stable\Cache"),
                // Vivaldi
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Vivaldi\User Data\Default\Cache")
            };

            foreach (var path in browserPaths)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (Directory.Exists(path))
                {
                    if (path.Contains("Firefox\\Profiles"))
                    {
                        // Firefox has profiles subdirectories
                        foreach (var profileDir in Directory.GetDirectories(path))
                        {
                            var cacheDir = Path.Combine(profileDir, "cache2");
                            if (Directory.Exists(cacheDir))
                                await ScanDirectoryAsync(cacheDir, files, settings, cancellationToken);
                        }
                    }
                    else
                    {
                        await ScanDirectoryAsync(path, files, settings, cancellationToken);
                    }
                }
            }
        }

        private async Task ScanRecycleBinAsync(List<ScanResult> files, CleanupSettings settings, CancellationToken cancellationToken)
        {
            await Task.Run(() =>
            {
                try
                {
                    var shell = new Shell32.Shell();
                    var recycleBin = shell.NameSpace(10); // Recycle Bin

                    foreach (Shell32.FolderItem2 item in recycleBin.Items())
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        var result = new ScanResult
                        {
                            Name = item.Name,
                            Path = item.Path,
                            Size = (long)item.Size,
                            LastAccessed = DateTime.Now,
                            Created = DateTime.Now,
                            Extension = Path.GetExtension(item.Name),
                            IsSystemFile = false,
                            IsHidden = false
                        };
                        files.Add(result);
                    }
                }
                catch (Exception ex)
                {
                    Log.Debug(ex, "Error scanning recycle bin");
                }
            }, cancellationToken);
        }

        private async Task ScanThumbnailsAsync(List<ScanResult> files, CleanupSettings settings, CancellationToken cancellationToken)
        {
            await ScanDirectoryAsync(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Explorer"),
                files, settings, cancellationToken, "thumbcache_*.db");
        }

        private async Task ScanLogsAsync(List<ScanResult> files, CleanupSettings settings, CancellationToken cancellationToken)
        {
            var logPaths = new[]
            {
                @"C:\Windows\Logs",
                @"C:\Windows\Panther",
                @"C:\Windows\System32\winevt\Logs",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Logs"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Microsoft\Windows\Logs")
            };

            foreach (var path in logPaths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Directory.Exists(path))
                    await ScanDirectoryAsync(path, files, settings, cancellationToken, "*.log");
                await ScanDirectoryAsync(path, files, settings, cancellationToken, "*.etl");
                await ScanDirectoryAsync(path, files, settings, cancellationToken, "*.evtx");
            }
        }

        private async Task ScanDriverStoreAsync(List<ScanResult> files, CleanupSettings settings, CancellationToken cancellationToken)
        {
            // This requires admin privileges and careful handling
            // For now, just scan the directory structure
            await ScanDirectoryAsync(@"C:\Windows\System32\DriverStore\FileRepository", files, settings, cancellationToken);
        }

        private async Task ScanAdditionalTempLocationsAsync(List<ScanResult> files, CleanupSettings settings, CancellationToken cancellationToken)
        {
            var tempPaths = new[]
            {
                @"C:\Windows\Temp",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"config\systemprofile\AppData\Local\Temp"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Temp"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Temp"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Temp")
            };

            foreach (var path in tempPaths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Directory.Exists(path))
                    await ScanDirectoryAsync(path, files, settings, cancellationToken);
            }
        }

        public async Task<List<LargeFileItem>> FindLargeFilesAsync(long minSize, string[] drives, CancellationToken cancellationToken = default)
        {
            var largeFiles = new List<LargeFileItem>();

            await Task.Run(() =>
            {
                foreach (var drive in drives)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!Directory.Exists(drive))
                        continue;

                    try
                    {
                        var dirInfo = new DirectoryInfo(drive);
                        var files = dirInfo.EnumerateFiles("*", SearchOption.AllDirectories)
                            .Where(f => f.Length >= minSize)
                            .OrderByDescending(f => f.Length)
                            .Take(1000);

                        foreach (var file in files)
                        {
                            cancellationToken.ThrowIfCancellationRequested();

                            largeFiles.Add(new LargeFileItem
                            {
                                Name = file.Name,
                                Path = file.FullName,
                                Size = file.Length,
                                LastModified = file.LastWriteTime,
                                Extension = file.Extension
                            });
                        }
                    }
                    catch (UnauthorizedAccessException) { }
                    catch (Exception ex)
                    {
                        Log.Debug(ex, "Error finding large files on {Drive}", drive);
                    }
                }
            }, cancellationToken);

            return largeFiles.OrderByDescending(f => f.Size).ToList();
        }

        public async Task<List<DuplicateFileGroup>> FindDuplicatesAsync(string[] paths, CancellationToken cancellationToken = default)
        {
            var groups = new List<DuplicateFileGroup>();
            var fileHashes = new Dictionary<string, List<DuplicateFileItem>>();

            await Task.Run(() =>
            {
                foreach (var path in paths)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!Directory.Exists(path))
                        continue;

                    try
                    {
                        var files = Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories);

                        foreach (var file in files)
                        {
                            cancellationToken.ThrowIfCancellationRequested();

                            try
                            {
                                var fileInfo = new FileInfo(file);
                                if (fileInfo.Length == 0) continue;

                                string hash = ComputeFileHash(file);
                                if (!string.IsNullOrEmpty(hash))
                                {
                                    if (!fileHashes.ContainsKey(hash))
                                        fileHashes[hash] = new List<DuplicateFileItem>();

                                    fileHashes[hash].Add(new DuplicateFileItem
                                    {
                                        Path = file,
                                        Created = fileInfo.CreationTime,
                                        Modified = fileInfo.LastWriteTime,
                                        IsOriginal = fileHashes[hash].Count == 0
                                    });
                                }
                            }
                            catch { }
                        }
                    }
                    catch { }
                }

                // Create groups for duplicates
                foreach (var kvp in fileHashes.Where(k => k.Value.Count > 1))
                {
                    groups.Add(new DuplicateFileGroup
                    {
                        Hash = kvp.Key,
                        Size = new FileInfo(kvp.Value[0].Path).Length,
                        Files = kvp.Value
                    });
                }
            }, cancellationToken);

            return groups.OrderByDescending(g => g.PotentialSavings).ToList();
        }

        private string ComputeFileHash(string filePath)
        {
            try
            {
                using var sha256 = System.Security.Cryptography.SHA256.Create();
                using var stream = File.OpenRead(filePath);
                var hash = sha256.ComputeHash(stream);
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
            catch
            {
                return null;
            }
        }

        public async Task<List<EmptyFolderItem>> FindEmptyFoldersAsync(string[] paths, CancellationToken cancellationToken = default)
        {
            var emptyFolders = new List<EmptyFolderItem>();

            await Task.Run(() =>
            {
                foreach (var path in paths)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!Directory.Exists(path))
                        continue;

                    try
                    {
                        var dirs = Directory.EnumerateDirectories(path, "*", SearchOption.AllDirectories)
                            .Where(d => !Directory.EnumerateFileSystemEntries(d).Any())
                            .OrderBy(d => d);

                        foreach (var dir in dirs)
                        {
                            cancellationToken.ThrowIfCancellationRequested();

                            var dirInfo = new DirectoryInfo(dir);
                            emptyFolders.Add(new EmptyFolderItem
                            {
                                Path = dir,
                                Created = dirInfo.CreationTime
                            });
                        }
                    }
                    catch { }
                }
            }, cancellationToken);

            return emptyFolders;
        }

        public void Cancel()
        {
            _cancellationTokenSource?.Cancel();
        }
    }
}