using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using DiskCleanerPro.Models;

namespace DiskCleanerPro.Converters
{
    public class ByteSizeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is long bytes)
                return FormatBytes(bytes);
            if (value is double d)
                return FormatBytes((long)d);
            return "0 B";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string text)
                return ParseBytes(text);
            return 0L;
        }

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

    public class BooleanToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool b)
            {
                bool invert = parameter != null && bool.TryParse(parameter.ToString(), out bool p) && p;
                if (invert) b = !b;
                return b ? Visibility.Visible : Visibility.Collapsed;
            }
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Visibility v)
                return v == Visibility.Visible;
            return false;
        }
    }

    public class InverseBooleanToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool b)
                return b ? Visibility.Collapsed : Visibility.Visible;
            return Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Visibility v)
                return v != Visibility.Visible;
            return true;
        }
    }

    public class BooleanToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool b && parameter is Brush brush)
                return b ? brush : Brushes.Transparent;
            return Brushes.Transparent;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return false;
        }
    }

    public class ProgressToAngleConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is double progress)
            {
                return progress * 360;
            }
            return 0.0;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is double angle)
                return angle / 360.0;
            return 0.0;
        }
    }

    public class ScanStateToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is ScanState state)
            {
                return state switch
                {
                    ScanState.Idle => Brushes.Gray,
                    ScanState.Scanning => (Brush)Application.Current.FindResource("PrimaryBrush"),
                    ScanState.Completed => (Brush)Application.Current.FindResource("SuccessBrush"),
                    ScanState.Cancelled => Brushes.Orange,
                    ScanState.Error => (Brush)Application.Current.FindResource("ErrorBrush"),
                    _ => Brushes.Gray
                };
            }
            return Brushes.Gray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return ScanState.Idle;
        }
    }

    public class FileCategoryToIconConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is FileCategory category)
            {
                return category switch
                {
                    FileCategory.SystemTemp => "\xE770",      // Folder
                    FileCategory.UserTemp => "\xE770",         // Folder
                    FileCategory.BrowserCache => "\xE774",     // Globe
                    FileCategory.WindowsUpdate => "\xE896",    // Download
                    FileCategory.RecycleBin => "\xE74D",       // Recycle Bin
                    FileCategory.Thumbnails => "\xE91B",       // Pictures
                    FileCategory.LogFiles => "\xE8A5",         // Document
                    FileCategory.MemoryDumps => "\xE9F5",      // Bug
                    FileCategory.Prefetch => "\xE7E8",         // Speed
                    FileCategory.OldWindows => "\xE771",       // Windows
                    FileCategory.DeliveryOptimization => "\xE896", // Download
                    FileCategory.DirectXShaderCache => "\xE7E8", // Speed
                    FileCategory.WindowsDefender => "\xE72E",  // Shield
                    FileCategory.DriverPackages => "\xE7AF",   // Device
                    FileCategory.SystemErrorReports => "\xE783", // Warning
                    FileCategory.TemporaryFiles => "\xE770",   // Folder
                    FileCategory.LargeFiles => "\xE9D9",       // Large file
                    FileCategory.DuplicateFiles => "\xE8E8",   // Copy
                    FileCategory.EmptyFolders => "\xE770",     // Folder
                    FileCategory.Custom => "\xE710",           // Settings
                    _ => "\xE770"
                };
            }
            return "\xE770";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return FileCategory.Custom;
        }
    }

    public class FileCategoryToStringConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is FileCategory category)
            {
                return category switch
                {
                    FileCategory.SystemTemp => "Archivos temporales del sistema",
                    FileCategory.UserTemp => "Archivos temporales del usuario",
                    FileCategory.BrowserCache => "Caché de navegadores",
                    FileCategory.WindowsUpdate => "Archivos de actualización de Windows",
                    FileCategory.RecycleBin => "Papelera de reciclaje",
                    FileCategory.Thumbnails => "Miniaturas (Thumbnails)",
                    FileCategory.LogFiles => "Archivos de registro (Logs)",
                    FileCategory.MemoryDumps => "Volcados de memoria",
                    FileCategory.Prefetch => "Archivos Prefetch",
                    FileCategory.OldWindows => "Instalaciones anteriores de Windows",
                    FileCategory.DeliveryOptimization => "Archivos de Delivery Optimization",
                    FileCategory.DirectXShaderCache => "Caché de shaders DirectX",
                    FileCategory.WindowsDefender => "Archivos de Windows Defender",
                    FileCategory.DriverPackages => "Paquetes de controladores",
                    FileCategory.SystemErrorReports => "Informes de errores del sistema",
                    FileCategory.TemporaryFiles => "Archivos temporales varios",
                    FileCategory.LargeFiles => "Archivos grandes",
                    FileCategory.DuplicateFiles => "Archivos duplicados",
                    FileCategory.EmptyFolders => "Carpetas vacías",
                    FileCategory.Custom => "Personalizado",
                    _ => "Desconocido"
                };
            }
            return "Desconocido";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return FileCategory.Custom;
        }
    }

    public class CountToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int count)
                return count > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (value is long lcount)
                return lcount > 0 ? Visibility.Visible : Visibility.Collapsed;
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return 0;
        }
    }

    public class NullToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool invert = parameter != null && bool.TryParse(parameter.ToString(), out bool p) && p;
            bool isNull = value == null;
            if (invert) isNull = !isNull;
            return isNull ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return null;
        }
    }

    public class PercentageToWidthConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is double percent && parameter is string maxWidthStr && double.TryParse(maxWidthStr, out double maxWidth))
            {
                return Math.Max(0, Math.Min(maxWidth, maxWidth * percent / 100.0));
            }
            return 0.0;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return 0.0;
        }
    }

    public class TimeSpanToStringConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is TimeSpan ts)
            {
                if (ts.TotalHours >= 1)
                    return ts.ToString(@"hh\:mm\:ss");
                else if (ts.TotalMinutes >= 1)
                    return ts.ToString(@"mm\:ss");
                else
                    return ts.ToString(@"ss\.ff") + "s";
            }
            return "00:00";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return TimeSpan.Zero;
        }
    }

    public class DriveTypeToStringConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is DriveType type)
            {
                return type switch
                {
                    DriveType.Fixed => "Disco local",
                    DriveType.Removable => "Extraíble",
                    DriveType.Network => "Red",
                    DriveType.CDRom => "CD/DVD",
                    DriveType.Ram => "RAM",
                    DriveType.Unknown => "Desconocido",
                    _ => "Desconocido"
                };
            }
            return "Desconocido";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return DriveType.Unknown;
        }
    }

    public class BoolToCleanActionTextConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool moveToRecycleBin)
            {
                return moveToRecycleBin ? "Mover a papelera" : "Eliminar permanentemente";
            }
            return "Eliminar";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return true;
        }
    }

    public class MultiValueAndConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            foreach (var value in values)
            {
                if (value is bool b && !b) return false;
                if (value == null) return false;
                if (value == DependencyProperty.UnsetValue) return false;
            }
            return true;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            return Array.Empty<object>();
        }
    }

    public class MultiValueOrConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            foreach (var value in values)
            {
                if (value is bool b && b) return true;
            }
            return false;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            return Array.Empty<object>();
        }
    }
}