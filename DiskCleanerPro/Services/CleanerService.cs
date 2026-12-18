using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using DiskCleanerPro.Models;
using Microsoft.Win32;
using Serilog;

namespace DiskCleanerPro.Services
{
    public interface ICleanerService
    {
        event Action<string> StatusChanged;
        event Action<double> ProgressChanged;
        event Action<CleanupItemResult> CategoryCompleted;

        Task<CleanupResult> CleanAsync(List<ScanCategory> categories, CleanupSettings settings, CancellationToken cancellationToken = default);
        Task<bool> CreateSystemRestorePointAsync(string description);
        Task<long> GetDirectorySizeAsync(string path, CancellationToken cancellationToken = default);
    }

    public class CleanerService : ICleanerService
    {
        private CancellationTokenSource _cancellationTokenSource;

        public event Action<string> StatusChanged;
        public event Action<double> ProgressChanged;
        public event Action<CleanupItemResult> CategoryCompleted;

        public async Task<CleanupResult> CleanAsync(List<ScanCategory> categories, CleanupSettings settings, CancellationToken cancellationToken = default)
        {
            _cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var result = new CleanupResult();
            var selectedCategories = categories.Where(c => c.IsSelected && c.IsEnabled).ToList();
            var totalCategories = selectedCategories.Count;
            var completedCategories = 0;

            try
            {
                // Create system restore point if enabled
                if (settings.CreateSystemRestorePoint)
                {
                    StatusChanged?.Invoke("Creando punto de restauración del sistema...");
                    await CreateSystemRestorePointAsync("DiskCleanerPro - Antes de limpieza");
                }

                foreach (var category in selectedCategories)
                {
                    _cancellationTokenSource.Token.ThrowIfCancellationRequested();

                    StatusChanged?.Invoke($"Limpiando: {category.Name}...");

                    var categoryResult = await CleanCategoryAsync(category, settings, _cancellationTokenSource.Token);

                    result.TotalSpaceFreed += categoryResult.SpaceFreed;
                    result.TotalFilesDeleted += categoryResult.FilesDeleted;
                    result.TotalErrors += categoryResult.Errors;
                    result.ItemResults.Add(categoryResult);

                    CategoryCompleted?.Invoke(categoryResult);

                    completedCategories++;
                    ProgressChanged?.Invoke((double)completedCategories / totalCategories * 100);
                }

                result.Success = result.TotalErrors == 0;
                StatusChanged?.Invoke(result.Success ? "Limpieza completada exitosamente" : "Limpieza completada con errores");
            }
            catch (OperationCanceledException)
            {
                StatusChanged?.Invoke("Limpieza cancelada");
                result.Success = false;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error during cleanup");
                StatusChanged?.Invoke($"Error: {ex.Message}");
                result.Success = false;
                result.TotalErrors++;
            }

            return result;
        }

