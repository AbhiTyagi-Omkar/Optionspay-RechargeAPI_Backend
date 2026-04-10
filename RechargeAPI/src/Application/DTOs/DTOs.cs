using RechargeAPI.Domain.Enums;

namespace RechargeAPI.Application.DTOs;

// ─── COMMON ──────────────────────────────────────────────────────
public record ApiResponse<T>(bool Success, string Message, T? Data = default, object? Errors = null);
public record PagedResult<T>(IEnumerable<T> Items, int TotalCount, int Page, int PageSize)
{
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
}

// ─── AUTH DTOs ────────────────────────────────────────────────────
public record SendOTPRequest(string MobileNo, OTPPurpose Purpose);
public record VerifyOTPRequest(string MobileNo, string OTPCode, OTPPurpose Purpose);
public record RegisterRequest(string FullName, string MobileNo, string? Email, string OTPCode, string? ReferralCode);
public record LoginRequest(string MobileNo, string OTPCode);
public record SocialLoginRequest(string Provider, string AccessToken, string ProviderUserId, string? Email, string? FullName, string? MobileNo);
public record AuthResponse(string Token, string RefreshToken, DateTime ExpiresAt, UserProfileDto User);
public record RefreshTokenRequest(string RefreshToken);

// ─── USER DTOs ────────────────────────────────────────────────────
public record UserProfileDto(
    long UserId, string UserCode, string FullName, string? Email,
    string MobileNo, string? ProfileImage, UserType UserType,
    KYCStatus KYCStatus, bool IsActive, DateTime CreatedAt);

public record UpdateProfileRequest(string FullName, string? Email, string? ProfileImage);
public record UserListDto(long UserId, string UserCode, string FullName, string MobileNo, string? Email,
    UserType UserType, bool IsActive, bool IsBlocked, DateTime CreatedAt, decimal WalletBalance);

public record BlockUserRequest(long UserId, bool Block, string? Reason);

// ─── WALLET DTOs ─────────────────────────────────────────────────
public record WalletBalanceDto(long UserId, decimal Balance, decimal HoldAmount, string Currency);

public record FundRequestDto(
    long FundReqId, string? Outlet, string? BankAccHolder, TransferMode TransferMode,
    string? TransactionId, string? UPIId, string? MobileNo, decimal Amount,
    FundRequestStatus Status, string? Remark, DateTime RequestDate);

public record CreateFundRequestDto(
    string? Outlet, string? BankAccHolder, TransferMode TransferMode,
    string? TransactionId, string? UPIId, string? MobileNo, string? CardNumber, decimal Amount);

public record ApproveFundRequest(long FundReqId, FundRequestStatus Status, string? Remark);

public record WalletTxnDto(
    long WTxnId, WalletTxnType TxnType, decimal Amount,
    decimal OpeningBalance, decimal ClosingBalance,
    string? RefType, string? RefId, string? Remark, DateTime CreatedAt);

// ─── OPERATOR & SERVICE DTOs ─────────────────────────────────────
public record ServiceCategoryDto(int CategoryId, string CategoryName, string CategoryCode, string? IconUrl, int SortOrder);

public record OperatorDto(int OperatorId, string OperatorName, string OperatorCode,
    string? LogoUrl, int CategoryId, string CategoryName, bool IsActive);

public record PlanDto(long PlanId, int OperatorId, int? CircleId, string? PlanName,
    decimal Amount, string? Validity, string? Description, string? PlanType);

public record CreateOperatorDto(int CategoryId, string OperatorName, string OperatorCode, string? LogoUrl);
public record CreatePlanDto(int OperatorId, int? CircleId, string? PlanName, decimal Amount,
    string? Validity, string? Description, string? PlanType);

// ─── RECHARGE DTOs ────────────────────────────────────────────────
public record InitiateRechargeRequest(
    string AccountNo, int OperatorId, int? CircleId,
    decimal Amount, long? PlanId, string? CouponCode, RequestMode RequestMode = RequestMode.App);

public record RechargeResponseDto(
    long TxnId, string TransactionUID, string AccountNo, decimal Amount,
    TransactionStatus Status, string? APIName, string? LiveId,
    decimal? CommissionAmount, decimal? ClosingBalance, DateTime CreatedAt);

public record RechargeStatusDto(
    long TxnId, string TransactionUID, TransactionStatus Status,
    RefundStatus? RefundStatus, string? LiveId, string? APIName, DateTime CreatedAt);

// ─── BILL PAYMENT DTOs ───────────────────────────────────────────
public record FetchBillRequest(string AccountNo, int OperatorId);
public record BillDetailsDto(string AccountNo, string? CustomerName, decimal? Amount, string? DueDate, string? BillNumber);
public record PayBillRequest(string AccountNo, int OperatorId, decimal Amount, string? BillNumber, string? CouponCode);

// ─── TRANSACTION REPORT DTOs ─────────────────────────────────────
public record TransactionReportDto(
    long TxnId, string TransactionUID, string? Outlet, string? AccountNo,
    string? OperatorName, DateTime CreatedAt, decimal? OpeningBalance,
    decimal Amount, decimal? DebitAmount, decimal? CommissionAmount,
    decimal? ClosingBalance, string? APIName, TransactionStatus Status,
    RefundStatus? RefundStatus, string? LiveId, string? APIRequestId,
    RequestMode RequestMode, string? SwitchingName, string? CircleName,
    decimal? ROfferAmount, decimal? APICommission);

