using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RechargeAPI.Application.DTOs;
using RechargeAPI.Application.Services;
using RechargeAPI.Infrastructure.Persistence;

namespace RechargeAPI.API.Controllers;

[ApiController]
[Route("api/v1/recharge")]
[Authorize]
public class RechargeController : ControllerBase
{
    private readonly IRechargeService _recharge;
    private readonly AppDbContext _db;
    public RechargeController(IRechargeService recharge, AppDbContext db) { _recharge = recharge; _db = db; }

    private long UserId => long.Parse(User.FindFirst("userId")!.Value);

    /// <summary>Get list of operators by category</summary>
    [HttpGet("operators")]
    [AllowAnonymous]
    public async Task<IActionResult> GetOperators([FromQuery] string? categoryCode)
    {
        var query = _db.Operators.Include(o => o.Category).Where(o => o.IsActive);
        if (!string.IsNullOrEmpty(categoryCode))
            query = query.Where(o => o.Category.CategoryCode == categoryCode);

        var ops = await query.OrderBy(o => o.SortOrder)
            .Select(o => new OperatorDto(o.OperatorId, o.OperatorName, o.OperatorCode,
                o.LogoUrl, o.CategoryId, o.Category.CategoryName, o.IsActive))
            .ToListAsync();
        return Ok(new ApiResponse<IEnumerable<OperatorDto>>(true, "OK", ops));
    }

    /// <summary>Browse recharge plans</summary>
    [HttpGet("plans")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPlans([FromQuery] int operatorId, [FromQuery] int? circleId)
    {
        var plans = await _db.Plans
            .Where(p => p.OperatorId == operatorId && p.IsActive
                && (circleId == null || p.CircleId == null || p.CircleId == circleId))
            .OrderBy(p => p.Amount)
            .Select(p => new PlanDto(p.PlanId, p.OperatorId, p.CircleId,
                p.PlanName, p.Amount, p.Validity, p.Description, p.PlanType))
            .ToListAsync();
        return Ok(new ApiResponse<IEnumerable<PlanDto>>(true, "OK", plans));
    }

    /// <summary>Get all service categories</summary>
    [HttpGet("categories")]
    [AllowAnonymous]
    public async Task<IActionResult> GetCategories()
    {
        var cats = await _db.ServiceCategories.Where(c => c.IsActive).OrderBy(c => c.SortOrder)
            .Select(c => new ServiceCategoryDto(c.CategoryId, c.CategoryName, c.CategoryCode, c.IconUrl, c.SortOrder))
            .ToListAsync();
        return Ok(new ApiResponse<IEnumerable<ServiceCategoryDto>>(true, "OK", cats));
    }

    /// <summary>Get list of circles</summary>
    [HttpGet("circles")]
    [AllowAnonymous]
    public async Task<IActionResult> GetCircles()
    {
        var circles = await _db.Circles.Where(c => c.IsActive).OrderBy(c => c.CircleName).ToListAsync();
        return Ok(new ApiResponse<object>(true, "OK", circles));
    }

    /// <summary>Initiate a recharge or bill payment</summary>
    [HttpPost("initiate")]
    public async Task<IActionResult> InitiateRecharge([FromBody] InitiateRechargeRequest request)
        => Ok(await _recharge.InitiateRechargeAsync(UserId, request));

    /// <summary>Check status of a transaction</summary>
    [HttpGet("status/{txnId}")]
    public async Task<IActionResult> CheckStatus(long txnId)
        => Ok(await _recharge.CheckStatusAsync(txnId));

    /// <summary>Raise dispute for failed transaction</summary>
    [HttpPost("dispute/{txnId}")]
    public async Task<IActionResult> RaiseDispute(long txnId, [FromBody] string reason)
        => Ok(await _recharge.RaiseDisputeAsync(UserId, txnId, reason));

    /// <summary>Get user transaction history</summary>
    [HttpGet("history")]
    public async Task<IActionResult> GetHistory([FromQuery] TransactionFilterRequest filter)
        => Ok(await _recharge.GetTransactionReportAsync(UserId, filter));
}


[ApiController]
[Route("api/v1/wallet")]
[Authorize]
public class WalletController : ControllerBase
{
    private readonly IWalletService _wallet;
    public WalletController(IWalletService wallet) => _wallet = wallet;
    private long UserId => long.Parse(User.FindFirst("userId")!.Value);

    /// <summary>Get wallet balance</summary>
    [HttpGet("balance")]
    public async Task<IActionResult> Balance()
        => Ok(await _wallet.GetBalanceAsync(UserId));

    /// <summary>Get wallet transaction history</summary>
    [HttpGet("transactions")]
    public async Task<IActionResult> Transactions([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => Ok(await _wallet.GetTransactionsAsync(UserId, page, pageSize));

    /// <summary>Submit fund request (manual bank transfer)</summary>
    [HttpPost("fund-request")]
    public async Task<IActionResult> FundRequest([FromBody] CreateFundRequestDto dto)
        => Ok(await _wallet.CreateFundRequestAsync(UserId, dto));

    /// <summary>Get user's own fund requests</summary>
    [HttpGet("fund-requests")]
    public async Task<IActionResult> GetFundRequests([FromQuery] int page = 1)
        => Ok(await _wallet.GetFundRequestsAsync(UserId, null, page, 20));
}
