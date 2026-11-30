using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Signal.agent.Models;
using Signal.Server.Data.Dtos;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

class Program
{
    static async Task Main(string[] args)
    {
        Console.Write("Введите IP-адрес или домен API сервера: ");
        string apiHost = Console.ReadLine()?.Trim() ?? "localhost";
        if (string.IsNullOrWhiteSpace(apiHost)) apiHost = "localhost";

        Console.Write("Введите порт API сервера: ");
        string apiPort = Console.ReadLine()?.Trim() ?? "5000";
        if (string.IsNullOrWhiteSpace(apiPort)) apiPort = "5000";

        string baseApiUrl = $"http://{apiHost}:{apiPort}/";

        var httpClient = new HttpClient
        {
            BaseAddress = new Uri(baseApiUrl),
            Timeout = TimeSpan.FromSeconds(10)
        };

        var configManager = new AgentConfigurationManager();
        var offlineQueue = new OfflineTelemetryQueue("telemetry_queue.jsonl");

        IHostBuilder hostBuilder = Host.CreateDefaultBuilder(args)
            .ConfigureServices((hostContext, services) =>
            {
                services.AddSingleton(httpClient);
                services.AddSingleton(configManager);
                services.AddSingleton(offlineQueue);
                services.AddHostedService<NetworkPollingService>();
            });

        await hostBuilder.RunConsoleAsync();
    }
}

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

