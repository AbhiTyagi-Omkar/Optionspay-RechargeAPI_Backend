namespace RechargeAPI.Domain.Enums;

public enum UserType { User = 1, Retailer = 2, Distributor = 3 }
public enum KYCStatus { Pending = 0, Verified = 1, Rejected = 2 }
public enum TransactionStatus { Pending, Success, Failed, Refunded }
public enum RefundStatus { Disputed, Rejected, Approved }
public enum WalletTxnType { Credit, Debit, Hold, Release }
public enum FundRequestStatus { Pending, Approved, Rejected }
public enum TransferMode { NEFT, IMPS, UPI, Cash, Card }
public enum RouteType { Internal, External, Both }
public enum CommissionType { Flat, Percent }
public enum NotificationType { SMS, Email, WhatsApp, Push }
public enum RequestMode { App, Web, API }
public enum DisputeStatus { Open, Resolved, Rejected }
public enum BannerType { Home, Popup, Offer }
public enum Platform { Web, App, Both }
public enum OTPPurpose { Login, Register, Reset, Verify }
