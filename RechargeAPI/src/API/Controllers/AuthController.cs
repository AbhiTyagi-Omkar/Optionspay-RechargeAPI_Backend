using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RechargeAPI.Application.DTOs;
using RechargeAPI.Application.Services;

namespace RechargeAPI.API.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;
    public AuthController(IAuthService auth) => _auth = auth;

    /// <summary>Send OTP to mobile number</summary>
    [HttpPost("send-otp")]
    public async Task<IActionResult> SendOTP([FromBody] SendOTPRequest request)
        => Ok(await _auth.SendOTPAsync(request));

    /// <summary>Login with OTP</summary>
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
        => Ok(await _auth.LoginAsync(request));

    /// <summary>Register new user</summary>
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        => Ok(await _auth.RegisterAsync(request));

    /// <summary>Social login (Google/Facebook)</summary>
    [HttpPost("social-login")]
    public async Task<IActionResult> SocialLogin([FromBody] SocialLoginRequest request)
        => Ok(await _auth.SocialLoginAsync(request));

    /// <summary>Logout current session</summary>
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        var userId = long.Parse(User.FindFirst("userId")!.Value);
        var token = Request.Headers.Authorization.ToString().Replace("Bearer ", "");
        return Ok(await _auth.LogoutAsync(userId, token));
    }
}
