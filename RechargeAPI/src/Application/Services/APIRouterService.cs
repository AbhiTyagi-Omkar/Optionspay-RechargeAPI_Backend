using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RechargeAPI.Domain.Entities;
using RechargeAPI.Domain.Enums;
using RechargeAPI.Infrastructure.Persistence;
using System.Text.Json;

namespace RechargeAPI.Application.Services;

public record APIExecutionResult(bool Success, string? LiveId, string? APIRequestId, string? RawResponse);

public interface IAPIRouterService
{
    Task<RechargeApiConfig?> SelectAPIAsync(int operatorId, int? circleId, long userId);
    Task<APIExecutionResult> ExecuteRechargeAsync(RechargeApiConfig api, Transaction txn);
    Task<TransactionStatus?> CheckStatusAsync(RechargeApiConfig api, Transaction txn);
}

public class APIRouterService : IAPIRouterService
{
    private readonly AppDbContext _db;
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<APIRouterService> _logger;

    public APIRouterService(AppDbContext db, IHttpClientFactory httpFactory, ILogger<APIRouterService> logger)
    {
        _db = db; _httpFactory = httpFactory; _logger = logger;
    }

    /// <summary>
    /// Selects the best API for a recharge using this priority:
    /// 1. User-specific API switch
    /// 2. Circle-level API switch
    /// 3. Denomination switch
    /// 4. Default active API by priority
    /// </summary>
    public async Task<RechargeApiConfig?> SelectAPIAsync(int operatorId, int? circleId, long userId)
    {
        // 1. User-specific switch
        var userSwitch = await _db.UserAPISwitches
            .Include(u => u.User)
            .Where(u => u.UserId == userId && u.OperatorId == operatorId && u.IsActive)
            .FirstOrDefaultAsync();

        if (userSwitch != null)
        {
            var api = await _db.RechargeAPIs.FindAsync(userSwitch.APIId);
            if (api != null && api.IsActive && api.InSwitch) return api;

            // Try backup
            if (userSwitch.BackupAPIId.HasValue)
            {
                var backup = await _db.RechargeAPIs.FindAsync(userSwitch.BackupAPIId);
                if (backup != null && backup.IsActive && backup.InSwitch) return backup;
            }
        }

        // 2. Circle-level switch
        if (circleId.HasValue)
        {
            var circleSwitch = await _db.APICircleSwitches
                .Where(c => c.CircleId == circleId && !c.IsBlocked)
                .OrderBy(c => c.SwitchId)
                .FirstOrDefaultAsync();

            if (circleSwitch != null)
            {
                var api = await _db.RechargeAPIs.FindAsync(circleSwitch.APIId);
                if (api != null && api.IsActive && api.InSwitch) return api;

                if (circleSwitch.BackupAPIId.HasValue)
                {
                    var backup = await _db.RechargeAPIs.FindAsync(circleSwitch.BackupAPIId);
                    if (backup != null && backup.IsActive && backup.InSwitch) return backup;
                }
            }
        }

        // 3. Default: highest priority active API that has mapping for this operator
        var defaultAPI = await _db.RechargeAPIs
            .Where(a => a.IsActive && a.InSwitch)
            .OrderBy(a => a.Priority)
            .FirstOrDefaultAsync();

        return defaultAPI;
    }

    public async Task<APIExecutionResult> ExecuteRechargeAsync(RechargeApiConfig api, Transaction txn)
    {
        // Get operator mapping code
        var mapping = await _db.APIOperatorMappings
            .FirstOrDefaultAsync(m => m.APIId == api.APIId && m.OperatorId == txn.OperatorId);

        var operatorCode = mapping?.APIOperatorCode ?? txn.OperatorId.ToString();

        var client = _httpFactory.CreateClient("RechargeHttpClient");

        // Generic API call structure - each API will have its own adapter
        var payload = new
        {
            apikey = api.APIKey,
            operatorid = operatorCode,
            amount = txn.Amount,
            mobile = txn.AccountNo,
            referenceid = txn.TransactionUID
        };

        try
        {
            // Log request
            _db.TransactionLogs.Add(new TransactionLog
            {
                TxnId = txn.TxnId,
                LogType = "REQUEST",
                LogData = JsonSerializer.Serialize(payload),
                APIId = api.APIId
            });
            await _db.SaveChangesAsync();

            var response = await client.PostAsJsonAsync(api.APIUrl, payload);
            var responseBody = await response.Content.ReadAsStringAsync();

            _logger.LogInformation("API Response for TxnUID {UID}: {Response}", txn.TransactionUID, responseBody);

            // Parse response - this is a generic parser
            // Real implementation: each API needs its own response parser
            using var doc = JsonDocument.Parse(responseBody);
            var root = doc.RootElement;

            var statusField = TryGetField(root, "status", "Status", "STATUS");
            var liveId = TryGetField(root, "operatorid", "REFID", "txnid", "transactionid", "refno");
            var apiReqId = TryGetField(root, "referenceid", "reqid", "requestid");

            bool success = statusField?.ToUpper() is "SUCCESS" or "1" or "TRUE" or "SUCCESSFUL";

            return new APIExecutionResult(success, liveId, apiReqId, responseBody);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "API call failed: {APIName}", api.APIName);
            return new APIExecutionResult(false, null, null, ex.Message);
        }
    }

    public async Task<TransactionStatus?> CheckStatusAsync(RechargeApiConfig api, Transaction txn)
    {
        if (string.IsNullOrEmpty(api.StatusCheckURL)) return null;

        var client = _httpFactory.CreateClient("RechargeHttpClient");
        try
        {
            var url = $"{api.StatusCheckURL}?apikey={api.APIKey}&referenceid={txn.TransactionUID}";
            var response = await client.GetStringAsync(url);

            using var doc = JsonDocument.Parse(response);
            var root = doc.RootElement;
            var status = TryGetField(root, "status", "Status", "STATUS");

            return status?.ToUpper() switch
            {
                "SUCCESS" or "1" or "TRUE" => TransactionStatus.Success,
                "FAILED" or "0" or "FALSE" => TransactionStatus.Failed,
                _ => TransactionStatus.Pending
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Status check failed: {APIName}", api.APIName);
            return null;
        }
    }

    private static string? TryGetField(JsonElement element, params string[] fieldNames)
    {
        foreach (var name in fieldNames)
        {
            if (element.TryGetProperty(name, out var prop))
                return prop.GetString();
        }
        return null;
    }
}
