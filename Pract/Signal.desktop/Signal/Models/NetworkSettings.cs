namespace Signal.Models
{
    public class NetworkSettings
    {
        public string Address { get; set; } = "127.0.0.1";
        public string Port { get; set; } = "7007";
        public bool UseHttps { get; set; } = true;
        public string? AgentConfigFolderPath { get; set; }
    }
}