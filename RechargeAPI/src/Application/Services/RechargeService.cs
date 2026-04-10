using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RechargeAPI.Application.DTOs;
using RechargeAPI.Domain.Entities;
using RechargeAPI.Domain.Enums;
using RechargeAPI.Infrastructure.Persistence;

namespace RechargeAPI.Application.Services;

public interface IRechargeService
{
    Task<ApiResponse<RechargeResponseDto>> InitiateRechargeAsync(long userId, InitiateRechargeRequest request);
    Task<ApiResponse<RechargeStatusDto>> CheckStatusAsync(long txnId);
    Task<ApiResponse<bool>> RaiseDisputeAsync(long userId, long txnId, string reason);
    Task<ApiResponse<PagedResult<TransactionReportDto>>> GetTransactionReportAsync(long userId, TransactionFilterRequest filter);
}

public class RechargeService : IRechargeService
{
    private readonly AppDbContext _db;
    private readonly IWalletService _wallet;
    private readonly ICommissionService _commission;
    private readonly IAPIRouterService _apiRouter;
    private readonly INotificationService _notification;
    private readonly ILogger<RechargeService> _logger;

    public RechargeService(AppDbContext db, IWalletService wallet, ICommissionService commission,
        IAPIRouterService apiRouter, INotificationService notification, ILogger<RechargeService> logger)
    {
        _db = db; _wallet = wallet; _commission = commission;
        _apiRouter = apiRouter; _notification = notification; _logger = logger;
    }

    public async Task<ApiResponse<RechargeResponseDto>> InitiateRechargeAsync(long userId, InitiateRechargeRequest request)
    {
        // 1. Validate user and wallet
        var wallet = await _db.Wallets.FirstOrDefaultAsync(w => w.UserId == userId);
        if (wallet == null) return new ApiResponse<RechargeResponseDto>(false, "Wallet not found.");
        if (wallet.Balance < request.Amount)
            return new ApiResponse<RechargeResponseDto>(false, "Insufficient wallet balance.");

        // 2. Get operator
        var op = await _db.Operators.FindAsync(request.OperatorId);
        if (op == null || !op.IsActive)
            return new ApiResponse<RechargeResponseDto>(false, "Invalid operator.");

        // 3. Calculate commission
        var commission = await _commission.CalculateCommissionAsync(userId, request.OperatorId, request.CircleId, request.Amount);

        // 4. Select API using router (with switching logic)
        var api = await _apiRouter.SelectAPIAsync(request.OperatorId, request.CircleId, userId);
        if (api == null)
            return new ApiResponse<RechargeResponseDto>(false, "No active recharge API available.");

        // 5. Create transaction record
        var txnUid = GenerateTxnUID();
        var txn = new Transaction
        {
            TransactionUID = txnUid,
            UserId = userId,
            CategoryId = op.CategoryId,
            OperatorId = request.OperatorId,
            CircleId = request.CircleId,
            AccountNo = request.AccountNo,
            Amount = request.Amount,
            DebitAmount = request.Amount - commission,
            CommissionAmount = commission,
            OpeningBalance = wallet.Balance,
            APIId = api.APIId,
            APIName = api.APIName,
            SwitchingName = api.APIName,
            Status = TransactionStatus.Pending,
            RequestMode = request.RequestMode
        };
        _db.Transactions.Add(txn);

        // 6. Debit wallet (hold amount first)
        await _wallet.DebitAsync(userId, request.Amount, "RECHARGE", txnUid, $"Recharge {request.AccountNo}");
        txn.ClosingBalance = wallet.Balance - request.Amount;
        await _db.SaveChangesAsync();

        // 7. Call recharge API
        try
        {
            var apiResult = await _apiRouter.ExecuteRechargeAsync(api, txn);

            txn.Status = apiResult.Success ? TransactionStatus.Success : TransactionStatus.Failed;
            txn.LiveId = apiResult.LiveId;
            txn.APIRequestId = apiResult.APIRequestId;
            txn.ResponsePayload = apiResult.RawResponse;

            // Log API response
            _db.TransactionLogs.Add(new TransactionLog
            {
                TxnId = txn.TxnId,
                LogType = "RESPONSE",
                LogData = apiResult.RawResponse,
                APIId = api.APIId,
                StatusCode = txn.Status.ToString()
            });

            // If failed, refund wallet
            if (txn.Status == TransactionStatus.Failed)
            {
                await _wallet.CreditAsync(userId, request.Amount, "REFUND", txnUid, "Recharge failed - auto refund");
            }

            await _db.SaveChangesAsync();

            // 8. Send notification
            _ = Task.Run(() => _notification.SendTransactionNotificationAsync(userId, txn));

            return new ApiResponse<RechargeResponseDto>(true, txn.Status == TransactionStatus.Success
                ? "Recharge successful!" : "Recharge failed.",
                MapToResponseDto(txn));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Recharge API call failed for TxnId: {TxnId}", txn.TxnId);
            txn.Status = TransactionStatus.Pending; // Keep pending for manual check
            await _db.SaveChangesAsync();
            return new ApiResponse<RechargeResponseDto>(true, "Recharge submitted. Status pending.", MapToResponseDto(txn));
        }
    }

