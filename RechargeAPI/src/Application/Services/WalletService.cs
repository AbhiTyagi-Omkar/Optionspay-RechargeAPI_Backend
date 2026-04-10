using Microsoft.EntityFrameworkCore;
using RechargeAPI.Application.DTOs;
using RechargeAPI.Domain.Entities;
using RechargeAPI.Domain.Enums;
using RechargeAPI.Infrastructure.Persistence;

namespace RechargeAPI.Application.Services;

public interface IWalletService
{
    Task<ApiResponse<WalletBalanceDto>> GetBalanceAsync(long userId);
    Task<decimal> CreditAsync(long userId, decimal amount, string refType, string refId, string remark);
    Task<decimal> DebitAsync(long userId, decimal amount, string refType, string refId, string remark);
    Task<ApiResponse<bool>> CreateFundRequestAsync(long userId, CreateFundRequestDto dto);
    Task<ApiResponse<bool>> ApproveFundRequestAsync(long adminId, ApproveFundRequest dto);
    Task<ApiResponse<PagedResult<WalletTxnDto>>> GetTransactionsAsync(long userId, int page, int pageSize);
    Task<ApiResponse<PagedResult<FundRequestDto>>> GetFundRequestsAsync(long? userId, FundRequestStatus? status, int page, int pageSize);
}

public class WalletService : IWalletService
{
    private readonly AppDbContext _db;

    public WalletService(AppDbContext db) => _db = db;

    public async Task<ApiResponse<WalletBalanceDto>> GetBalanceAsync(long userId)
    {
        var wallet = await _db.Wallets.FirstOrDefaultAsync(w => w.UserId == userId);
        if (wallet == null) return new ApiResponse<WalletBalanceDto>(false, "Wallet not found.");
        return new ApiResponse<WalletBalanceDto>(true, "OK",
            new WalletBalanceDto(userId, wallet.Balance, wallet.HoldAmount, wallet.Currency));
    }

    public async Task<decimal> CreditAsync(long userId, decimal amount, string refType, string refId, string remark)
    {
        var wallet = await _db.Wallets.FirstOrDefaultAsync(w => w.UserId == userId)
            ?? throw new Exception($"Wallet not found for user {userId}");

        var opening = wallet.Balance;
        wallet.Balance += amount;
        wallet.TotalAdded += amount;
        wallet.UpdatedAt = DateTime.UtcNow;

        _db.WalletTransactions.Add(new WalletTransaction
        {
            UserId = userId,
            TxnType = WalletTxnType.Credit,
            Amount = amount,
            OpeningBalance = opening,
            ClosingBalance = wallet.Balance,
            RefType = refType,
            RefId = refId,
            Remark = remark
        });

        await _db.SaveChangesAsync();
        return wallet.Balance;
    }

    public async Task<decimal> DebitAsync(long userId, decimal amount, string refType, string refId, string remark)
    {
        var wallet = await _db.Wallets.FirstOrDefaultAsync(w => w.UserId == userId)
            ?? throw new Exception($"Wallet not found for user {userId}");

        if (wallet.Balance < amount)
            throw new InvalidOperationException("Insufficient balance.");

        var opening = wallet.Balance;
        wallet.Balance -= amount;
        wallet.TotalDebited += amount;
        wallet.UpdatedAt = DateTime.UtcNow;

        _db.WalletTransactions.Add(new WalletTransaction
        {
            UserId = userId,
            TxnType = WalletTxnType.Debit,
            Amount = amount,
            OpeningBalance = opening,
            ClosingBalance = wallet.Balance,
            RefType = refType,
            RefId = refId,
            Remark = remark
        });

        await _db.SaveChangesAsync();
        return wallet.Balance;
    }

    public async Task<ApiResponse<bool>> CreateFundRequestAsync(long userId, CreateFundRequestDto dto)
    {
        if (dto.Amount <= 0) return new ApiResponse<bool>(false, "Invalid amount.");

        _db.FundRequests.Add(new FundRequest
        {
            UserId = userId,
            Outlet = dto.Outlet,
            BankAccHolder = dto.BankAccHolder,
            TransferMode = dto.TransferMode,
            TransactionId = dto.TransactionId,
            UPIId = dto.UPIId,
            MobileNo = dto.MobileNo,
            CardNumber = dto.CardNumber,
            Amount = dto.Amount,
            Status = FundRequestStatus.Pending
        });
        await _db.SaveChangesAsync();
        return new ApiResponse<bool>(true, "Fund request submitted.", true);
    }

    public async Task<ApiResponse<bool>> ApproveFundRequestAsync(long adminId, ApproveFundRequest dto)
    {
        var req = await _db.FundRequests.FindAsync(dto.FundReqId);
        if (req == null) return new ApiResponse<bool>(false, "Fund request not found.");
        if (req.Status != FundRequestStatus.Pending)
            return new ApiResponse<bool>(false, "Request already processed.");

        req.Status = dto.Status;
        req.Remark = dto.Remark;
        req.ApproveDate = DateTime.UtcNow;
        req.ApprovedBy = adminId;

        if (dto.Status == FundRequestStatus.Approved)
        {
            await CreditAsync(req.UserId, req.Amount, "FUND_ADD",
                req.FundReqId.ToString(), $"Fund added - {req.TransferMode}");
        }

        await _db.SaveChangesAsync();
        return new ApiResponse<bool>(true, $"Fund request {dto.Status}.", true);
    }

    public async Task<ApiResponse<PagedResult<WalletTxnDto>>> GetTransactionsAsync(
        long userId, int page, int pageSize)
    {
        var query = _db.WalletTransactions.Where(w => w.UserId == userId);
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(w => w.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(w => new WalletTxnDto(w.WTxnId, w.TxnType, w.Amount,
                w.OpeningBalance, w.ClosingBalance, w.RefType, w.RefId, w.Remark, w.CreatedAt))
            .ToListAsync();

        return new ApiResponse<PagedResult<WalletTxnDto>>(true, "OK",
            new PagedResult<WalletTxnDto>(items, total, page, pageSize));
    }

    public async Task<ApiResponse<PagedResult<FundRequestDto>>> GetFundRequestsAsync(
        long? userId, FundRequestStatus? status, int page, int pageSize)
    {
        var query = _db.FundRequests.AsQueryable();
        if (userId.HasValue) query = query.Where(f => f.UserId == userId);
        if (status.HasValue) query = query.Where(f => f.Status == status);

        var total = await query.CountAsync();
        var items = await query.OrderByDescending(f => f.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(f => new FundRequestDto(f.FundReqId, f.Outlet, f.BankAccHolder,
                f.TransferMode, f.TransactionId, f.UPIId, f.MobileNo,
                f.Amount, f.Status, f.Remark, f.CreatedAt))
            .ToListAsync();

        return new ApiResponse<PagedResult<FundRequestDto>>(true, "OK",
            new PagedResult<FundRequestDto>(items, total, page, pageSize));
    }
}
