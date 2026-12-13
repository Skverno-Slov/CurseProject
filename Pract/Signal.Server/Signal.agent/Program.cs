using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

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
