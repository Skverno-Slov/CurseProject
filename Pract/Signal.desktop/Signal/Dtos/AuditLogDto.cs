using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Signal.Dtos
{
    public class AuditLogDto
    {
        [JsonPropertyName("auditLogId")]
        public int AuditLogId { get; set; }

        [JsonPropertyName("userId")]
        public int? UserId { get; set; }

        [JsonPropertyName("userLogin")]
        public string? UserLogin { get; set; }

        [JsonPropertyName("action")]
        public string Action { get; set; } = string.Empty;

        [JsonPropertyName("entityName")]
        public string EntityName { get; set; } = string.Empty;

        [JsonPropertyName("entityId")]
        public int? EntityId { get; set; }

        [JsonPropertyName("details")]
        public string? Details { get; set; }

        [JsonPropertyName("ipAddress")]
        public string? IpAddress { get; set; }

        [JsonPropertyName("createdAt")]
        public DateTime CreatedAt { get; set; }

        [JsonIgnore]
        public string DisplayIpAddress => string.IsNullOrWhiteSpace(IpAddress) ? "—" : IpAddress;
    }

    public class PagedAuditLogsResponse
    {
        [JsonPropertyName("logs")]
        public List<AuditLogDto> Logs { get; set; } = new();

        [JsonPropertyName("totalCount")]
        public int TotalCount { get; set; }
    }
}