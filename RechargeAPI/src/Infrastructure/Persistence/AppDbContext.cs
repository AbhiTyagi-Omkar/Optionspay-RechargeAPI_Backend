using Microsoft.EntityFrameworkCore;
using RechargeAPI.Domain.Entities;

namespace RechargeAPI.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // Users & Auth
    public DbSet<User> Users => Set<User>();
    public DbSet<UserOTP> UserOTPs => Set<UserOTP>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<SocialLogin> SocialLogins => Set<SocialLogin>();

    // Wallet
    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
    public DbSet<FundRequest> FundRequests => Set<FundRequest>();

    // Services
    public DbSet<ServiceCategory> ServiceCategories => Set<ServiceCategory>();
    public DbSet<Operator> Operators => Set<Operator>();
    public DbSet<Circle> Circles => Set<Circle>();
    public DbSet<Plan> Plans => Set<Plan>();

    // Recharge API
    public DbSet<RechargeApiConfig> RechargeAPIs => Set<RechargeApiConfig>();
    public DbSet<APIOperatorMapping> APIOperatorMappings => Set<APIOperatorMapping>();
    public DbSet<APICommission> APICommissions => Set<APICommission>();
    public DbSet<APICircleSwitch> APICircleSwitches => Set<APICircleSwitch>();
    public DbSet<UserAPISwitch> UserAPISwitches => Set<UserAPISwitch>();

    // Transactions
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<TransactionLog> TransactionLogs => Set<TransactionLog>();
    public DbSet<Dispute> Disputes => Set<Dispute>();

    // Commission
    public DbSet<CommissionSlab> CommissionSlabs => Set<CommissionSlab>();
    public DbSet<SpecialCommission> SpecialCommissions => Set<SpecialCommission>();
    public DbSet<DenominationSwitch> DenominationSwitches => Set<DenominationSwitch>();

    // Payment Gateway
    public DbSet<PaymentGateway> PaymentGateways => Set<PaymentGateway>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();

    // Notification APIs
    public DbSet<SMSAPI> SMSAPIs => Set<SMSAPI>();
    public DbSet<WhatsAppAPI> WhatsAppAPIs => Set<WhatsAppAPI>();
    public DbSet<EmailAPI> EmailAPIs => Set<EmailAPI>();
    public DbSet<NotificationTemplate> NotificationTemplates => Set<NotificationTemplate>();
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();

    // Offers
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<Coupon> Coupons => Set<Coupon>();

    // Admin
    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();
    public DbSet<AdminRole> AdminRoles => Set<AdminRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    // Content
    public DbSet<Banner> Banners => Set<Banner>();
    public DbSet<Page> Pages => Set<Page>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // User indexes
        modelBuilder.Entity<User>()
            .HasIndex(u => u.MobileNo).IsUnique();
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email).IsUnique();
        modelBuilder.Entity<User>()
            .HasIndex(u => u.UserCode).IsUnique();
        modelBuilder.Entity<User>()
            .HasIndex(u => u.ReferralCode).IsUnique();

        // One-to-one Wallet
        modelBuilder.Entity<Wallet>()
            .HasOne(w => w.User)
            .WithOne(u => u.Wallet)
            .HasForeignKey<Wallet>(w => w.UserId);

        // Transaction indexes for report performance
        modelBuilder.Entity<Transaction>()
            .HasIndex(t => t.TransactionUID).IsUnique();
        modelBuilder.Entity<Transaction>()
            .HasIndex(t => new { t.UserId, t.CreatedAt });
        modelBuilder.Entity<Transaction>()
            .HasIndex(t => t.Status);
        modelBuilder.Entity<Transaction>()
            .HasIndex(t => t.CreatedAt);

        // Transaction → Operator relationship
        modelBuilder.Entity<Transaction>()
            .HasOne(t => t.Operator)
            .WithMany()
            .HasForeignKey(t => t.OperatorId)
            .OnDelete(DeleteBehavior.SetNull);

        // Operator mapping unique
        modelBuilder.Entity<APIOperatorMapping>()
            .HasIndex(m => new { m.APIId, m.OperatorId }).IsUnique();

        // Page slug unique
        modelBuilder.Entity<Page>()
            .HasIndex(p => p.PageSlug).IsUnique();

        // Coupon code unique
        modelBuilder.Entity<Coupon>()
            .HasIndex(c => c.CouponCode).IsUnique();

        // Payment order unique
        modelBuilder.Entity<PaymentTransaction>()
            .HasIndex(p => p.OrderId).IsUnique();

        // Seed: Admin Role
        modelBuilder.Entity<AdminRole>().HasData(
            new AdminRole { RoleId = 1, RoleName = "Super Admin", Description = "Full access", IsActive = true, CreatedAt = DateTime.UtcNow },
            new AdminRole { RoleId = 2, RoleName = "Manager", Description = "View and edit access", IsActive = true, CreatedAt = DateTime.UtcNow },
            new AdminRole { RoleId = 3, RoleName = "Support", Description = "View and dispute management", IsActive = true, CreatedAt = DateTime.UtcNow }
        );

        // Seed: Service Categories
        modelBuilder.Entity<ServiceCategory>().HasData(
            new ServiceCategory { CategoryId = 1, CategoryName = "Prepaid Recharge", CategoryCode = "PREPAID", SortOrder = 1, IsActive = true, CreatedAt = DateTime.UtcNow },
            new ServiceCategory { CategoryId = 2, CategoryName = "Postpaid Bill", CategoryCode = "POSTPAID", SortOrder = 2, IsActive = true, CreatedAt = DateTime.UtcNow },
            new ServiceCategory { CategoryId = 3, CategoryName = "DTH Recharge", CategoryCode = "DTH", SortOrder = 3, IsActive = true, CreatedAt = DateTime.UtcNow },
            new ServiceCategory { CategoryId = 4, CategoryName = "Electricity Bill", CategoryCode = "ELECTRICITY", SortOrder = 4, IsActive = true, CreatedAt = DateTime.UtcNow },
            new ServiceCategory { CategoryId = 5, CategoryName = "Gas Bill", CategoryCode = "GAS", SortOrder = 5, IsActive = true, CreatedAt = DateTime.UtcNow },
            new ServiceCategory { CategoryId = 6, CategoryName = "Water Bill", CategoryCode = "WATER", SortOrder = 6, IsActive = true, CreatedAt = DateTime.UtcNow },
            new ServiceCategory { CategoryId = 7, CategoryName = "Insurance Premium", CategoryCode = "INSURANCE", SortOrder = 7, IsActive = true, CreatedAt = DateTime.UtcNow },
            new ServiceCategory { CategoryId = 8, CategoryName = "Loan Payment", CategoryCode = "LOAN", SortOrder = 8, IsActive = true, CreatedAt = DateTime.UtcNow }
        );

        // Seed: Circles (India)
        modelBuilder.Entity<Circle>().HasData(
            new Circle { CircleId = 1, CircleName = "Delhi", CircleCode = "DL", StateCode = "DL", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 2, CircleName = "Mumbai", CircleCode = "MH", StateCode = "MH", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 3, CircleName = "Karnataka", CircleCode = "KA", StateCode = "KA", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 4, CircleName = "Tamil Nadu", CircleCode = "TN", StateCode = "TN", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 5, CircleName = "Andhra Pradesh", CircleCode = "AP", StateCode = "AP", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 6, CircleName = "Rajasthan", CircleCode = "RJ", StateCode = "RJ", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 7, CircleName = "Gujarat", CircleCode = "GJ", StateCode = "GJ", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 8, CircleName = "UP East", CircleCode = "UPE", StateCode = "UP", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 9, CircleName = "UP West", CircleCode = "UPW", StateCode = "UP", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 10, CircleName = "Punjab", CircleCode = "PB", StateCode = "PB", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 11, CircleName = "Haryana", CircleCode = "HR", StateCode = "HR", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 12, CircleName = "Bihar", CircleCode = "BR", StateCode = "BR", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 13, CircleName = "West Bengal", CircleCode = "WB", StateCode = "WB", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 14, CircleName = "Odisha", CircleCode = "OD", StateCode = "OD", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 15, CircleName = "Assam & North East", CircleCode = "AS", StateCode = "AS", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 16, CircleName = "Madhya Pradesh", CircleCode = "MP", StateCode = "MP", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 17, CircleName = "Kerala", CircleCode = "KL", StateCode = "KL", IsActive = true, CreatedAt = DateTime.UtcNow },
            new Circle { CircleId = 18, CircleName = "Himachal Pradesh", CircleCode = "HP", StateCode = "HP", IsActive = true, CreatedAt = DateTime.UtcNow }
        );

        // Seed: Major Telecom Operators
        modelBuilder.Entity<Operator>().HasData(
            new Operator { OperatorId = 1, CategoryId = 1, OperatorName = "Jio Prepaid", OperatorCode = "JIO", SortOrder = 1, IsActive = true, CreatedAt = DateTime.UtcNow },
            new Operator { OperatorId = 2, CategoryId = 1, OperatorName = "Airtel Prepaid", OperatorCode = "AIRTEL", SortOrder = 2, IsActive = true, CreatedAt = DateTime.UtcNow },
            new Operator { OperatorId = 3, CategoryId = 1, OperatorName = "Vi (Vodafone Idea)", OperatorCode = "VI", SortOrder = 3, IsActive = true, CreatedAt = DateTime.UtcNow },
            new Operator { OperatorId = 4, CategoryId = 1, OperatorName = "BSNL Prepaid", OperatorCode = "BSNL", SortOrder = 4, IsActive = true, CreatedAt = DateTime.UtcNow },
            new Operator { OperatorId = 5, CategoryId = 2, OperatorName = "Jio Postpaid", OperatorCode = "JIO_POST", SortOrder = 1, IsActive = true, CreatedAt = DateTime.UtcNow },
            new Operator { OperatorId = 6, CategoryId = 2, OperatorName = "Airtel Postpaid", OperatorCode = "AIRTEL_POST", SortOrder = 2, IsActive = true, CreatedAt = DateTime.UtcNow },
            new Operator { OperatorId = 7, CategoryId = 3, OperatorName = "Tata Sky (Tata Play)", OperatorCode = "TATAPLAY", SortOrder = 1, IsActive = true, CreatedAt = DateTime.UtcNow },
            new Operator { OperatorId = 8, CategoryId = 3, OperatorName = "Dish TV", OperatorCode = "DISHTV", SortOrder = 2, IsActive = true, CreatedAt = DateTime.UtcNow },
            new Operator { OperatorId = 9, CategoryId = 3, OperatorName = "Sun Direct", OperatorCode = "SUNDIRECT", SortOrder = 3, IsActive = true, CreatedAt = DateTime.UtcNow },
            new Operator { OperatorId = 10, CategoryId = 3, OperatorName = "Airtel DTH", OperatorCode = "AIRTEL_DTH", SortOrder = 4, IsActive = true, CreatedAt = DateTime.UtcNow }
        );
    }
}
