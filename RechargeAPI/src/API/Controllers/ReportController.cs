using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RechargeAPI.Application.DTOs;
using RechargeAPI.Domain.Enums;
using RechargeAPI.Infrastructure.Persistence;
using System.Text;

namespace RechargeAPI.API.Controllers;

[ApiController]
[Route("api/v1/admin/reports")]
[Authorize(Roles = "SuperAdmin,Admin")]
public class ReportController : ControllerBase
{
    private readonly AppDbContext _db;
    public ReportController(AppDbContext db) => _db = db;

    /// <summary>Full recharge report with all columns</summary>
    [HttpGet("recharge")]
    public async Task<IActionResult> RechargeReport([FromQuery] TransactionFilterRequest filter)
    {
        var query = _db.Transactions
            .Include(t => t.User)
            .Include(t => t.Operator)
            .AsQueryable();

        query = ApplyFilters(query, filter);

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(t => t.CreatedAt)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(t => new TransactionReportDto(
                t.TxnId,
                t.TransactionUID,
                t.User.FullName,
                t.AccountNo,
                t.Operator != null ? t.Operator.OperatorName : "N/A",
                t.CreatedAt,
                t.OpeningBalance,
                t.Amount,
                t.DebitAmount,
                t.CommissionAmount,
                t.ClosingBalance,
                t.APIName,
                t.Status,
                t.RefundStatus,
                t.LiveId,
                t.APIRequestId,
                t.RequestMode,
                t.SwitchingName,
                t.CircleName,
                t.ROfferAmount,
                t.APICommission))
            .ToListAsync();

        return Ok(new ApiResponse<PagedResult<TransactionReportDto>>(true, "OK",
            new PagedResult<TransactionReportDto>(items, total, filter.Page, filter.PageSize)));
    }

