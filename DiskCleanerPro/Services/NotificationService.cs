using System;
using System.Threading.Tasks;
using System.Windows;
using DiskCleanerPro.Models;
using Serilog;

namespace DiskCleanerPro.Services
{
    public interface INotificationService
    {
        void ShowScanCompleted(string message, long spaceFound);
        void ShowCleanupCompleted(CleanupResult result);
        void ShowError(string title, string message);
        void ShowInfo(string title, string message);
        void ShowProgress(string title, string message, double progress);
    }

    public class NotificationService : INotificationService
    {
        private readonly bool _enabled;

        public NotificationService(bool enabled = true)
        {
            _enabled = enabled;
        }

        public void ShowScanCompleted(string message, long spaceFound)
        {
            if (!_enabled) return;

            try
            {
                MessageBox.Show(
                    $"{message}
Espacio recuperable: {ByteSizeConverter.FormatBytes(spaceFound)}",
                    "DiskCleaner Pro - Escaneo completado",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Log.Debug(ex, \"Failed to show notification\");
            }
        }

        public void ShowCleanupCompleted(CleanupResult result)
        {
            if (!_enabled) return;

            try
            {
                MessageBox.Show(
                    $"Archivos eliminados: {result.TotalFilesDeleted}
Espacio liberado: {result.FormattedSpaceFreed}
Duración: {result.FormattedDuration}",
                    "DiskCleaner Pro - Limpieza completada",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Log.Debug(ex, \"Failed to show notification\");
            }
        }

        public void ShowError(string title, string message)
        {
            if (!_enabled) return;

            try
            {
                MessageBox.Show(message, $"DiskCleaner Pro - {title}", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                Log.Debug(ex, \"Failed to show notification\");
            }
        }

        public void ShowInfo(string title, string message)
        {
            if (!_enabled) return;

            try
            {
                MessageBox.Show(message, $"DiskCleaner Pro - {title}", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Log.Debug(ex, \"Failed to show notification\");
            }
        }

        public void ShowProgress(string title, string message, double progress)
        {
            // Progress notifications using MessageBox
        }
    }
}
