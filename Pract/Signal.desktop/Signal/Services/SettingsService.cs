using Signal.Models;
using System;
using System.IO;
using System.Text.Json;

namespace Signal.Services
{
    public static class SettingsService
    {
        private static readonly string AppFolderName = "signal";
        private static readonly string FileName = "network_settings.json";

        private static readonly string FolderPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            AppFolderName
        );

        private static readonly string FilePath = Path.Combine(FolderPath, FileName);

        public static event Action? SettingsChanged;

        public static void Save(NetworkSettings settings)
        {
            try
            {
                Directory.CreateDirectory(FolderPath);
                string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(FilePath, json);
                SettingsChanged?.Invoke();
            }
            catch (Exception)
            {
            }
        }

        public static NetworkSettings Load()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return new NetworkSettings();

                string json = File.ReadAllText(FilePath);
                return JsonSerializer.Deserialize<NetworkSettings>(json) ?? new NetworkSettings();
            }
            catch (Exception)
            {
                return new NetworkSettings();
            }
        }
    }
}