    /// <summary>Export recharge report as CSV</summary>
    [HttpGet("recharge/export-csv")]
    public async Task<IActionResult> ExportRechargeCSV([FromQuery] TransactionFilterRequest filter)
    {
        filter = filter with { Page = 1, PageSize = 100000 }; // all rows

        var query = _db.Transactions
            .Include(t => t.User)
            .Include(t => t.Operator)
            .AsQueryable();
        query = ApplyFilters(query, filter);

        var items = await query.OrderByDescending(t => t.CreatedAt)
            .Select(t => new
            {
                t.TxnId, t.TransactionUID,
                Outlet = t.User.FullName,
                t.AccountNo,
                Operator = t.Operator != null ? t.Operator.OperatorName : "",
                t.CreatedAt,
                t.OpeningBalance, t.Amount, t.DebitAmount,
                t.CommissionAmount, t.ClosingBalance,
                t.APIName, Status = t.Status.ToString(),
                RefundStatus = t.RefundStatus.HasValue ? t.RefundStatus.ToString() : "",
                t.LiveId, t.APIRequestId,
                RequestMode = t.RequestMode.ToString(),
                t.SwitchingName, t.CircleName, t.ROfferAmount, t.APICommission
            }).ToListAsync();

        var csv = new StringBuilder();
        csv.AppendLine("TxnId,TransactionUID,Outlet,AccountNo,Operator,DateTime,OpeningBalance," +
            "RechargeAmount,DebitAmount,Commission,ClosingBalance,APIName,Status,RefundStatus," +
            "LiveID,APIRequestID,RequestMode,SwitchingName,CircleName,ROfferAmount,APICommission");

        foreach (var r in items)
        {
            csv.AppendLine($"{r.TxnId},{r.TransactionUID},{Escape(r.Outlet)},{r.AccountNo}," +
                $"{Escape(r.Operator ?? "")},{r.CreatedAt:yyyy-MM-dd HH:mm:ss}," +
                $"{r.OpeningBalance},{r.Amount},{r.DebitAmount},{r.CommissionAmount}," +
                $"{r.ClosingBalance},{r.APIName},{r.Status},{r.RefundStatus}," +
                $"{r.LiveId},{r.APIRequestId},{r.RequestMode}," +
                $"{r.SwitchingName},{r.CircleName},{r.ROfferAmount},{r.APICommission}");
        }

        var bytes = Encoding.UTF8.GetBytes(csv.ToString());
        return File(bytes, "text/csv", $"recharge_report_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
    }

    /// <summary>Daily summary report</summary>
    [HttpGet("daily-summary")]
    public async Task<IActionResult> DailySummary([FromQuery] DateTime? date)
    {
        var targetDate = (date ?? DateTime.UtcNow).Date;
        var txns = await _db.Transactions
            .Where(t => t.CreatedAt.Date == targetDate)
            .ToListAsync();

        var summary = new
        {
            Date = targetDate.ToString("dd-MMM-yyyy"),
            TotalTransactions = txns.Count,
            Success = txns.Count(t => t.Status == TransactionStatus.Success),
            Pending = txns.Count(t => t.Status == TransactionStatus.Pending),
            Failed = txns.Count(t => t.Status == TransactionStatus.Failed),
            TotalAmount = txns.Where(t => t.Status == TransactionStatus.Success).Sum(t => t.Amount),
            TotalCommission = txns.Where(t => t.Status == TransactionStatus.Success).Sum(t => t.CommissionAmount ?? 0),
        };

        return Ok(new ApiResponse<object>(true, "OK", summary));
    }

    /// <summary>Monthly summary</summary>
    [HttpGet("monthly-summary")]
    public async Task<IActionResult> MonthlySummary([FromQuery] int? year, [FromQuery] int? month)
    {
        var y = year ?? DateTime.UtcNow.Year;
        var m = month ?? DateTime.UtcNow.Month;

        var data = await _db.Transactions
            .Where(t => t.CreatedAt.Year == y && t.CreatedAt.Month == m)
            .GroupBy(t => t.CreatedAt.Date)
            .Select(g => new
            {
                Date = g.Key.ToString("dd-MMM"),
                Total = g.Count(),
                Success = g.Count(t => t.Status == TransactionStatus.Success),
                Failed = g.Count(t => t.Status == TransactionStatus.Failed),
                Revenue = g.Where(t => t.Status == TransactionStatus.Success).Sum(t => t.Amount),
                Commission = g.Where(t => t.Status == TransactionStatus.Success).Sum(t => t.CommissionAmount ?? 0)
            })
            .OrderBy(d => d.Date)
            .ToListAsync();

        return Ok(new ApiResponse<object>(true, "OK", data));
    }

    /// <summary>Fund request report</summary>
    [HttpGet("fund-orders")]
    public async Task<IActionResult> FundOrderReport(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.FundRequests.Include(f => f.User).AsQueryable();
        if (from.HasValue) query = query.Where(f => f.CreatedAt >= from);
        if (to.HasValue) query = query.Where(f => f.CreatedAt <= to.Value.AddDays(1));
        if (!string.IsNullOrEmpty(status) && Enum.TryParse<FundRequestStatus>(status, out var s))
            query = query.Where(f => f.Status == s);

        var total = await query.CountAsync();
        var items = await query.OrderByDescending(f => f.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(f => new
            {
                f.FundReqId,
                Outlet = f.User.FullName,
                f.BankAccHolder,
                TransferMode = f.TransferMode.ToString(),
                f.TransactionId,
                f.UPIId,
                f.MobileNo,
                f.CardNumber,
                RequestDate = f.CreatedAt,
                f.Amount,
                Status = f.Status.ToString(),
                f.Remark,
                f.ApproveDate,
                ApprovedBy = f.ApprovedBy
            })
            .ToListAsync();

        return Ok(new ApiResponse<object>(true, "OK",
            new { Items = items, TotalCount = total, Page = page, PageSize = pageSize }));
    }

    /// <summary>Export fund order report as CSV</summary>
    [HttpGet("fund-orders/export-csv")]
    public async Task<IActionResult> ExportFundOrderCSV([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var query = _db.FundRequests.Include(f => f.User).AsQueryable();
        if (from.HasValue) query = query.Where(f => f.CreatedAt >= from);
        if (to.HasValue) query = query.Where(f => f.CreatedAt <= to.Value.AddDays(1));

        var items = await query.OrderByDescending(f => f.CreatedAt).ToListAsync();
        var csv = new StringBuilder();
        csv.AppendLine("FundReqId,Outlet,BankAccountHolder,TransferMode,TransactionId,UPIId,MobileNo,CardNumber,RequestDate,Amount,Status,Remark,ApproveDate,ApprovedBy");

        foreach (var f in items)
            csv.AppendLine($"{f.FundReqId},{Escape(f.User?.FullName ?? "")}," +
                $"{Escape(f.BankAccHolder ?? "")},{f.TransferMode},{f.TransactionId}," +
                $"{f.UPIId},{f.MobileNo},{f.CardNumber}," +
                $"{f.CreatedAt:yyyy-MM-dd HH:mm:ss},{f.Amount},{f.Status}," +
                $"{Escape(f.Remark ?? "")},{f.ApproveDate?.ToString("yyyy-MM-dd HH:mm:ss")},{f.ApprovedBy}");

        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv",
            $"fund_orders_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
    }

    /// <summary>Wallet balance report - top users by balance</summary>
    [HttpGet("wallet-balances")]
    public async Task<IActionResult> WalletBalances([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var total = await _db.Wallets.CountAsync();
        var items = await _db.Wallets
            .Include(w => w.User)
            .OrderByDescending(w => w.Balance)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(w => new
            {
                w.User.UserCode,
                w.User.FullName,
                w.User.MobileNo,
                w.Balance,
                w.HoldAmount,
                w.TotalAdded,
                w.TotalDebited,
                w.UpdatedAt
            }).ToListAsync();

        return Ok(new ApiResponse<object>(true, "OK",
            new { Items = items, TotalCount = total, Page = page, PageSize = pageSize }));
    }

    /// <summary>API performance report</summary>
    [HttpGet("api-performance")]
    public async Task<IActionResult> APIPerformance([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var query = _db.Transactions.AsQueryable();
        if (from.HasValue) query = query.Where(t => t.CreatedAt >= from);
        if (to.HasValue) query = query.Where(t => t.CreatedAt <= to.Value.AddDays(1));

        var data = await query
            .Where(t => t.APIName != null)
            .GroupBy(t => t.APIName)
            .Select(g => new
            {
                APIName = g.Key,
                Total = g.Count(),
                Success = g.Count(t => t.Status == TransactionStatus.Success),
                Failed = g.Count(t => t.Status == TransactionStatus.Failed),
                Pending = g.Count(t => t.Status == TransactionStatus.Pending),
                SuccessRate = g.Count() > 0
                    ? Math.Round((double)g.Count(t => t.Status == TransactionStatus.Success) / g.Count() * 100, 2)
                    : 0,
                TotalAmount = g.Where(t => t.Status == TransactionStatus.Success).Sum(t => t.Amount)
            })
            .OrderByDescending(a => a.Total)
            .ToListAsync();

        return Ok(new ApiResponse<object>(true, "OK", data));
    }

    // ── HELPERS ──────────────────────────────────────────────────
    private static IQueryable<Domain.Entities.Transaction> ApplyFilters(
        IQueryable<Domain.Entities.Transaction> query, TransactionFilterRequest filter)
    {
        if (filter.FromDate.HasValue) query = query.Where(t => t.CreatedAt >= filter.FromDate);
        if (filter.ToDate.HasValue) query = query.Where(t => t.CreatedAt <= filter.ToDate.Value.AddDays(1));
        if (!string.IsNullOrEmpty(filter.Status) && Enum.TryParse<TransactionStatus>(filter.Status, out var s))
            query = query.Where(t => t.Status == s);
        if (filter.OperatorId.HasValue) query = query.Where(t => t.OperatorId == filter.OperatorId);
        if (!string.IsNullOrEmpty(filter.AccountNo)) query = query.Where(t => t.AccountNo!.Contains(filter.AccountNo));
        if (!string.IsNullOrEmpty(filter.TransactionUID)) query = query.Where(t => t.TransactionUID == filter.TransactionUID);
        return query;
    }

    private static string Escape(string val) =>
        val.Contains(',') || val.Contains('"') ? $"\"{val.Replace("\"", "\"\"")}\"" : val;
}
