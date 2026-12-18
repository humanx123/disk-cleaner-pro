using System;
using System.IO;
using System.Text.Json;
using DiskCleanerPro.Models;
using Serilog;

namespace DiskCleanerPro.Services
{
    public interface ISettingsService
    {
        CleanupSettings Settings { get; }
        Task LoadAsync();
        Task SaveAsync();
        void ResetToDefaults();
    }

    public class SettingsService : ISettingsService
    {
        private readonly string _settingsPath;
        private CleanupSettings _settings;

        public CleanupSettings Settings => _settings ??= new CleanupSettings();

        public SettingsService()
        {
            var appDataPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DiskCleanerPro");

            Directory.CreateDirectory(appDataPath);
            _settingsPath = Path.Combine(appDataPath, "settings.json");
        }

        public async Task LoadAsync()
        {
            try
            {
                if (File.Exists(_settingsPath))
                {
                    var json = await File.ReadAllTextAsync(_settingsPath);
                    var options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };
                    _settings = JsonSerializer.Deserialize<CleanupSettings>(json, options) ?? new CleanupSettings();
                    Log.Information("Settings loaded from {Path}", _settingsPath);
                }
                else
                {
                    _settings = new CleanupSettings();
                    Log.Information("Using default settings");
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error loading settings");
                _settings = new CleanupSettings();
            }
        }

        public async Task SaveAsync()
        {
            try
            {
                var options = new JsonSerializerOptions
                {
                    WriteIndented = true
                };
                var json = JsonSerializer.Serialize(_settings, options);
                await File.WriteAllTextAsync(_settingsPath, json);
                Log.Information("Settings saved to {Path}", _settingsPath);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error saving settings");
            }
        }

        public void ResetToDefaults()
        {
            _settings = new CleanupSettings();
        }
    }
}