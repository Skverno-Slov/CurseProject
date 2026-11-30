using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Signal.Server.Data;
using Signal.Server.Data.Dtos;
using Signal.Server.Data.Models;

namespace Signal.Server.Services
{
    public class AuditLogService(ApplicationDbContext context)
    {
        private readonly ApplicationDbContext context = context;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static string? ResolveClientIp(HttpContext? httpContext)
        {
            if (httpContext is null)
                return null;

            if (httpContext.Request.Headers.TryGetValue("X-Forwarded-For", out var forwardedFor))
            {
                foreach (var candidate in forwardedFor.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var normalized = NormalizeIpAddress(candidate);
                    if (!string.IsNullOrEmpty(normalized))
                        return normalized;
                }
            }

            if (httpContext.Request.Headers.TryGetValue("X-Real-IP", out var realIp))
            {
                var normalized = NormalizeIpAddress(realIp.ToString());
                if (!string.IsNullOrEmpty(normalized))
                    return normalized;
            }

            return NormalizeIpAddress(httpContext.Connection.RemoteIpAddress);
        }

        public static string? NormalizeIpAddress(IPAddress? address)
        {
            if (address is null)
                return null;

            if (address.IsIPv4MappedToIPv6)
                address = address.MapToIPv4();
            else if (IPAddress.IPv6Loopback.Equals(address))
                return "127.0.0.1";

            var result = address.ToString();
            return result.Length > 45 ? result[..45] : result;
        }

        public static string? NormalizeIpAddress(string? rawIp)
        {
            if (string.IsNullOrWhiteSpace(rawIp))
                return null;

            var value = rawIp.Trim();

            if (value.StartsWith('['))
            {
                var closingBracket = value.IndexOf(']');
                if (closingBracket > 1)
                    value = value[1..closingBracket];
            }
            else if (value.Count(c => c == ':') == 1)
            {
                var colonIndex = value.IndexOf(':');
                value = value[..colonIndex];
            }

            if (IPAddress.TryParse(value, out var parsed))
                return NormalizeIpAddress(parsed);

            return null;
        }

        public async Task LogActionAsync(
            int? userId,
            string action,
            string entityName,
            int? entityId,
            object? detailsObj,
            string? ipAddress)
        {
            try
            {
                string? detailsJson = detailsObj != null
                    ? JsonSerializer.Serialize(detailsObj, JsonOptions)
                    : null;

                var normalizedIp = NormalizeIpAddress(ipAddress);

                var entry = new AdminAuditLog
                {
                    UserId = userId,
                    Action = action,
                    EntityName = entityName,
                    EntityId = entityId,
                    Details = detailsJson,
                    IpAddress = normalizedIp,
                    CreatedAt = DateTime.UtcNow
                };

                context.AdminAuditLogs.Add(entry);
                await context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка записи в журнал аудита: {ex.Message}");
            }
        }

        public async Task<PagedAuditLogsResponse> GetAuditLogsAsync(
            int page = 1,
            int pageSize = 15,
            string? entityName = null,
            string? actionFilter = null,
            string? userLogin = null,
            string? ipAddress = null)
        {
            var query = context.AdminAuditLogs
                .Include(a => a.User)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(entityName))
            {
                query = query.Where(a => a.EntityName.ToLower().Contains(entityName.ToLower()));
            }

            if (!string.IsNullOrWhiteSpace(actionFilter))
            {
                query = query.Where(a => a.Action.ToLower().Contains(actionFilter.ToLower()));
            }

            if (!string.IsNullOrWhiteSpace(userLogin))
            {
                var normalizedLogin = userLogin.Trim().ToLower();
                query = query.Where(a =>
                    (a.User != null && a.User.Login.ToLower().Contains(normalizedLogin)) ||
                    (a.User == null && "system".Contains(normalizedLogin)));
            }

            if (!string.IsNullOrWhiteSpace(ipAddress))
            {
                var normalizedFilter = ipAddress.Trim().ToLower();
                if (normalizedFilter == "127.0.0.1")
                {
                    query = query.Where(a => a.IpAddress != null &&
                        (a.IpAddress.ToLower().Contains("127.0.0.1") || a.IpAddress == "::1"));
                }
                else
                {
                    query = query.Where(a => a.IpAddress != null && a.IpAddress.ToLower().Contains(normalizedFilter));
                }
            }

            int totalCount = await query.CountAsync();

            var rawLogs = await query
                .OrderByDescending(a => a.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(a => new
                {
                    a.AuditLogId,
                    a.UserId,
                    UserLogin = a.User != null ? a.User.Login : "system",
                    a.Action,
                    a.EntityName,
                    a.EntityId,
                    a.Details,
                    a.IpAddress,
                    a.CreatedAt
                })
                .ToListAsync();

            var logs = rawLogs
                .Select(a => new AdminAuditLogDto(
                    a.AuditLogId,
                    a.UserId,
                    a.UserLogin,
                    a.Action,
                    a.EntityName,
                    a.EntityId,
                    a.Details,
                    NormalizeIpAddress(a.IpAddress) ?? a.IpAddress ?? "—",
                    a.CreatedAt
                ))
                .ToList();

            return new PagedAuditLogsResponse
            {
                Logs = logs,
                TotalCount = totalCount
            };
        }
    }
}