        private async Task<CleanupItemResult> CleanCategoryAsync(ScanCategory category, CleanupSettings settings, CancellationToken cancellationToken)
        {
            var result = new CleanupItemResult
            {
                CategoryName = category.Name
            };

            try
            {
                switch (category.Category)
                {
                    case FileCategory.SystemTemp:
                    case FileCategory.UserTemp:
                    case FileCategory.WindowsUpdate:
                    case FileCategory.LogFiles:
                    case FileCategory.MemoryDumps:
                    case FileCategory.Prefetch:
                    case FileCategory.OldWindows:
                    case FileCategory.DeliveryOptimization:
                    case FileCategory.DirectXShaderCache:
                    case FileCategory.WindowsDefender:
                    case FileCategory.DriverPackages:
                    case FileCategory.SystemErrorReports:
                    case FileCategory.TemporaryFiles:
                        await CleanDirectoryAsync(category.Path, settings, result, cancellationToken);
                        break;
                    case FileCategory.BrowserCache:
                        await CleanBrowserCachesAsync(settings, result, cancellationToken);
                        break;
                    case FileCategory.RecycleBin:
                        await EmptyRecycleBinAsync(settings, result, cancellationToken);
                        break;
                    case FileCategory.Thumbnails:
                        await CleanThumbnailsAsync(settings, result, cancellationToken);
                        break;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error cleaning category {Category}", category.Name);
                result.Errors++;
                result.ErrorMessages.Add(ex.Message);
            }

            result.Success = result.Errors == 0;
            return result;
        }

        private async Task CleanDirectoryAsync(string path, CleanupSettings settings, CleanupItemResult result, CancellationToken cancellationToken)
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
                    var files = dirInfo.EnumerateFiles("*", SearchOption.AllDirectories).ToList();
                    var totalFiles = files.Count;
                    var processedFiles = 0;

                    foreach (var file in files)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        if (settings.ExcludeExtensions.Any(ext => file.Extension.Equals(ext, StringComparison.OrdinalIgnoreCase)))
                            continue;

                        if (file.Length < settings.MinFileSizeBytes)
                            continue;

                        if (file.LastAccessTime < DateTime.Now.AddDays(-settings.MinFileAgeDays) || settings.MinFileAgeDays <= 0)
                        {
                            try
                            {
                                // Check if file is in use
                                if (settings.SkipFilesInUse && IsFileLocked(file))
                                {
                                    result.Errors++;
                                    result.ErrorMessages.Add($"Archivo en uso: {file.Name}");
                                    continue;
                                }

                                // Take ownership if needed for system files
                                if (file.Attributes.HasFlag(FileAttributes.System) && settings.RequireAdminForSystemFiles)
                                {
                                    TakeOwnership(file.FullName);
                                }

                                long fileSize = file.Length;

                                if (settings.MoveToRecycleBin)
                                {
                                    MoveToRecycleBin(file.FullName);
                                }
                                else
                                {
                                    file.Delete();
                                }

                                if (settings.VerifyDeletion && File.Exists(file.FullName))
                                {
                                    result.Errors++;
                                    result.ErrorMessages.Add($"No se pudo eliminar: {file.Name}");
                                }
                                else
                                {
                                    result.SpaceFreed += fileSize;
                                    result.FilesDeleted++;
                                }
                            }
                            catch (UnauthorizedAccessException)
                            {
                                result.Errors++;
                                result.ErrorMessages.Add($"Sin permisos: {file.Name}");
                            }
                            catch (IOException ex)
                            {
                                result.Errors++;
                                result.ErrorMessages.Add($"Error E/S: {file.Name} - {ex.Message}");
                            }
                            catch (Exception ex)
                            {
                                result.Errors++;
                                result.ErrorMessages.Add($"Error: {file.Name} - {ex.Message}");
                            }
                        }

                        processedFiles++;
                    }

