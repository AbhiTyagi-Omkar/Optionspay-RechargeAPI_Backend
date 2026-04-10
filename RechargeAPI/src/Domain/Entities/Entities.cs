using RechargeAPI.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RechargeAPI.Domain.Entities;

// ─── BASE ENTITY ────────────────────────────────────────────────
public abstract class BaseEntity
{
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

// ─── USER ───────────────────────────────────────────────────────
public class User : BaseEntity
{
    [Key] public long UserId { get; set; }
    [Required, MaxLength(20)] public string UserCode { get; set; } = "";
    [Required, MaxLength(100)] public string FullName { get; set; } = "";
    [MaxLength(150)] public string? Email { get; set; }
    [Required, MaxLength(15)] public string MobileNo { get; set; } = "";
    [MaxLength(255)] public string? PasswordHash { get; set; }
    [MaxLength(500)] public string? ProfileImage { get; set; }
    [MaxLength(20)] public string? ReferralCode { get; set; }
    public long? ReferredBy { get; set; }
    public UserType UserType { get; set; } = UserType.User;
    public KYCStatus KYCStatus { get; set; } = KYCStatus.Pending;
    public bool IsActive { get; set; } = true;
    public bool IsBlocked { get; set; } = false;
    [MaxLength(500)] public string? BlockReason { get; set; }
    public DateTime? LastLoginAt { get; set; }

    // Navigation
    public Wallet? Wallet { get; set; }
    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
    public ICollection<FundRequest> FundRequests { get; set; } = new List<FundRequest>();
}

public class UserOTP : BaseEntity
{
    [Key] public long OTPId { get; set; }
    [MaxLength(15)] public string? MobileNo { get; set; }
    [MaxLength(150)] public string? Email { get; set; }
    [Required, MaxLength(10)] public string OTPCode { get; set; } = "";
    public OTPPurpose Purpose { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool IsUsed { get; set; } = false;
}

public class UserSession : BaseEntity
{
    [Key] public long SessionId { get; set; }
    public long UserId { get; set; }
    [Required, MaxLength(500)] public string Token { get; set; } = "";
    [MaxLength(500)] public string? DeviceInfo { get; set; }
    [MaxLength(50)] public string? IPAddress { get; set; }
    public DateTime ExpiresAt { get; set; }
    public User User { get; set; } = null!;
}

public class SocialLogin : BaseEntity
{
    [Key] public long SocialLoginId { get; set; }
    public long UserId { get; set; }
    [MaxLength(30)] public string Provider { get; set; } = "";
    [MaxLength(200)] public string ProviderUserId { get; set; } = "";
    [MaxLength(1000)] public string? AccessToken { get; set; }
    public User User { get; set; } = null!;
}

// ─── WALLET ─────────────────────────────────────────────────────
public class Wallet
{
    [Key] public long WalletId { get; set; }
    public long UserId { get; set; }
    [Column(TypeName = "decimal(18,4)")] public decimal Balance { get; set; } = 0;
    [Column(TypeName = "decimal(18,4)")] public decimal HoldAmount { get; set; } = 0;
    [Column(TypeName = "decimal(18,4)")] public decimal TotalAdded { get; set; } = 0;
    [Column(TypeName = "decimal(18,4)")] public decimal TotalDebited { get; set; } = 0;
    [MaxLength(5)] public string Currency { get; set; } = "INR";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public User User { get; set; } = null!;
}

public class WalletTransaction : BaseEntity
{
    [Key] public long WTxnId { get; set; }
    public long UserId { get; set; }
    public WalletTxnType TxnType { get; set; }
    [Column(TypeName = "decimal(18,4)")] public decimal Amount { get; set; }
    [Column(TypeName = "decimal(18,4)")] public decimal OpeningBalance { get; set; }
    [Column(TypeName = "decimal(18,4)")] public decimal ClosingBalance { get; set; }
    [MaxLength(50)] public string? RefType { get; set; }
    [MaxLength(100)] public string? RefId { get; set; }
    [MaxLength(500)] public string? Remark { get; set; }
    public User User { get; set; } = null!;
}

public class FundRequest : BaseEntity
{
    [Key] public long FundReqId { get; set; }
    public long UserId { get; set; }
    [MaxLength(100)] public string? Outlet { get; set; }
    [MaxLength(150)] public string? BankAccHolder { get; set; }
    public TransferMode TransferMode { get; set; }
    [MaxLength(100)] public string? TransactionId { get; set; }
    [MaxLength(100)] public string? UPIId { get; set; }
    [MaxLength(15)] public string? MobileNo { get; set; }
    [MaxLength(25)] public string? CardNumber { get; set; }
    [Column(TypeName = "decimal(18,4)")] public decimal Amount { get; set; }
    public FundRequestStatus Status { get; set; } = FundRequestStatus.Pending;
    [MaxLength(500)] public string? Remark { get; set; }
    public DateTime? ApproveDate { get; set; }
    public long? ApprovedBy { get; set; }
    [MaxLength(500)] public string? ReceiptImage { get; set; }
    public User User { get; set; } = null!;
}

// ─── SERVICE CATEGORIES & OPERATORS ─────────────────────────────
public class ServiceCategory : BaseEntity
{
    [Key] public int CategoryId { get; set; }
    [Required, MaxLength(100)] public string CategoryName { get; set; } = "";
    [Required, MaxLength(30)] public string CategoryCode { get; set; } = "";
    [MaxLength(500)] public string? IconUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; } = 0;
    public ICollection<Operator> Operators { get; set; } = new List<Operator>();
}

public class Operator : BaseEntity
{
    [Key] public int OperatorId { get; set; }
    public int CategoryId { get; set; }
    [Required, MaxLength(100)] public string OperatorName { get; set; } = "";
    [Required, MaxLength(50)] public string OperatorCode { get; set; } = "";
    [MaxLength(500)] public string? LogoUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; } = 0;
    public ServiceCategory Category { get; set; } = null!;
    public ICollection<Plan> Plans { get; set; } = new List<Plan>();
}

