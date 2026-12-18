using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.IO;

namespace DiskCleanerPro.Models
{
    public enum ScanState
    {
        Idle,
        Scanning,
        Completed,
        Cancelled,
        Error
    }

    public enum FileCategory
    {
        SystemTemp,
        UserTemp,
        BrowserCache,
        WindowsUpdate,
        RecycleBin,
        Thumbnails,
        LogFiles,
        MemoryDumps,
        Prefetch,
        OldWindows,
        DeliveryOptimization,
        DirectXShaderCache,
        WindowsDefender,
        DriverPackages,
        SystemErrorReports,
        TemporaryFiles,
        LargeFiles,
        DuplicateFiles,
        EmptyFolders,
        Custom
    }

    public enum CleanAction
    {
        Delete,
        MoveToRecycleBin,
        Compress,
        Archive
    }

    public class ScanCategory : INotifyPropertyChanged
    {
        private string _name;
        private string _description;
        private FileCategory _category;
        private string _icon;
        private long _totalSize;
        private int _fileCount;
        private bool _isSelected;
        private bool _isEnabled;
        private ScanState _state;
        private string _path;

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); }
        }

        public string Description
        {
            get => _description;
            set { _description = value; OnPropertyChanged(); }
        }

        public FileCategory Category
        {
            get => _category;
            set { _category = value; OnPropertyChanged(); }
        }

        public string Icon
        {
            get => _icon;
            set { _icon = value; OnPropertyChanged(); }
        }

        public long TotalSize
        {
            get => _totalSize;
            set { _totalSize = value; OnPropertyChanged(); OnPropertyChanged(nameof(FormattedSize)); }
        }

        public string FormattedSize => ByteSizeConverter.FormatBytes(TotalSize);

        public int FileCount
        {
            get => _fileCount;
            set { _fileCount = value; OnPropertyChanged(); }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(); }
        }

        public bool IsEnabled
        {
            get => _isEnabled;
            set { _isEnabled = value; OnPropertyChanged(); }
        }

        public ScanState State
        {
            get => _state;
            set { _state = value; OnPropertyChanged(); }
        }

        public string Path
        {
            get => _path;
            set { _path = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class ScanResult : INotifyPropertyChanged
    {
        private string _name;
        private string _path;
        private long _size;
        private DateTime _lastAccessed;
        private DateTime _created;
        private FileCategory _category;
        private bool _isSelected;
        private string _extension;
        private bool _isSystemFile;
        private bool _isHidden;

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); }
        }

        public string Path
        {
            get => _path;
            set { _path = value; OnPropertyChanged(); }
        }

        public long Size
        {
            get => _size;
            set { _size = value; OnPropertyChanged(); OnPropertyChanged(nameof(FormattedSize)); }
        }

        public string FormattedSize => ByteSizeConverter.FormatBytes(Size);

        public DateTime LastAccessed
        {
            get => _lastAccessed;
            set { _lastAccessed = value; OnPropertyChanged(); }
        }

        public DateTime Created
        {
            get => _created;
            set { _created = value; OnPropertyChanged(); }
        }

        public FileCategory Category
        {
            get => _category;
            set { _category = value; OnPropertyChanged(); }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(); }
        }

        public string Extension
        {
            get => _extension;
            set { _extension = value; OnPropertyChanged(); }
        }

        public bool IsSystemFile
        {
            get => _isSystemFile;
            set { _isSystemFile = value; OnPropertyChanged(); }
        }

        public bool IsHidden
        {
            get => _isHidden;
            set { _isHidden = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class DriveInfoModel : INotifyPropertyChanged
    {
        private string _name;
        private string _label;
        private long _totalSize;
        private long _freeSpace;
        private long _usedSpace;
        private DriveType _driveType;
        private bool _isSystemDrive;
        private double _usagePercentage;

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); }
        }

        public string Label
        {
            get => _label;
            set { _label = value; OnPropertyChanged(); }
        }

        public long TotalSize
        {
            get => _totalSize;
            set { _totalSize = value; OnPropertyChanged(); OnPropertyChanged(nameof(FormattedTotalSize)); UpdateUsage(); }
        }

        public string FormattedTotalSize => ByteSizeConverter.FormatBytes(TotalSize);

        public long FreeSpace
        {
            get => _freeSpace;
            set { _freeSpace = value; OnPropertyChanged(); OnPropertyChanged(nameof(FormattedFreeSpace)); UpdateUsage(); }
        }

        public string FormattedFreeSpace => ByteSizeConverter.FormatBytes(FreeSpace);

        public long UsedSpace
        {
            get => _usedSpace;
            set { _usedSpace = value; OnPropertyChanged(); OnPropertyChanged(nameof(FormattedUsedSpace)); UpdateUsage(); }
        }

        public string FormattedUsedSpace => ByteSizeConverter.FormatBytes(UsedSpace);

        public DriveType DriveType
        {
            get => _driveType;
            set { _driveType = value; OnPropertyChanged(); }
        }

        public bool IsSystemDrive
        {
            get => _isSystemDrive;
            set { _isSystemDrive = value; OnPropertyChanged(); }
        }

        public double UsagePercentage
        {
            get => _usagePercentage;
            set { _usagePercentage = value; OnPropertyChanged(); }
        }

        private void UpdateUsage()
        {
            if (TotalSize > 0)
                UsagePercentage = (double)UsedSpace / TotalSize * 100;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class CleanupSettings
    {
        public bool CreateSystemRestorePoint { get; set; } = true;
        public bool MoveToRecycleBin { get; set; } = true;
        public bool RequireAdminForSystemFiles { get; set; } = true;
        public bool SkipFilesInUse { get; set; } = true;
        public bool VerifyDeletion { get; set; } = true;
        public int MinFileAgeDays { get; set; } = 7;
        public long MinFileSizeBytes { get; set; } = 1024; // 1 KB
        public List<string> ExcludePaths { get; set; } = new();
        public List<string> ExcludeExtensions { get; set; } = new();
        public bool EnableLogging { get; set; } = true;
        public bool ShowNotifications { get; set; } = true;
        public bool AutoScanOnStartup { get; set; } = false;
        public ScanDepth ScanDepth { get; set; } = ScanDepth.Standard;
    }

    public enum ScanDepth
    {
        Quick,
        Standard,
        Deep,
        Custom
    }

    public class CleanupResult
    {
        public long TotalSpaceFreed { get; set; }
        public int TotalFilesDeleted { get; set; }
        public int TotalErrors { get; set; }
        public TimeSpan Duration { get; set; }
        public List<CleanupItemResult> ItemResults { get; set; } = new();
        public bool Success => TotalErrors == 0;
        public string FormattedSpaceFreed => ByteSizeConverter.FormatBytes(TotalSpaceFreed);
        public string FormattedDuration => Duration.ToString(@"hh\:mm\:ss");
    }

    public class CleanupItemResult
    {
        public string CategoryName { get; set; }
        public long SpaceFreed { get; set; }
        public int FilesDeleted { get; set; }
        public int Errors { get; set; }
        public List<string> ErrorMessages { get; set; } = new();
        public bool Success => Errors == 0;
    }

    public class LargeFileItem : INotifyPropertyChanged
    {
        private string _name;
        private string _path;
        private long _size;
        private DateTime _lastModified;
        private string _extension;
        private bool _isSelected;

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); }
        }

        public string Path
        {
            get => _path;
            set { _path = value; OnPropertyChanged(); }
        }

        public long Size
        {
            get => _size;
            set { _size = value; OnPropertyChanged(); OnPropertyChanged(nameof(FormattedSize)); }
        }

        public string FormattedSize => ByteSizeConverter.FormatBytes(Size);

        public DateTime LastModified
        {
            get => _lastModified;
            set { _lastModified = value; OnPropertyChanged(); }
        }

        public string Extension
        {
            get => _extension;
            set { _extension = value; OnPropertyChanged(); }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class DuplicateFileGroup : INotifyPropertyChanged
    {
        private string _hash;
        private long _size;
        private List<DuplicateFileItem> _files;
        private int _selectedCount;

        public string Hash
        {
            get => _hash;
            set { _hash = value; OnPropertyChanged(); }
        }

        public long Size
        {
            get => _size;
            set { _size = value; OnPropertyChanged(); OnPropertyChanged(nameof(FormattedSize)); }
        }

        public string FormattedSize => ByteSizeConverter.FormatBytes(Size);

        public List<DuplicateFileItem> Files
        {
            get => _files;
            set { _files = value; OnPropertyChanged(); OnPropertyChanged(nameof(FileCount)); }
        }

        public int FileCount => Files?.Count ?? 0;

        public int SelectedCount
        {
            get => _selectedCount;
            set { _selectedCount = value; OnPropertyChanged(); }
        }

        public long PotentialSavings => Size * (FileCount - 1);

        public string FormattedPotentialSavings => ByteSizeConverter.FormatBytes(PotentialSavings);

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class DuplicateFileItem : INotifyPropertyChanged
    {
        private string _path;
        private DateTime _created;
        private DateTime _modified;
        private bool _isSelected;
        private bool _isOriginal;

        public string Path
        {
            get => _path;
            set { _path = value; OnPropertyChanged(); }
        }

        public string Name => System.IO.Path.GetFileName(Path);

        public string Directory => System.IO.Path.GetDirectoryName(Path);

        public DateTime Created
        {
            get => _created;
            set { _created = value; OnPropertyChanged(); }
        }

        public DateTime Modified
        {
            get => _modified;
            set { _modified = value; OnPropertyChanged(); }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(); }
        }

        public bool IsOriginal
        {
            get => _isOriginal;
            set { _isOriginal = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class EmptyFolderItem : INotifyPropertyChanged
    {
        private string _path;
        private DateTime _created;
        private bool _isSelected;

        public string Path
        {
            get => _path;
            set { _path = value; OnPropertyChanged(); }
        }

        public string Name => System.IO.Path.GetFileName(Path);

        public string ParentDirectory => System.IO.Path.GetDirectoryName(Path);

        public DateTime Created
        {
            get => _created;
            set { _created = value; OnPropertyChanged(); }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public static class ByteSizeConverter
    {
        public static string FormatBytes(long bytes)
        {
            if (bytes < 0) return "0 B";

            string[] suffixes = { "B", "KB", "MB", "GB", "TB", "PB" };
            int index = 0;
            double size = bytes;

            while (size >= 1024 && index < suffixes.Length - 1)
            {
                size /= 1024;
                index++;
            }

            return $"{size:0.##} {suffixes[index]}";
        }

        public static long ParseBytes(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;

            text = text.Trim().ToUpperInvariant();
            var match = System.Text.RegularExpressions.Regex.Match(text, @"^([\d.]+)\s*(B|KB|MB|GB|TB|PB)?$");

            if (!match.Success) return 0;

            double value = double.Parse(match.Groups[1].Value);
            string unit = match.Groups[2].Value;

            return unit switch
            {
                "KB" => (long)(value * 1024),
                "MB" => (long)(value * 1024 * 1024),
                "GB" => (long)(value * 1024 * 1024 * 1024),
                "TB" => (long)(value * 1024L * 1024 * 1024 * 1024),
                "PB" => (long)(value * 1024L * 1024 * 1024 * 1024 * 1024),
                _ => (long)value
            };
        }
    }
}