public class NetworkPollingService(
    HttpClient httpClient,
    AgentConfigurationManager configManager,
    OfflineTelemetryQueue offlineQueue) : BackgroundService
{
    private readonly HttpClient _httpClient = httpClient;
    private readonly AgentConfigurationManager _configManager = configManager;
    private readonly OfflineTelemetryQueue _offlineQueue = offlineQueue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await _offlineQueue.FlushIfAvailableAsync(_httpClient);

            List<DeviceConfig> devices = await _configManager.LoadLocalConfigAsync("devices.json");

            foreach (var device in devices)
            {
                if (stoppingToken.IsCancellationRequested) break;
                await PollDeviceAsync(device);
            }

            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    private async Task PollDeviceAsync(DeviceConfig device)
    {
        string endpoint = device.Ip?.Trim() ?? string.Empty;
        var (host, port) = ParseHostAndPort(endpoint, 23);
        if (string.IsNullOrWhiteSpace(host))
        {
            Console.WriteLine("[ОШИБКА] Не указан адрес устройства в конфигурации.");
            return;
        }

        using var tcpClient = new TcpClient();
        try
        {
            tcpClient.ReceiveTimeout = 5000;
            tcpClient.SendTimeout = 5000;

            var connectTask = tcpClient.ConnectAsync(host, port);
            if (await Task.WhenAny(connectTask, Task.Delay(5000)) != connectTask)
            {
                Console.WriteLine($"[ОШИБКА] Таймаут подключения к {host}:{port}");
                return;
            }
            await connectTask;

            using var stream = tcpClient.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII);
            using var writer = new StreamWriter(stream, Encoding.ASCII) { AutoFlush = true };

            string prompt = "(Q=Quit) Telnet-->";

            await ReadUntilTimeoutOrTokenAsync(reader, "Enter name:");
            await writer.WriteLineAsync(device.Login);

            await ReadUntilTimeoutOrTokenAsync(reader, "Enter password:");
            await writer.WriteLineAsync(device.Password);

            string response = await ReadUntilTimeoutOrTokenAsync(reader, prompt);
            if (!response.Contains(prompt))
            {
                Console.WriteLine($"[ОШИБКА] Не удалось войти в CLI на {host}:{port}. Неверный логин/пароль");
                return;
            }

            foreach (var param in device.Params)
            {
                await writer.WriteLineAsync(param.Command);

                string rawResult = await ReadUntilTimeoutOrTokenAsync(reader, prompt);
                string cleanedResult = ExtractValueFromResponse(rawResult);
                string finalValue = ProcessValue(cleanedResult, param);

                Console.WriteLine($"IP: {endpoint} | Команда: {param.Command} | Итог: {finalValue}");

                var logDto = new CreateReadingLogDto
                {
                    IpAddress = endpoint,
                    ReadingTypeIdentifier = param.Name,
                    Value = finalValue,
                    WriteDateTime = DateTime.UtcNow
                };

                try
                {
                    var apiResponse = await _httpClient.PostAsJsonAsync("api/equipment/logs", logDto);
                    if (!apiResponse.IsSuccessStatusCode)
                    {
                        await _offlineQueue.EnqueueAsync(logDto);
                    }
                    else
                    {
                        await _offlineQueue.FlushIfAvailableAsync(_httpClient);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[СЕТЬ НЕДОСТУПНА] IP: {endpoint} | Перевод пакета {param.Name}={finalValue} в локальную очередь ({ex.Message})");
                    await _offlineQueue.EnqueueAsync(logDto);
                }
            }

            await writer.WriteLineAsync("Q");
            Console.WriteLine("------");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ОШИБКА] Исключение при опросе {host}:{port}: {ex.Message}");
        }
    }

    private static (string Host, int Port) ParseHostAndPort(string? endpoint, int defaultPort = 23)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
            return (string.Empty, defaultPort);

        string value = endpoint.Trim();

        if (value.StartsWith('['))
        {
            int closingBracket = value.IndexOf(']');
            if (closingBracket > 1)
            {
                string ipv6Host = value[1..closingBracket].Trim();
                string rest = value[(closingBracket + 1)..].Trim();
                if (rest.StartsWith(':') &&
                    int.TryParse(rest[1..], out int parsedIpv6Port) &&
                    parsedIpv6Port is >= 1 and <= 65535)
                {
                    return (ipv6Host, parsedIpv6Port);
                }
                return (ipv6Host, defaultPort);
            }
        }

        int firstColon = value.IndexOf(':');
        int lastColon = value.LastIndexOf(':');
        if (firstColon > 0 && firstColon == lastColon)
        {
            string host = value[..firstColon].Trim();
            string portPart = value[(firstColon + 1)..].Trim();

            if (int.TryParse(portPart, out int parsedPort) && parsedPort is >= 1 and <= 65535)
                return (host, parsedPort);

            if (string.IsNullOrEmpty(portPart))
                return (host, defaultPort);
        }

        return (value, defaultPort);
    }

    private async Task<string> ReadUntilTimeoutOrTokenAsync(StreamReader reader, string token)
    {
        var sb = new StringBuilder();
        char[] buffer = new char[1];
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        try
        {
            while (!cts.Token.IsCancellationRequested)
            {
                int readCount = await reader.ReadAsync(buffer, 0, 1);
                if (readCount == 0) break;
                sb.Append(buffer[0]);
                if (sb.ToString().Contains(token)) break;
            }
        }
        catch (ObjectDisposedException) { }
        catch (IOException) { }

        return sb.ToString();
    }

    private string ExtractValueFromResponse(string rawResponse)
    {
        if (string.IsNullOrEmpty(rawResponse)) return string.Empty;
        int equalSignIndex = rawResponse.IndexOf('=');
        if (equalSignIndex == -1) return rawResponse.Trim();

        string valuePart = rawResponse.Substring(equalSignIndex + 1);
        string[] lines = valuePart.Split(new[] { "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        return lines.Length > 0 ? lines[0].Trim() : valuePart.Trim();
    }

    private string ProcessValue(string value, ParamConfig param)
    {
        if (param.Uncorrect != null && value.Equals(param.Uncorrect, StringComparison.OrdinalIgnoreCase))
            return "n/a";

        if (param.Annotations != null && param.Annotations.Count > 0)
        {
            if (param.Annotations.TryGetValue(value, out var interpretedValue))
                return interpretedValue;
            return "n/a";
        }

        return value;
    }
}