public class Circle : BaseEntity
{
    [Key] public int CircleId { get; set; }
    [Required, MaxLength(100)] public string CircleName { get; set; } = "";
    [Required, MaxLength(30)] public string CircleCode { get; set; } = "";
    [MaxLength(10)] public string? StateCode { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Plan : BaseEntity
{
    [Key] public long PlanId { get; set; }
    public int OperatorId { get; set; }
    public int? CircleId { get; set; }
    [MaxLength(200)] public string? PlanName { get; set; }
    [Column(TypeName = "decimal(10,2)")] public decimal Amount { get; set; }
    [MaxLength(50)] public string? Validity { get; set; }
    [MaxLength(1000)] public string? Description { get; set; }
    [MaxLength(30)] public string? PlanType { get; set; }
    public bool IsActive { get; set; } = true;
    public Operator Operator { get; set; } = null!;
    public Circle? Circle { get; set; }
}

// ─── RECHARGE API MANAGEMENT ─────────────────────────────────────
public class RechargeApiConfig : BaseEntity
{
    [Key] public int APIId { get; set; }
    [Required, MaxLength(100)] public string APIName { get; set; } = "";
    [Required, MaxLength(50)] public string APICode { get; set; } = "";
    public bool InSwitch { get; set; } = true;
    [MaxLength(500)] public string? APIUrl { get; set; }
    [MaxLength(500)] public string? StatusCheckURL { get; set; }
    [MaxLength(500)] public string? BalanceURL { get; set; }
    [MaxLength(500)] public string? DisputeURL { get; set; }
    public RouteType RouteType { get; set; } = RouteType.Both;
    [MaxLength(500)] public string? APIKey { get; set; }
    [MaxLength(500)] public string? APISecret { get; set; }
    public bool IsActive { get; set; } = true;
    public int Priority { get; set; } = 1;
}

public class APIOperatorMapping : BaseEntity
{
    [Key] public long MappingId { get; set; }
    public int APIId { get; set; }
    public int OperatorId { get; set; }
    [MaxLength(100)] public string? APIOperatorCode { get; set; }
    public bool IsActive { get; set; } = true;
    public RechargeApiConfig API { get; set; } = null!;
    public Operator Operator { get; set; } = null!;
}

public class APICommission : BaseEntity
{
    [Key] public long CommissionId { get; set; }
    public int APIId { get; set; }
    public int? OperatorId { get; set; }
    public int? CircleId { get; set; }
    public CommissionType CommType { get; set; }
    [Column(TypeName = "decimal(10,4)")] public decimal CommValue { get; set; }
    [Column(TypeName = "decimal(10,2)")] public decimal? MinAmount { get; set; }
    [Column(TypeName = "decimal(10,2)")] public decimal? MaxAmount { get; set; }
    public bool IsActive { get; set; } = true;
    public RechargeApiConfig API { get; set; } = null!;
}

public class APICircleSwitch : BaseEntity
{
    [Key] public long SwitchId { get; set; }
    public int APIId { get; set; }
    public int CircleId { get; set; }
    public int? BackupAPIId { get; set; }
    public bool IsBlocked { get; set; } = false;
    [MaxLength(20)] public string SwitchMode { get; set; } = "AUTO";
    public RechargeApiConfig API { get; set; } = null!;
    public Circle Circle { get; set; } = null!;
}

public class UserAPISwitch : BaseEntity
{
    [Key] public long UserSwitchId { get; set; }
    public long UserId { get; set; }
    public int? OperatorId { get; set; }
    public int APIId { get; set; }
    public int? BackupAPIId { get; set; }
    public bool IsActive { get; set; } = true;
    public User User { get; set; } = null!;
}

// ─── TRANSACTIONS ────────────────────────────────────────────────
public class Transaction : BaseEntity
{
    [Key] public long TxnId { get; set; }
    [Required, MaxLength(50)] public string TransactionUID { get; set; } = "";
    public long UserId { get; set; }
    public int? CategoryId { get; set; }
    public int? OperatorId { get; set; }
    public int? CircleId { get; set; }
    [MaxLength(50)] public string? AccountNo { get; set; }
    [Column(TypeName = "decimal(10,2)")] public decimal Amount { get; set; }
    [Column(TypeName = "decimal(10,2)")] public decimal? DebitAmount { get; set; }
    [Column(TypeName = "decimal(10,4)")] public decimal? CommissionAmount { get; set; }
    [Column(TypeName = "decimal(18,4)")] public decimal? OpeningBalance { get; set; }
    [Column(TypeName = "decimal(18,4)")] public decimal? ClosingBalance { get; set; }
    public int? APIId { get; set; }
    [MaxLength(100)] public string? APIName { get; set; }
    [MaxLength(200)] public string? APIRequestId { get; set; }
    [MaxLength(200)] public string? LiveId { get; set; }
    [MaxLength(100)] public string? SwitchingName { get; set; }
    [MaxLength(100)] public string? CircleName { get; set; }
    [Column(TypeName = "decimal(10,2)")] public decimal? ROfferAmount { get; set; }
    [Column(TypeName = "decimal(10,4)")] public decimal? APICommission { get; set; }
    public TransactionStatus Status { get; set; } = TransactionStatus.Pending;
    public RefundStatus? RefundStatus { get; set; }
    public RequestMode RequestMode { get; set; } = RequestMode.App;
    [MaxLength(50)] public string? RequestIP { get; set; }
    public string? RequestPayload { get; set; }
    public string? ResponsePayload { get; set; }
    public User User { get; set; } = null!;
    public Operator? Operator { get; set; }
    public ICollection<TransactionLog> Logs { get; set; } = new List<TransactionLog>();
}

public class TransactionLog
{
    [Key] public long LogId { get; set; }
    public long TxnId { get; set; }
    [MaxLength(30)] public string? LogType { get; set; }
    public string? LogData { get; set; }
    public int? APIId { get; set; }
    [MaxLength(20)] public string? StatusCode { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Transaction Transaction { get; set; } = null!;
}

public class Dispute : BaseEntity
{
    [Key] public long DisputeId { get; set; }
    public long TxnId { get; set; }
    public long UserId { get; set; }
    [MaxLength(500)] public string? Reason { get; set; }
    public DisputeStatus Status { get; set; } = DisputeStatus.Open;
    public long? ResolvedBy { get; set; }
    [MaxLength(500)] public string? Resolution { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public Transaction Transaction { get; set; } = null!;
}

// ─── COMMISSIONS ─────────────────────────────────────────────────
public class CommissionSlab : BaseEntity
{
    [Key] public long SlabId { get; set; }
    public int? OperatorId { get; set; }
    public int? CircleId { get; set; }
    public UserType UserType { get; set; }
    public CommissionType CommType { get; set; }
    [Column(TypeName = "decimal(10,4)")] public decimal CommValue { get; set; }
    [Column(TypeName = "decimal(10,2)")] public decimal? MinAmount { get; set; }
    [Column(TypeName = "decimal(10,2)")] public decimal? MaxAmount { get; set; }
    public bool IsActive { get; set; } = true;
}

public class SpecialCommission : BaseEntity
{
    [Key] public long SpecialCommId { get; set; }
    public long UserId { get; set; }
    public int? OperatorId { get; set; }
    public CommissionType CommType { get; set; }
    [Column(TypeName = "decimal(10,4)")] public decimal CommValue { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
}

public class DenominationSwitch : BaseEntity
{
    [Key] public long DenomSwitchId { get; set; }
    public long? UserId { get; set; }
    public int OperatorId { get; set; }
    [Column(TypeName = "decimal(10,2)")] public decimal Denomination { get; set; }
    public int APIId { get; set; }
    public bool IsActive { get; set; } = true;
}

// ─── PAYMENT GATEWAY ─────────────────────────────────────────────
public class PaymentGateway : BaseEntity
{
    [Key] public int GatewayId { get; set; }
    [Required, MaxLength(100)] public string GatewayName { get; set; } = "";
    [MaxLength(50)] public string? GatewayCode { get; set; }
    [MaxLength(200)] public string? MerchantId { get; set; }
    [MaxLength(500)] public string? APIKey { get; set; }
    [MaxLength(500)] public string? SecretKey { get; set; }
    [MaxLength(500)] public string? CallbackURL { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsTestMode { get; set; } = false;
}

public class PaymentTransaction : BaseEntity
{
    [Key] public long PayTxnId { get; set; }
    public long UserId { get; set; }
    public int GatewayId { get; set; }
    [Required, MaxLength(100)] public string OrderId { get; set; } = "";
    [MaxLength(200)] public string? GatewayOrderId { get; set; }
    [Column(TypeName = "decimal(10,2)")] public decimal Amount { get; set; }
    [MaxLength(5)] public string Currency { get; set; } = "INR";
    [MaxLength(20)] public string Status { get; set; } = "INITIATED";
    public string? GatewayResponse { get; set; }
    [MaxLength(50)] public string? PaymentMode { get; set; }
    public User User { get; set; } = null!;
    public PaymentGateway Gateway { get; set; } = null!;
}

// ─── NOTIFICATION APIS ────────────────────────────────────────────
public class SMSAPI : BaseEntity
{
    [Key] public int SMSAPIId { get; set; }
    [Required, MaxLength(100)] public string APIName { get; set; } = "";
    [MaxLength(50)] public string? ProviderCode { get; set; }
    [MaxLength(500)] public string? APIURL { get; set; }
    [MaxLength(500)] public string? APIKey { get; set; }
    [MaxLength(30)] public string? SenderId { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; } = false;
}

public class WhatsAppAPI : BaseEntity
{
    [Key] public int WAAPIId { get; set; }
    [Required, MaxLength(100)] public string APIName { get; set; } = "";
    [MaxLength(500)] public string? APIURL { get; set; }
    [MaxLength(1000)] public string? AccessToken { get; set; }
    [MaxLength(100)] public string? PhoneNumberId { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; } = false;
}

public class EmailAPI : BaseEntity
{
    [Key] public int EmailAPIId { get; set; }
    [Required, MaxLength(100)] public string APIName { get; set; } = "";
    [MaxLength(200)] public string? SMTPHost { get; set; }
    public int? SMTPPort { get; set; }
    [MaxLength(200)] public string? Username { get; set; }
    [MaxLength(500)] public string? Password { get; set; }
    [MaxLength(200)] public string? FromEmail { get; set; }
    public bool IsSSL { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; } = false;
}

public class NotificationTemplate : BaseEntity
{
    [Key] public int TemplateId { get; set; }
    [MaxLength(100)] public string? TemplateName { get; set; }
    public NotificationType TemplateType { get; set; }
    [MaxLength(100)] public string? TriggerEvent { get; set; }
    [MaxLength(200)] public string? Subject { get; set; }
    public string? Body { get; set; }
    public bool IsActive { get; set; } = true;
}

public class NotificationLog : BaseEntity
{
    [Key] public long NotifLogId { get; set; }
    public long? UserId { get; set; }
    public int? TemplateId { get; set; }
    public NotificationType NotifType { get; set; }
    [MaxLength(200)] public string? Recipient { get; set; }
    public string? Message { get; set; }
    [MaxLength(20)] public string? Status { get; set; }
    [MaxLength(500)] public string? Response { get; set; }
}

// ─── OFFERS & COUPONS ────────────────────────────────────────────
public class Offer : BaseEntity
{
    [Key] public int OfferId { get; set; }
    [Required, MaxLength(200)] public string OfferName { get; set; } = "";
    [MaxLength(30)] public string? OfferType { get; set; }
    public CommissionType DiscountType { get; set; }
    [Column(TypeName = "decimal(10,2)")] public decimal DiscountValue { get; set; }
    [Column(TypeName = "decimal(10,2)")] public decimal? MaxDiscount { get; set; }
    [Column(TypeName = "decimal(10,2)")] public decimal? MinAmount { get; set; }
    public int? UsageLimit { get; set; }
    public int UsedCount { get; set; } = 0;
    public int PerUserLimit { get; set; } = 1;
    [MaxLength(100)] public string? ApplicableOn { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Coupon : BaseEntity
{
    [Key] public int CouponId { get; set; }
    public int OfferId { get; set; }
    [Required, MaxLength(50)] public string CouponCode { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public Offer Offer { get; set; } = null!;
}

// ─── ADMIN ───────────────────────────────────────────────────────
public class AdminUser : BaseEntity
{
    [Key] public int AdminId { get; set; }
    [Required, MaxLength(100)] public string AdminName { get; set; } = "";
    [Required, MaxLength(150)] public string Email { get; set; } = "";
    [MaxLength(255)] public string? PasswordHash { get; set; }
    public int? RoleId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? LastLoginAt { get; set; }
    public AdminRole? Role { get; set; }
}

public class AdminRole : BaseEntity
{
    [Key] public int RoleId { get; set; }
    [Required, MaxLength(100)] public string RoleName { get; set; } = "";
    [MaxLength(500)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<RolePermission> Permissions { get; set; } = new List<RolePermission>();
}

public class RolePermission
{
    [Key] public int PermId { get; set; }
    public int RoleId { get; set; }
    [MaxLength(100)] public string? Module { get; set; }
    public bool CanView { get; set; } = false;
    public bool CanCreate { get; set; } = false;
    public bool CanEdit { get; set; } = false;
    public bool CanDelete { get; set; } = false;
    public bool CanExport { get; set; } = false;
    public AdminRole Role { get; set; } = null!;
}

// ─── CONTENT ─────────────────────────────────────────────────────
public class Banner : BaseEntity
{
    [Key] public int BannerId { get; set; }
    [MaxLength(200)] public string? Title { get; set; }
    [MaxLength(500)] public string? ImageUrl { get; set; }
    [MaxLength(500)] public string? LinkUrl { get; set; }
    public BannerType BannerType { get; set; }
    public Platform Platform { get; set; } = Platform.Both;
    public int SortOrder { get; set; } = 0;
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Page : BaseEntity
{
    [Key] public int PageId { get; set; }
    [MaxLength(200)] public string? PageTitle { get; set; }
    [MaxLength(100)] public string? PageSlug { get; set; }
    public string? Content { get; set; }
    [MaxLength(200)] public string? MetaTitle { get; set; }
    [MaxLength(500)] public string? MetaDesc { get; set; }
    public bool IsActive { get; set; } = true;
}