public record TransactionFilterRequest(
    DateTime? FromDate, DateTime? ToDate, string? Status,
    int? OperatorId, string? AccountNo, string? TransactionUID,
    int Page = 1, int PageSize = 20);

// ─── API MANAGEMENT DTOs ─────────────────────────────────────────
public record RechargeAPIDto(
    int APIId, string APIName, string APICode, bool InSwitch,
    string? APIUrl, string? StatusCheckURL, string? BalanceURL,
    string? DisputeURL, RouteType RouteType, bool IsActive, int Priority);

public record CreateRechargeAPIDto(
    string APIName, string APICode, string? APIUrl, string? StatusCheckURL,
    string? BalanceURL, string? DisputeURL, RouteType RouteType,
    string? APIKey, string? APISecret, int Priority = 1);

public record APICommissionDto(long CommissionId, int APIId, int? OperatorId, int? CircleId,
    CommissionType CommType, decimal CommValue, decimal? MinAmount, decimal? MaxAmount);

public record SetAPICommissionDto(int APIId, int? OperatorId, int? CircleId,
    CommissionType CommType, decimal CommValue, decimal? MinAmount, decimal? MaxAmount);

public record APICircleSwitchDto(long SwitchId, int APIId, int CircleId, string CircleName,
    int? BackupAPIId, bool IsBlocked, string SwitchMode);

public record UserAPISwitchDto(long UserSwitchId, long UserId, int? OperatorId, int APIId,
    string APIName, int? BackupAPIId, bool IsActive);

// ─── COMMISSION DTOs ─────────────────────────────────────────────
public record CommissionSlabDto(long SlabId, int? OperatorId, int? CircleId, UserType UserType,
    CommissionType CommType, decimal CommValue, decimal? MinAmount, decimal? MaxAmount);

public record SpecialCommissionDto(long SpecialCommId, long UserId, int? OperatorId,
    CommissionType CommType, decimal CommValue, DateTime? ValidFrom, DateTime? ValidTo);

// ─── PAYMENT GATEWAY DTOs ────────────────────────────────────────
public record PaymentGatewayDto(int GatewayId, string GatewayName, string? GatewayCode,
    bool IsActive, bool IsTestMode);

public record InitiatePaymentDto(decimal Amount, int? GatewayId, string? ReturnUrl);
public record PaymentCallbackDto(string OrderId, string GatewayOrderId, string Status, string RawResponse);

// ─── NOTIFICATION API DTOs ───────────────────────────────────────
public record SMSAPIDto(int SMSAPIId, string APIName, string? ProviderCode, string? APIURL,
    string? SenderId, bool IsActive, bool IsDefault);
public record CreateSMSAPIDto(string APIName, string? ProviderCode, string? APIURL,
    string? APIKey, string? SenderId);

public record WhatsAppAPIDto(int WAAPIId, string APIName, string? APIURL, string? PhoneNumberId,
    bool IsActive, bool IsDefault);
public record CreateWhatsAppAPIDto(string APIName, string? APIURL, string? AccessToken, string? PhoneNumberId);

public record EmailAPIDto(int EmailAPIId, string APIName, string? SMTPHost, int? SMTPPort,
    string? Username, string? FromEmail, bool IsSSL, bool IsActive, bool IsDefault);
public record CreateEmailAPIDto(string APIName, string? SMTPHost, int? SMTPPort,
    string? Username, string? Password, string? FromEmail, bool IsSSL = true);

// ─── OFFERS DTOs ─────────────────────────────────────────────────
public record OfferDto(int OfferId, string OfferName, string? OfferType, CommissionType DiscountType,
    decimal DiscountValue, decimal? MaxDiscount, decimal? MinAmount, int? UsageLimit,
    int UsedCount, string? ApplicableOn, DateTime? ValidFrom, DateTime? ValidTo, bool IsActive);

public record ApplyCouponDto(string CouponCode, decimal Amount, int? OperatorId);
public record CouponResultDto(bool IsValid, string? Message, decimal DiscountAmount, int? OfferId);

// ─── DASHBOARD DTOs ──────────────────────────────────────────────
public record DashboardStatsDto(
    int TotalUsers, int TodayUsers, decimal TodayRevenue, decimal MonthRevenue,
    int TodayTransactions, int PendingTransactions, int FailedTransactions,
    decimal TotalWalletBalance, int ActiveAPIs);

public record RevenueChartDto(string Label, decimal Revenue, int TxnCount);

// ─── ADMIN DTOs ──────────────────────────────────────────────────
public record AdminLoginRequest(string Email, string Password);
public record AdminUserDto(int AdminId, string AdminName, string Email, int? RoleId,
    string? RoleName, bool IsActive, DateTime? LastLoginAt);
public record CreateAdminUserDto(string AdminName, string Email, string Password, int RoleId);

public record RoleDto(int RoleId, string RoleName, string? Description, bool IsActive);
public record RolePermissionDto(string Module, bool CanView, bool CanCreate,
    bool CanEdit, bool CanDelete, bool CanExport);

// ─── CONTENT DTOs ─────────────────────────────────────────────────
public record BannerDto(int BannerId, string? Title, string? ImageUrl, string? LinkUrl,
    string BannerType, string Platform, int SortOrder, bool IsActive);
public record PageDto(int PageId, string? PageTitle, string? PageSlug, string? Content, bool IsActive);