    public async Task<ApiResponse<RechargeStatusDto>> CheckStatusAsync(long txnId)
    {
        var txn = await _db.Transactions.FindAsync(txnId);
        if (txn == null) return new ApiResponse<RechargeStatusDto>(false, "Transaction not found.");

        // If still pending, check with API
        if (txn.Status == TransactionStatus.Pending && txn.APIId.HasValue)
        {
            var api = await _db.RechargeAPIs.FindAsync(txn.APIId);
            if (api != null)
            {
                var status = await _apiRouter.CheckStatusAsync(api, txn);
                if (status != null)
                {
                    txn.Status = status.Value;
                    txn.UpdatedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync();
                }
            }
        }

        return new ApiResponse<RechargeStatusDto>(true, "Status retrieved.", new RechargeStatusDto(
            txn.TxnId, txn.TransactionUID, txn.Status, txn.RefundStatus,
            txn.LiveId, txn.APIName, txn.CreatedAt));
    }

    public async Task<ApiResponse<bool>> RaiseDisputeAsync(long userId, long txnId, string reason)
    {
        var txn = await _db.Transactions.FirstOrDefaultAsync(t => t.TxnId == txnId && t.UserId == userId);
        if (txn == null) return new ApiResponse<bool>(false, "Transaction not found.");
        if (txn.Status == TransactionStatus.Success)
            return new ApiResponse<bool>(false, "Cannot dispute a successful transaction.");

        var existing = await _db.Disputes.AnyAsync(d => d.TxnId == txnId && d.Status == DisputeStatus.Open);
        if (existing) return new ApiResponse<bool>(false, "Dispute already raised.");

        _db.Disputes.Add(new Dispute
        {
            TxnId = txnId,
            UserId = userId,
            Reason = reason,
            Status = DisputeStatus.Open
        });
        txn.RefundStatus = RefundStatus.Disputed;
        await _db.SaveChangesAsync();

        return new ApiResponse<bool>(true, "Dispute raised successfully.", true);
    }

    public async Task<ApiResponse<PagedResult<TransactionReportDto>>> GetTransactionReportAsync(
        long userId, TransactionFilterRequest filter)
    {
        var query = _db.Transactions
            .Include(t => t.User)
            .Where(t => t.UserId == userId)
            .AsQueryable();

        if (filter.FromDate.HasValue) query = query.Where(t => t.CreatedAt >= filter.FromDate);
        if (filter.ToDate.HasValue) query = query.Where(t => t.CreatedAt <= filter.ToDate.Value.AddDays(1));
        if (!string.IsNullOrEmpty(filter.Status) && Enum.TryParse<TransactionStatus>(filter.Status, out var status))
            query = query.Where(t => t.Status == status);
        if (filter.OperatorId.HasValue) query = query.Where(t => t.OperatorId == filter.OperatorId);
        if (!string.IsNullOrEmpty(filter.AccountNo)) query = query.Where(t => t.AccountNo!.Contains(filter.AccountNo));
        if (!string.IsNullOrEmpty(filter.TransactionUID)) query = query.Where(t => t.TransactionUID == filter.TransactionUID);

        var total = await query.CountAsync();
        var items = await query.OrderByDescending(t => t.CreatedAt)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(t => new TransactionReportDto(
                t.TxnId, t.TransactionUID, t.User.FullName, t.AccountNo,
                null, t.CreatedAt, t.OpeningBalance, t.Amount, t.DebitAmount,
                t.CommissionAmount, t.ClosingBalance, t.APIName, t.Status,
                t.RefundStatus, t.LiveId, t.APIRequestId, t.RequestMode,
                t.SwitchingName, t.CircleName, t.ROfferAmount, t.APICommission))
            .ToListAsync();

        return new ApiResponse<PagedResult<TransactionReportDto>>(true, "OK",
            new PagedResult<TransactionReportDto>(items, total, filter.Page, filter.PageSize));
    }

    private static string GenerateTxnUID()
        => $"TXN{DateTime.UtcNow:yyyyMMddHHmmss}{Random.Shared.Next(1000, 9999)}";

    private static RechargeResponseDto MapToResponseDto(Transaction t) =>
        new(t.TxnId, t.TransactionUID, t.AccountNo ?? "", t.Amount,
            t.Status, t.APIName, t.LiveId, t.CommissionAmount, t.ClosingBalance, t.CreatedAt);
}
