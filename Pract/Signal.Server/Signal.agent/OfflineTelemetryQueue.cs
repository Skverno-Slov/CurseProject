using Signal.Server.Data.Dtos;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

public class OfflineTelemetryQueue(string queueFilePath = "telemetry_queue.jsonl")
{
    private readonly string _queueFilePath = queueFilePath;
    private readonly SemaphoreSlim _fileLock = new(1, 1);

    public async Task EnqueueAsync(CreateReadingLogDto dto)
    {
        dto.WriteDateTime ??= DateTime.UtcNow;
        await _fileLock.WaitAsync();
        try
        {
            string line = JsonSerializer.Serialize(dto);
            await File.AppendAllTextAsync(_queueFilePath, line + Environment.NewLine, Encoding.UTF8);
            Console.WriteLine($"[ОФЛАЙН-КЭШ] Метрика сохранена локально: IP={dto.IpAddress}, Param={dto.ReadingTypeIdentifier}, Val={dto.Value}, Time={dto.WriteDateTime:O}");
        }
        finally
        {
            _fileLock.Release();
        }
    }

    public async Task FlushIfAvailableAsync(HttpClient httpClient, int batchSize = 50)
    {
        if (!File.Exists(_queueFilePath)) return;

        await _fileLock.WaitAsync();
        try
        {
            var lines = (await File.ReadAllLinesAsync(_queueFilePath, Encoding.UTF8))
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .ToList();

            if (lines.Count == 0)
            {
                File.Delete(_queueFilePath);
                return;
            }

            var allCached = new List<CreateReadingLogDto>();
            foreach (var line in lines)
            {
                try
                {
                    var item = JsonSerializer.Deserialize<CreateReadingLogDto>(line);
                    if (item != null) allCached.Add(item);
                }
                catch { }
            }

            allCached = allCached.OrderBy(x => x.WriteDateTime ?? DateTime.MinValue).ToList();

            int sentCount = 0;
            while (sentCount < allCached.Count)
            {
                var batch = allCached.Skip(sentCount).Take(batchSize).ToList();
                var response = await httpClient.PostAsJsonAsync("api/equipment/logs/batch", batch);
                if (!response.IsSuccessStatusCode)
                {
                    var remaining = allCached.Skip(sentCount).Select(x => JsonSerializer.Serialize(x));
                    await File.WriteAllLinesAsync(_queueFilePath, remaining, Encoding.UTF8);
                    return;
                }
                sentCount += batch.Count;
            }

            File.Delete(_queueFilePath);
            Console.WriteLine($"[СИНХРОНИЗАЦИЯ] Успешно дослано {sentCount} закэшированных записей телеметрии на сервер.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ОФЛАЙН-КЭШ] Сервер пока недоступен для досылки кэша: {ex.Message}");
        }
        finally
        {
            _fileLock.Release();
        }
    }
}
