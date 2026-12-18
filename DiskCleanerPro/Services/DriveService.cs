using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using DiskCleanerPro.Models;
using Serilog;

namespace DiskCleanerPro.Services
{
    public interface IDriveService
    {
        event Action<List<DriveInfoModel>> DrivesChanged;
        Task<List<DriveInfoModel>> GetDrivesAsync();
        Task RefreshAsync();
    }

    public class DriveService : IDriveService
    {
        private List<DriveInfoModel> _drives = new();

        public event Action<List<DriveInfoModel>> DrivesChanged;

        public async Task<List<DriveInfoModel>> GetDrivesAsync()
        {
            await RefreshAsync();
            return _drives;
        }

        public async Task RefreshAsync()
        {
            var drives = new List<DriveInfoModel>();

            await Task.Run(() =>
            {
                try
                {
                    var logicalDrives = DriveInfo.GetDrives();

                    foreach (var drive in logicalDrives)
                    {
                        try
                        {
                            if (!drive.IsReady)
                                continue;

                            var model = new DriveInfoModel
                            {
                                Name = drive.Name,
                                Label = drive.VolumeLabel,
                                TotalSize = drive.TotalSize,
                                FreeSpace = drive.AvailableFreeSpace,
                                UsedSpace = drive.TotalSize - drive.AvailableFreeSpace,
                                DriveType = drive.DriveType,
                                IsSystemDrive = drive.Name.Equals(Environment.SystemDirectory.Substring(0, 3), StringComparison.OrdinalIgnoreCase)
                            };

                            drives.Add(model);
                        }
                        catch (Exception ex)
                        {
                            Log.Debug(ex, \"Error reading drive {Drive}\", drive.Name);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(ex, \"Error getting drives\");
                }
            });

            _drives = drives.OrderByDescending(d => d.IsSystemDrive).ThenBy(d => d.Name).ToList();
            DrivesChanged?.Invoke(_drives);
        }
    }
}
