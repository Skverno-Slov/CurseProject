using Microsoft.Extensions.Hosting;
using Signal.agent.Models;
using Signal.Server.Data.Dtos;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;

public class NetworkPollingService(
    HttpClient httpClient,
    AgentConfigurationManager configManager,
    OfflineTelemetryQueue offlineQueue) : BackgroundService
{
    private const int Timeout = 5000;
    private const int Interval = 10;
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

            await Task.Delay(TimeSpan.FromSeconds(Interval), stoppingToken);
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
            tcpClient.ReceiveTimeout = Timeout;
            tcpClient.SendTimeout = Timeout;

            var connectTask = tcpClient.ConnectAsync(host, port);
            if (await Task.WhenAny(connectTask, Task.Delay(Timeout)) != connectTask)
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