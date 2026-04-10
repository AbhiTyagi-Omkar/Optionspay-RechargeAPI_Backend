using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RechargeAPI.Application.DTOs;
using RechargeAPI.Application.Services;
using RechargeAPI.Domain.Entities;
using RechargeAPI.Domain.Enums;
using RechargeAPI.Infrastructure.Persistence;

namespace RechargeAPI.API.Controllers;

[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "SuperAdmin,Admin")]
public class AdminController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWalletService _wallet;
    private readonly IDashboardService _dashboard;

    public AdminController(AppDbContext db, IWalletService wallet, IDashboardService dashboard)
    { _db = db; _wallet = wallet; _dashboard = dashboard; }

    // ── DASHBOARD ────────────────────────────────────────────────
    [HttpGet("dashboard/stats")]
    public async Task<IActionResult> GetStats() => Ok(await _dashboard.GetStatsAsync());

    [HttpGet("dashboard/revenue-chart")]
    public async Task<IActionResult> GetRevenueChart([FromQuery] int days = 30)
        => Ok(await _dashboard.GetRevenueChartAsync(days));

    // ── USERS ────────────────────────────────────────────────────
    [HttpGet("users")]
    public async Task<IActionResult> GetUsers([FromQuery] string? search, [FromQuery] bool? isBlocked,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.Users.Include(u => u.Wallet).AsQueryable();
        if (!string.IsNullOrEmpty(search))
            query = query.Where(u => u.FullName.Contains(search) || u.MobileNo.Contains(search)
                || (u.Email != null && u.Email.Contains(search)));
        if (isBlocked.HasValue) query = query.Where(u => u.IsBlocked == isBlocked);

        var total = await query.CountAsync();
        var items = await query.OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(u => new UserListDto(u.UserId, u.UserCode, u.FullName, u.MobileNo, u.Email,
                u.UserType, u.IsActive, u.IsBlocked, u.CreatedAt,
                u.Wallet != null ? u.Wallet.Balance : 0))
            .ToListAsync();

        return Ok(new ApiResponse<PagedResult<UserListDto>>(true, "OK",
            new PagedResult<UserListDto>(items, total, page, pageSize)));
    }

    [HttpPost("users/block")]
    public async Task<IActionResult> BlockUser([FromBody] BlockUserRequest req)
    {
        var user = await _db.Users.FindAsync(req.UserId);
        if (user == null) return NotFound(new ApiResponse<bool>(false, "User not found."));
        user.IsBlocked = req.Block;
        user.BlockReason = req.Reason;
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, req.Block ? "User blocked." : "User unblocked.", true));
    }

    [HttpDelete("users/{userId}")]
    public async Task<IActionResult> DeleteUser(long userId)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user == null) return NotFound(new ApiResponse<bool>(false, "User not found."));
        user.IsActive = false;
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "User deactivated.", true));
    }

    // ── FUND REQUESTS ────────────────────────────────────────────
    [HttpGet("fund-requests")]
    public async Task<IActionResult> GetFundRequests([FromQuery] FundRequestStatus? status,
        [FromQuery] int page = 1)
        => Ok(await _wallet.GetFundRequestsAsync(null, status, page, 20));

    [HttpPost("fund-requests/approve")]
    public async Task<IActionResult> ApproveFundRequest([FromBody] ApproveFundRequest req)
    {
        var adminId = long.Parse(User.FindFirst("userId")!.Value);
        return Ok(await _wallet.ApproveFundRequestAsync(adminId, req));
    }

    // ── RECHARGE APIs ────────────────────────────────────────────
    [HttpGet("apis")]
    public async Task<IActionResult> GetAPIs()
    {
        var apis = await _db.RechargeAPIs.OrderBy(a => a.Priority).ToListAsync();
        var result = apis.Select(a => new RechargeAPIDto(a.APIId, a.APIName, a.APICode,
            a.InSwitch, a.APIUrl, a.StatusCheckURL, a.BalanceURL,
            a.DisputeURL, a.RouteType, a.IsActive, a.Priority));
        return Ok(new ApiResponse<IEnumerable<RechargeAPIDto>>(true, "OK", result));
    }

    [HttpPost("apis")]
    public async Task<IActionResult> CreateAPI([FromBody] CreateRechargeAPIDto dto)
    {
        var api = new RechargeApiConfig
        {
            APIName = dto.APIName, APICode = dto.APICode,
            APIUrl = dto.APIUrl, StatusCheckURL = dto.StatusCheckURL,
            BalanceURL = dto.BalanceURL, DisputeURL = dto.DisputeURL,
            RouteType = dto.RouteType, APIKey = dto.APIKey,
            APISecret = dto.APISecret, Priority = dto.Priority
        };
        _db.RechargeAPIs.Add(api);
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<int>(true, "API created.", api.APIId));
    }

    [HttpPut("apis/{id}")]
    public async Task<IActionResult> UpdateAPI(int id, [FromBody] CreateRechargeAPIDto dto)
    {
        var api = await _db.RechargeAPIs.FindAsync(id);
        if (api == null) return NotFound();
        api.APIName = dto.APIName; api.APIUrl = dto.APIUrl;
        api.StatusCheckURL = dto.StatusCheckURL; api.BalanceURL = dto.BalanceURL;
        api.DisputeURL = dto.DisputeURL; api.RouteType = dto.RouteType;
        api.Priority = dto.Priority; api.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "API updated.", true));
    }

    [HttpPut("apis/{id}/switch")]
    public async Task<IActionResult> ToggleAPISwitch(int id, [FromQuery] bool inSwitch)
    {
        var api = await _db.RechargeAPIs.FindAsync(id);
        if (api == null) return NotFound();
        api.InSwitch = inSwitch;
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Switch updated.", true));
    }

    // API Commission
    [HttpGet("apis/{id}/commission")]
    public async Task<IActionResult> GetAPICommissions(int id)
    {
        var comms = await _db.APICommissions.Where(c => c.APIId == id && c.IsActive).ToListAsync();
        return Ok(new ApiResponse<object>(true, "OK", comms));
    }

    [HttpPost("apis/commission")]
    public async Task<IActionResult> SetAPICommission([FromBody] SetAPICommissionDto dto)
    {
        var existing = await _db.APICommissions
            .FirstOrDefaultAsync(c => c.APIId == dto.APIId && c.OperatorId == dto.OperatorId && c.CircleId == dto.CircleId);

        if (existing != null)
        {
            existing.CommType = dto.CommType; existing.CommValue = dto.CommValue;
            existing.MinAmount = dto.MinAmount; existing.MaxAmount = dto.MaxAmount;
        }
        else
        {
            _db.APICommissions.Add(new APICommission
            {
                APIId = dto.APIId, OperatorId = dto.OperatorId, CircleId = dto.CircleId,
                CommType = dto.CommType, CommValue = dto.CommValue,
                MinAmount = dto.MinAmount, MaxAmount = dto.MaxAmount
            });
        }
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Commission saved.", true));
    }

    // API Circle Switch
    [HttpGet("apis/circle-switches")]
    public async Task<IActionResult> GetCircleSwitches()
    {
        var switches = await _db.APICircleSwitches.Include(s => s.Circle).ToListAsync();
        return Ok(new ApiResponse<object>(true, "OK", switches));
    }

    [HttpPost("apis/circle-switch")]
    public async Task<IActionResult> SetCircleSwitch([FromBody] APICircleSwitch model)
    {
        var existing = await _db.APICircleSwitches
            .FirstOrDefaultAsync(s => s.APIId == model.APIId && s.CircleId == model.CircleId);
        if (existing != null)
        {
            existing.BackupAPIId = model.BackupAPIId;
            existing.IsBlocked = model.IsBlocked;
            existing.SwitchMode = model.SwitchMode;
        }
        else _db.APICircleSwitches.Add(model);
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Circle switch saved.", true));
    }

    // User API Switch
    [HttpGet("apis/user-switches")]
    public async Task<IActionResult> GetUserAPISwitches([FromQuery] long? userId)
    {
        var query = _db.UserAPISwitches.AsQueryable();
        if (userId.HasValue) query = query.Where(u => u.UserId == userId);
        return Ok(new ApiResponse<object>(true, "OK", await query.ToListAsync()));
    }

    [HttpPost("apis/user-switch")]
    public async Task<IActionResult> SetUserAPISwitch([FromBody] UserAPISwitch model)
    {
        var existing = await _db.UserAPISwitches
            .FirstOrDefaultAsync(u => u.UserId == model.UserId && u.OperatorId == model.OperatorId);
        if (existing != null) { existing.APIId = model.APIId; existing.BackupAPIId = model.BackupAPIId; }
        else _db.UserAPISwitches.Add(model);
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "User API switch saved.", true));
    }

    // ── OPERATORS ────────────────────────────────────────────────
    [HttpPost("operators")]
    public async Task<IActionResult> CreateOperator([FromBody] CreateOperatorDto dto)
    {
        var op = new Operator
        {
            CategoryId = dto.CategoryId, OperatorName = dto.OperatorName,
            OperatorCode = dto.OperatorCode, LogoUrl = dto.LogoUrl
        };
        _db.Operators.Add(op);
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<int>(true, "Operator created.", op.OperatorId));
    }

    [HttpPut("operators/{id}")]
    public async Task<IActionResult> UpdateOperator(int id, [FromBody] CreateOperatorDto dto)
    {
        var op = await _db.Operators.FindAsync(id);
        if (op == null) return NotFound();
        op.OperatorName = dto.OperatorName; op.LogoUrl = dto.LogoUrl;
        op.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Operator updated.", true));
    }

    // ── PLANS ────────────────────────────────────────────────────
    [HttpPost("plans")]
    public async Task<IActionResult> CreatePlan([FromBody] CreatePlanDto dto)
    {
        _db.Plans.Add(new Plan
        {
            OperatorId = dto.OperatorId, CircleId = dto.CircleId, PlanName = dto.PlanName,
            Amount = dto.Amount, Validity = dto.Validity, Description = dto.Description,
            PlanType = dto.PlanType
        });
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Plan created.", true));
    }

    [HttpDelete("plans/{id}")]
    public async Task<IActionResult> DeletePlan(long id)
    {
        var plan = await _db.Plans.FindAsync(id);
        if (plan == null) return NotFound();
        plan.IsActive = false;
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Plan deleted.", true));
    }

    // ── TRANSACTIONS ─────────────────────────────────────────────
    [HttpGet("transactions")]
    public async Task<IActionResult> GetAllTransactions([FromQuery] TransactionFilterRequest filter)
    {
        var query = _db.Transactions.Include(t => t.User).Include(t => t.Operator).AsQueryable();
        if (filter.FromDate.HasValue) query = query.Where(t => t.CreatedAt >= filter.FromDate);
        if (filter.ToDate.HasValue) query = query.Where(t => t.CreatedAt <= filter.ToDate.Value.AddDays(1));
        if (!string.IsNullOrEmpty(filter.Status) && Enum.TryParse<TransactionStatus>(filter.Status, out var s))
            query = query.Where(t => t.Status == s);
        if (filter.OperatorId.HasValue) query = query.Where(t => t.OperatorId == filter.OperatorId);
        if (!string.IsNullOrEmpty(filter.AccountNo)) query = query.Where(t => t.AccountNo!.Contains(filter.AccountNo));

        var total = await query.CountAsync();
        var items = await query.OrderByDescending(t => t.CreatedAt)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(t => new TransactionReportDto(
                t.TxnId, t.TransactionUID, t.User.FullName, t.AccountNo,
                t.Operator != null ? t.Operator.OperatorName : null,
                t.CreatedAt, t.OpeningBalance, t.Amount, t.DebitAmount,
                t.CommissionAmount, t.ClosingBalance, t.APIName, t.Status,
                t.RefundStatus, t.LiveId, t.APIRequestId, t.RequestMode,
                t.SwitchingName, t.CircleName, t.ROfferAmount, t.APICommission))
            .ToListAsync();

        return Ok(new ApiResponse<PagedResult<TransactionReportDto>>(true, "OK",
            new PagedResult<TransactionReportDto>(items, total, filter.Page, filter.PageSize)));
    }

    [HttpGet("transactions/{txnId}/logs")]
    public async Task<IActionResult> GetAPILogs(long txnId)
    {
        var logs = await _db.TransactionLogs.Where(l => l.TxnId == txnId)
            .OrderBy(l => l.CreatedAt).ToListAsync();
        return Ok(new ApiResponse<object>(true, "OK", logs));
    }

    // ── DISPUTES ─────────────────────────────────────────────────
    [HttpGet("disputes")]
    public async Task<IActionResult> GetDisputes([FromQuery] DisputeStatus? status)
    {
        var query = _db.Disputes.Include(d => d.Transaction).AsQueryable();
        if (status.HasValue) query = query.Where(d => d.Status == status);
        return Ok(new ApiResponse<object>(true, "OK", await query.OrderByDescending(d => d.CreatedAt).ToListAsync()));
    }

    [HttpPost("disputes/{id}/resolve")]
    public async Task<IActionResult> ResolveDispute(long id, [FromBody] string resolution)
    {
        var dispute = await _db.Disputes.Include(d => d.Transaction).FirstOrDefaultAsync(d => d.DisputeId == id);
        if (dispute == null) return NotFound();
        dispute.Status = DisputeStatus.Resolved;
        dispute.Resolution = resolution;
        dispute.ResolvedAt = DateTime.UtcNow;
        dispute.Transaction.RefundStatus = RefundStatus.Approved;
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Dispute resolved.", true));
    }

    // ── NOTIFICATION APIS ────────────────────────────────────────
    [HttpGet("sms-apis")] public async Task<IActionResult> GetSMSAPIs()
        => Ok(new ApiResponse<object>(true, "OK", await _db.SMSAPIs.ToListAsync()));

    [HttpPost("sms-apis")] public async Task<IActionResult> CreateSMSAPI([FromBody] CreateSMSAPIDto dto)
    {
        _db.SMSAPIs.Add(new SMSAPI { APIName = dto.APIName, ProviderCode = dto.ProviderCode,
            APIURL = dto.APIURL, APIKey = dto.APIKey, SenderId = dto.SenderId });
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "SMS API created.", true));
    }

    [HttpPut("sms-apis/{id}")] public async Task<IActionResult> UpdateSMSAPI(int id, [FromBody] CreateSMSAPIDto dto)
    {
        var api = await _db.SMSAPIs.FindAsync(id);
        if (api == null) return NotFound();
        api.APIName = dto.APIName; api.APIURL = dto.APIURL; api.SenderId = dto.SenderId;
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Updated.", true));
    }

    [HttpDelete("sms-apis/{id}")] public async Task<IActionResult> DeleteSMSAPI(int id)
    {
        var api = await _db.SMSAPIs.FindAsync(id);
        if (api == null) return NotFound();
        api.IsActive = false; await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Deleted.", true));
    }

    // WhatsApp APIs
    [HttpGet("whatsapp-apis")] public async Task<IActionResult> GetWhatsAppAPIs()
        => Ok(new ApiResponse<object>(true, "OK", await _db.WhatsAppAPIs.ToListAsync()));

    [HttpPost("whatsapp-apis")] public async Task<IActionResult> CreateWhatsAppAPI([FromBody] CreateWhatsAppAPIDto dto)
    {
        _db.WhatsAppAPIs.Add(new WhatsAppAPI { APIName = dto.APIName, APIURL = dto.APIURL,
            AccessToken = dto.AccessToken, PhoneNumberId = dto.PhoneNumberId });
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "WhatsApp API created.", true));
    }

    [HttpDelete("whatsapp-apis/{id}")] public async Task<IActionResult> DeleteWhatsAppAPI(int id)
    {
        var api = await _db.WhatsAppAPIs.FindAsync(id);
        if (api != null) { api.IsActive = false; await _db.SaveChangesAsync(); }
        return Ok(new ApiResponse<bool>(true, "Deleted.", true));
    }

    // Email APIs
    [HttpGet("email-apis")] public async Task<IActionResult> GetEmailAPIs()
        => Ok(new ApiResponse<object>(true, "OK", await _db.EmailAPIs.ToListAsync()));

    [HttpPost("email-apis")] public async Task<IActionResult> CreateEmailAPI([FromBody] CreateEmailAPIDto dto)
    {
        _db.EmailAPIs.Add(new EmailAPI { APIName = dto.APIName, SMTPHost = dto.SMTPHost,
            SMTPPort = dto.SMTPPort, Username = dto.Username, Password = dto.Password,
            FromEmail = dto.FromEmail, IsSSL = dto.IsSSL });
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Email API created.", true));
    }

    [HttpDelete("email-apis/{id}")] public async Task<IActionResult> DeleteEmailAPI(int id)
    {
        var api = await _db.EmailAPIs.FindAsync(id);
        if (api != null) { api.IsActive = false; await _db.SaveChangesAsync(); }
        return Ok(new ApiResponse<bool>(true, "Deleted.", true));
    }

    // ── COMMISSION SLABS ─────────────────────────────────────────
    [HttpGet("commissions")] public async Task<IActionResult> GetCommissions()
        => Ok(new ApiResponse<object>(true, "OK", await _db.CommissionSlabs.Where(c => c.IsActive).ToListAsync()));

    [HttpPost("commissions")] public async Task<IActionResult> CreateCommission([FromBody] CommissionSlab slab)
    {
        _db.CommissionSlabs.Add(slab);
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Commission slab created.", true));
    }

    [HttpDelete("commissions/{id}")] public async Task<IActionResult> DeleteCommission(long id)
    {
        var slab = await _db.CommissionSlabs.FindAsync(id);
        if (slab != null) { slab.IsActive = false; await _db.SaveChangesAsync(); }
        return Ok(new ApiResponse<bool>(true, "Deleted.", true));
    }

    // ── BANNERS / CONTENT ────────────────────────────────────────
    [HttpGet("banners")] public async Task<IActionResult> GetBanners()
        => Ok(new ApiResponse<object>(true, "OK", await _db.Banners.OrderBy(b => b.SortOrder).ToListAsync()));

    [HttpPost("banners")] public async Task<IActionResult> CreateBanner([FromBody] Banner banner)
    {
        _db.Banners.Add(banner); await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Banner created.", true));
    }

    [HttpDelete("banners/{id}")] public async Task<IActionResult> DeleteBanner(int id)
    {
        var b = await _db.Banners.FindAsync(id);
        if (b != null) { b.IsActive = false; await _db.SaveChangesAsync(); }
        return Ok(new ApiResponse<bool>(true, "Deleted.", true));
    }

    // ── PAYMENT GATEWAYS ─────────────────────────────────────────
    [HttpGet("payment-gateways")] public async Task<IActionResult> GetGateways()
    {
        var gws = await _db.PaymentGateways.ToListAsync();
        var result = gws.Select(g => new PaymentGatewayDto(g.GatewayId, g.GatewayName,
            g.GatewayCode, g.IsActive, g.IsTestMode));
        return Ok(new ApiResponse<IEnumerable<PaymentGatewayDto>>(true, "OK", result));
    }

    [HttpPost("payment-gateways")] public async Task<IActionResult> CreateGateway([FromBody] PaymentGateway gw)
    {
        _db.PaymentGateways.Add(gw); await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Gateway created.", true));
    }

    // ── OFFERS & COUPONS ─────────────────────────────────────────
    [HttpGet("offers")] public async Task<IActionResult> GetOffers()
        => Ok(new ApiResponse<object>(true, "OK", await _db.Offers.ToListAsync()));

    [HttpPost("offers")] public async Task<IActionResult> CreateOffer([FromBody] Offer offer)
    {
        _db.Offers.Add(offer); await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Offer created.", true));
    }

    [HttpPost("offers/{offerId}/coupons")] public async Task<IActionResult> AddCoupon(int offerId, [FromBody] string code)
    {
        _db.Coupons.Add(new Coupon { OfferId = offerId, CouponCode = code.ToUpper() });
        await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Coupon added.", true));
    }

    // ── DENOMINATION SWITCHES ────────────────────────────────────
    [HttpGet("denom-switches")] public async Task<IActionResult> GetDenomSwitches([FromQuery] long? userId)
    {
        var query = _db.DenominationSwitches.AsQueryable();
        if (userId.HasValue) query = query.Where(d => d.UserId == userId);
        return Ok(new ApiResponse<object>(true, "OK", await query.ToListAsync()));
    }

    [HttpPost("denom-switches")] public async Task<IActionResult> SetDenomSwitch([FromBody] DenominationSwitch model)
    {
        _db.DenominationSwitches.Add(model); await _db.SaveChangesAsync();
        return Ok(new ApiResponse<bool>(true, "Denomination switch saved.", true));
    }
}
