using Signal.agent.Models;
using System.Text.Encodings.Web;
using System.Text.Json;

public class AgentConfigurationManager
{
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public async Task<List<DeviceConfig>> LoadLocalConfigAsync(string filePath = "devices.json")
    {
        try
        {
            if (!File.Exists(filePath))
            {
                Console.WriteLine($"[КОНФИГ] Локальный файл {filePath} не найден. Создаём пустой список устройств...");
                await File.WriteAllTextAsync(filePath, "[]");
                return new List<DeviceConfig>();
            }

            string jsonString = await File.ReadAllTextAsync(filePath);
            if (string.IsNullOrWhiteSpace(jsonString))
                return new List<DeviceConfig>();

            var devices = JsonSerializer.Deserialize<List<DeviceConfig>>(jsonString, _jsonOptions);
            return devices ?? new List<DeviceConfig>();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ОШИБКА] Ошибка чтения конфигурации {filePath}: {ex.Message}");
            return new List<DeviceConfig>();
        }
    }
}
