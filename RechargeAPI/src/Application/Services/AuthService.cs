using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using RechargeAPI.Application.DTOs;
using RechargeAPI.Domain.Entities;
using RechargeAPI.Domain.Enums;
using RechargeAPI.Infrastructure.Persistence;

namespace RechargeAPI.Application.Services;

public interface IAuthService
{
    Task<ApiResponse<bool>> SendOTPAsync(SendOTPRequest request);
    Task<ApiResponse<AuthResponse>> LoginAsync(LoginRequest request);
    Task<ApiResponse<AuthResponse>> RegisterAsync(RegisterRequest request);
    Task<ApiResponse<AuthResponse>> SocialLoginAsync(SocialLoginRequest request);
    Task<ApiResponse<bool>> LogoutAsync(long userId, string token);
    string GenerateJWT(User user);
}

public class AuthService : IAuthService
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;
    private readonly INotificationService _notification;

    public AuthService(AppDbContext db, IConfiguration config, INotificationService notification)
    {
        _db = db; _config = config; _notification = notification;
    }

    public async Task<ApiResponse<bool>> SendOTPAsync(SendOTPRequest request)
    {
        // Invalidate previous OTPs
        var prev = await _db.UserOTPs
            .Where(o => o.MobileNo == request.MobileNo && !o.IsUsed && o.Purpose == request.Purpose)
            .ToListAsync();
        prev.ForEach(o => o.IsUsed = true);

        // Generate 6-digit OTP
        var otp = Random.Shared.Next(100000, 999999).ToString();
        _db.UserOTPs.Add(new UserOTP
        {
            MobileNo = request.MobileNo,
            OTPCode = otp,
            Purpose = request.Purpose,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5)
        });
        await _db.SaveChangesAsync();

        // Send via SMS (non-blocking)
        _ = Task.Run(() => _notification.SendSMSAsync(request.MobileNo,
            $"Your OTP for RechargeApp is {otp}. Valid for 5 minutes. Do not share."));

        // In dev/debug mode return OTP in response
        var isDev = _config["Environment"] == "Development";
        return new ApiResponse<bool>(true, isDev ? $"OTP sent: {otp}" : "OTP sent successfully.", true);
    }

    private async Task<bool> VerifyOTPAsync(string mobileNo, string code, OTPPurpose purpose)
    {
        var otp = await _db.UserOTPs
            .Where(o => o.MobileNo == mobileNo && o.OTPCode == code
                && o.Purpose == purpose && !o.IsUsed && o.ExpiresAt > DateTime.UtcNow)
            .FirstOrDefaultAsync();

        if (otp == null) return false;
        otp.IsUsed = true;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<ApiResponse<AuthResponse>> LoginAsync(LoginRequest request)
    {
        if (!await VerifyOTPAsync(request.MobileNo, request.OTPCode, OTPPurpose.Login))
            return new ApiResponse<AuthResponse>(false, "Invalid or expired OTP.");

        var user = await _db.Users.FirstOrDefaultAsync(u => u.MobileNo == request.MobileNo);
        if (user == null)
            return new ApiResponse<AuthResponse>(false, "User not found. Please register.");
        if (!user.IsActive || user.IsBlocked)
            return new ApiResponse<AuthResponse>(false, "Account is blocked or inactive.");

        user.LastLoginAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        var token = GenerateJWT(user);
        return new ApiResponse<AuthResponse>(true, "Login successful.",
            BuildAuthResponse(token, user));
    }

    public async Task<ApiResponse<AuthResponse>> RegisterAsync(RegisterRequest request)
    {
        if (!await VerifyOTPAsync(request.MobileNo, request.OTPCode, OTPPurpose.Register))
            return new ApiResponse<AuthResponse>(false, "Invalid or expired OTP.");

        if (await _db.Users.AnyAsync(u => u.MobileNo == request.MobileNo))
            return new ApiResponse<AuthResponse>(false, "Mobile number already registered.");

        var user = new User
        {
            UserCode = await GenerateUserCodeAsync(),
            FullName = request.FullName,
            MobileNo = request.MobileNo,
            Email = request.Email,
            ReferralCode = GenerateReferralCode(),
            UserType = UserType.User,
            IsActive = true
        };

        // Handle referral
        if (!string.IsNullOrEmpty(request.ReferralCode))
        {
            var referrer = await _db.Users.FirstOrDefaultAsync(u => u.ReferralCode == request.ReferralCode);
            if (referrer != null) user.ReferredBy = referrer.UserId;
        }

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        // Create wallet
        _db.Wallets.Add(new Wallet { UserId = user.UserId });
        await _db.SaveChangesAsync();

        var token = GenerateJWT(user);
        return new ApiResponse<AuthResponse>(true, "Registration successful.",
            BuildAuthResponse(token, user));
    }

    public async Task<ApiResponse<AuthResponse>> SocialLoginAsync(SocialLoginRequest request)
    {
        // Check if social login exists
        var social = await _db.SocialLogins
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.Provider == request.Provider && s.ProviderUserId == request.ProviderUserId);

        User user;
        if (social != null)
        {
            user = social.User;
        }
        else
        {
            // Check by email
            user = await _db.Users.FirstOrDefaultAsync(u => u.Email == request.Email && request.Email != null)
                ?? new User
                {
                    UserCode = await GenerateUserCodeAsync(),
                    FullName = request.FullName ?? "User",
                    MobileNo = request.MobileNo ?? "",
                    Email = request.Email,
                    ReferralCode = GenerateReferralCode(),
                    IsActive = true
                };

            if (user.UserId == 0)
            {
                _db.Users.Add(user);
                await _db.SaveChangesAsync();
                _db.Wallets.Add(new Wallet { UserId = user.UserId });
            }

            _db.SocialLogins.Add(new SocialLogin
            {
                UserId = user.UserId,
                Provider = request.Provider,
                ProviderUserId = request.ProviderUserId,
                AccessToken = request.AccessToken
            });
            await _db.SaveChangesAsync();
        }

        if (!user.IsActive || user.IsBlocked)
            return new ApiResponse<AuthResponse>(false, "Account is blocked.");

        var token = GenerateJWT(user);
        return new ApiResponse<AuthResponse>(true, "Login successful.", BuildAuthResponse(token, user));
    }

    public async Task<ApiResponse<bool>> LogoutAsync(long userId, string token)
    {
        var session = await _db.UserSessions.FirstOrDefaultAsync(s => s.UserId == userId && s.Token == token);
        if (session != null) _db.UserSessions.Remove(session);
        await _db.SaveChangesAsync();
        return new ApiResponse<bool>(true, "Logged out successfully.", true);
    }

    public string GenerateJWT(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim("userId", user.UserId.ToString()),
            new Claim("userCode", user.UserCode),
            new Claim("mobile", user.MobileNo),
            new Claim("userType", user.UserType.ToString()),
            new Claim(ClaimTypes.Role, user.UserType.ToString())
        };

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private async Task<string> GenerateUserCodeAsync()
    {
        var count = await _db.Users.CountAsync();
        return $"USR{(count + 1):D5}";
    }

    private static string GenerateReferralCode()
        => $"REF{Random.Shared.Next(100000, 999999)}";

    private AuthResponse BuildAuthResponse(string token, User user) =>
        new(token, token, DateTime.UtcNow.AddDays(7),
            new UserProfileDto(user.UserId, user.UserCode, user.FullName, user.Email,
                user.MobileNo, user.ProfileImage, user.UserType, user.KYCStatus,
                user.IsActive, user.CreatedAt));
}