                    // Clean empty directories
                    CleanEmptyDirectories(dirInfo);
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Error cleaning directory {Path}", path);
                }
            }, cancellationToken);
        }

        private async Task CleanBrowserCachesAsync(CleanupSettings settings, CleanupItemResult result, CancellationToken cancellationToken)
        {
            var browserPaths = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Edge\User Data\Default\Cache"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Edge\User Data\Default\Code Cache"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Edge\User Data\Default\GPUCache"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\User Data\Default\Cache"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\User Data\Default\Code Cache"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\User Data\Default\GPUCache"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Mozilla\Firefox\Profiles"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"BraveSoftware\Brave-Browser\User Data\Default\Cache"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Opera Software\Opera Stable\Cache"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Vivaldi\User Data\Default\Cache")
            };

            foreach (var path in browserPaths)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (Directory.Exists(path))
                {
                    if (path.Contains("Firefox\\Profiles"))
                    {
                        foreach (var profileDir in Directory.GetDirectories(path))
                        {
                            var cacheDir = Path.Combine(profileDir, "cache2");
                            if (Directory.Exists(cacheDir))
                                await CleanDirectoryAsync(cacheDir, settings, result, cancellationToken);
                        }
                    }
                    else
                    {
                        await CleanDirectoryAsync(path, settings, result, cancellationToken);
                    }
                }
            }
        }

        private async Task EmptyRecycleBinAsync(CleanupSettings settings, CleanupItemResult result, CancellationToken cancellationToken)
        {
            await Task.Run(() =>
            {
                try
                {
                    SHEmptyRecycleBin(IntPtr.Zero, null,
                        settings.MoveToRecycleBin ? 0 : 0x00000001); // SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND

                    // We can't easily get the size freed from SHEmptyRecycleBin
                    // For now, we'll just mark as success
                    result.FilesDeleted = 1; // Placeholder
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Error emptying recycle bin");
                    result.Errors++;
                    result.ErrorMessages.Add(ex.Message);
                }
            }, cancellationToken);
        }

        private async Task CleanThumbnailsAsync(CleanupSettings settings, CleanupItemResult result, CancellationToken cancellationToken)
        {
            var thumbnailPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Explorer");
            await CleanDirectoryAsync(thumbnailPath, settings, result, cancellationToken, "thumbcache_*.db");
        }

        private async Task CleanDirectoryAsync(string path, CleanupSettings settings, CleanupItemResult result, CancellationToken cancellationToken, string pattern)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
                return;

            await Task.Run(() =>
            {
                try
                {
                    var dirInfo = new DirectoryInfo(path);
                    var files = dirInfo.EnumerateFiles(pattern, SearchOption.TopDirectoryOnly).ToList();

                    foreach (var file in files)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        try
                        {
                            if (settings.SkipFilesInUse && IsFileLocked(file))
                            {
                                result.Errors++;
                                result.ErrorMessages.Add($"Archivo en uso: {file.Name}");
                                continue;
                            }

                            long fileSize = file.Length;

                            if (settings.MoveToRecycleBin)
                            {
                                MoveToRecycleBin(file.FullName);
                            }
                            else
                            {
                                file.Delete();
                            }

                            if (settings.VerifyDeletion && File.Exists(file.FullName))
                            {
                                result.Errors++;
                                result.ErrorMessages.Add($"No se pudo eliminar: {file.Name}");
                            }
                            else
                            {
                                result.SpaceFreed += fileSize;
                                result.FilesDeleted++;
                            }
                        }
                        catch (Exception ex)
                        {
                            result.Errors++;
                            result.ErrorMessages.Add($"Error: {file.Name} - {ex.Message}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Error cleaning directory {Path} with pattern {Pattern}", path, pattern);
                }
            }, cancellationToken);
        }

        private bool IsFileLocked(FileInfo file)
        {
            try
            {
                using (FileStream stream = file.Open(FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    stream.Close();
                }
                return false;
            }
            catch (IOException)
            {
                return true;
            }
        }

        private void TakeOwnership(string filePath)
        {
            try
            {
                var fileInfo = new FileInfo(filePath);
                var fileSecurity = fileInfo.GetAccessControl();

                var currentUser = WindowsIdentity.GetCurrent().User;
                if (currentUser != null)
                {
                    fileSecurity.SetOwner(currentUser);
                    fileInfo.SetAccessControl(fileSecurity);
                }
            }
            catch
            {
                // Ignore ownership errors
            }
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

        private void CleanEmptyDirectories(DirectoryInfo dirInfo)
        {
            try
            {
                foreach (var subDir in dirInfo.EnumerateDirectories("*", SearchOption.AllDirectories)
                    .OrderByDescending(d => d.FullName.Length))
                {
                    try
                    {
                        if (!subDir.EnumerateFileSystemEntries().Any())
                        {
                            subDir.Delete();
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        public async Task<bool> CreateSystemRestorePointAsync(string description)
        {
            try
            {
                // Use WMI to create restore point
                var scope = new System.Management.ManagementScope(@"\\.\root\default");
                var path = new System.Management.ManagementPath("SystemRestore");
                var classObj = new System.Management.ManagementClass(scope, path, null);

                var inParams = classObj.GetMethodParameters("CreateRestorePoint");
                inParams["Description"] = description;
                inParams["RestorePointType"] = 0; // APPLICATION_INSTALL
                inParams["EventType"] = 100; // BEGIN_SYSTEM_CHANGE

                var outParams = classObj.InvokeMethod("CreateRestorePoint", inParams, null);

                uint result = Convert.ToUInt32(outParams["ReturnValue"]);
                return result == 0;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to create system restore point");
                return false;
            }
        }

        public async Task<long> GetDirectorySizeAsync(string path, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
                return 0;

            long totalSize = 0;

            await Task.Run(() =>
            {
                try
                {
                    var dirInfo = new DirectoryInfo(path);
                    foreach (var file in dirInfo.EnumerateFiles("*", SearchOption.AllDirectories))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        totalSize += file.Length;
                    }
                }
                catch { }
            }, cancellationToken);

            return totalSize;
        }

        // P/Invoke for Recycle Bin
        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        private static extern int SHEmptyRecycleBin(IntPtr hwnd, string pszRootPath, uint dwFlags);

        // P/Invoke for SHFileOperation
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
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

        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);
    }
}