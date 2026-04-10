using Microsoft.EntityFrameworkCore;
using RechargeAPI.Application.DTOs;
using RechargeAPI.Domain.Enums;
using RechargeAPI.Infrastructure.Persistence;

namespace RechargeAPI.Application.Services;

public interface IDashboardService
{
    Task<ApiResponse<DashboardStatsDto>> GetStatsAsync();
    Task<ApiResponse<IEnumerable<RevenueChartDto>>> GetRevenueChartAsync(int days);
}

public class DashboardService : IDashboardService
{
    private readonly AppDbContext _db;
    public DashboardService(AppDbContext db) => _db = db;

    public async Task<ApiResponse<DashboardStatsDto>> GetStatsAsync()
    {
        var today = DateTime.UtcNow.Date;
        var monthStart = new DateTime(today.Year, today.Month, 1);

        var totalUsers = await _db.Users.CountAsync();
        var todayUsers = await _db.Users.CountAsync(u => u.CreatedAt.Date == today);

        var todayTxns = await _db.Transactions.Where(t => t.CreatedAt.Date == today).ToListAsync();
        var todayRevenue = todayTxns.Where(t => t.Status == TransactionStatus.Success).Sum(t => t.Amount);
        var todayCount = todayTxns.Count;

        var monthRevenue = await _db.Transactions
            .Where(t => t.CreatedAt >= monthStart && t.Status == TransactionStatus.Success)
            .SumAsync(t => t.Amount);

        var pending = await _db.Transactions.CountAsync(t => t.Status == TransactionStatus.Pending);
        var failed = await _db.Transactions.CountAsync(t => t.Status == TransactionStatus.Failed);

        var totalWalletBalance = await _db.Wallets.SumAsync(w => w.Balance);
        var activeAPIs = await _db.RechargeAPIs.CountAsync(a => a.IsActive && a.InSwitch);

        return new ApiResponse<DashboardStatsDto>(true, "OK", new DashboardStatsDto(
            totalUsers, todayUsers, todayRevenue, monthRevenue,
            todayCount, pending, failed, totalWalletBalance, activeAPIs));
    }

    public async Task<ApiResponse<IEnumerable<RevenueChartDto>>> GetRevenueChartAsync(int days)
    {
        var from = DateTime.UtcNow.Date.AddDays(-days);
        var data = await _db.Transactions
            .Where(t => t.CreatedAt.Date >= from && t.Status == TransactionStatus.Success)
            .GroupBy(t => t.CreatedAt.Date)
            .Select(g => new RevenueChartDto(
                g.Key.ToString("dd MMM"), g.Sum(t => t.Amount), g.Count()))
            .OrderBy(r => r.Label)
            .ToListAsync();

        return new ApiResponse<IEnumerable<RevenueChartDto>>(true, "OK", data);
    }
}
