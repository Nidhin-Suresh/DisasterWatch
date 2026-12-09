using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using DisasterWatch.Api.Models;
using DisasterWatch.Api.Models.Requests;
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.RateLimiting;

namespace DisasterWatch.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private const string RefreshCookieName =
        "disasterwatch_refresh";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IEmailService _emailService;
    private readonly IRefreshTokenService _refreshTokenService;
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IEmailService emailService,
        IRefreshTokenService refreshTokenService,
        IConfiguration configuration,
        IWebHostEnvironment environment,
        ILogger<AuthController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _emailService = emailService;
        _refreshTokenService = refreshTokenService;
        _configuration = configuration;
        _environment = environment;
        _logger = logger;
    }

    // REGISTER

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(
        RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        var existingUser =
            await _userManager.FindByEmailAsync(email);

        if (existingUser != null)
        {
            return BadRequest(new
            {
                message =
                    "An account with this email address already exists."
            });
        }

        var user = new ApplicationUser
        {
            FullName = request.FullName.Trim(),
            UserName = email,
            Email = email,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(
            user,
            request.Password);

        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                message = "Registration failed.",
                errors = result.Errors.Select(
                    error => error.Description)
            });
        }

        try
        {
            await SendVerificationEmailAsync(
                user,
                cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Verification email could not be sent for user {UserId}.",
                user.Id);

            return StatusCode(500, new
            {
                message =
                    "Your account was created, but the verification email could not be sent. Please try again later using the resend verification option."
            });
        }

        return Ok(new
        {
            message =
                "Registration successful. Please check your email to verify your account."
        });
    }

    // VERIFY EMAIL

    [AllowAnonymous]
    [HttpPost("verify-email")]
    public async Task<IActionResult> VerifyEmail(
        VerifyEmailRequest request)
    {
        var user = await _userManager.FindByIdAsync(
            request.UserId);

        if (user == null)
        {
            return BadRequest(new
            {
                message = "Invalid email verification request."
            });
        }

        if (user.EmailConfirmed)
        {
            return Ok(new
            {
                message =
                    "Your email address has already been verified."
            });
        }

        try
        {
            var token = request.Token
                .Replace('-', '+')
                .Replace('_', '/');

            switch (token.Length % 4)
            {
                case 2:
                    token += "==";
                    break;

                case 3:
                    token += "=";
                    break;
            }

            var decodedToken = Encoding.UTF8.GetString(
                Convert.FromBase64String(token));

            var result = await _userManager.ConfirmEmailAsync(
                user,
                decodedToken);

            if (!result.Succeeded)
            {
                return BadRequest(new
                {
                    message =
                        "Email verification failed. The link may have expired or already been used."
                });
            }

            return Ok(new
            {
                message =
                    "Your email address has been successfully verified. You can now log in."
            });
        }
        catch (FormatException)
        {
            return BadRequest(new
            {
                message = "Invalid email verification token."
            });
        }
    }

    // RESEND VERIFICATION

    [AllowAnonymous]
    [HttpPost("resend-verification")]
    public async Task<IActionResult> ResendVerification(
        ResendVerificationRequest request,
        CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        var genericResponse = new
        {
            message =
                "If an unverified account exists for this email address, a verification email will be sent."
        };

        var user = await _userManager.FindByEmailAsync(email);

        if (user == null ||
            user.EmailConfirmed ||
            !user.IsActive)
        {
            return Ok(genericResponse);
        }

        try
        {
            await SendVerificationEmailAsync(
                user,
                cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Resend verification email failed for user {UserId}.",
                user.Id);
        }

        return Ok(genericResponse);
    }

    // LOGIN

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsTrustedClientOrigin())
        {
            return StatusCode(403, new
            {
                message = "Untrusted request origin."
            });
        }

        var email = request.Email.Trim().ToLowerInvariant();

        var user = await _userManager.FindByEmailAsync(email);

        if (user == null || !user.IsActive)
        {
            return Unauthorized(new
            {
                message = "Invalid email or password."
            });
        }

        if (!user.EmailConfirmed)
        {
            return Unauthorized(new
            {
                message =
                    "Please verify your email address before logging in."
            });
        }

        var passwordResult =
            await _signInManager.CheckPasswordSignInAsync(
                user,
                request.Password,
                lockoutOnFailure: true);

        if (!passwordResult.Succeeded)
        {
            return Unauthorized(new
            {
                message = passwordResult.IsLockedOut
                    ? "Your account is temporarily locked. Please try again later."
                    : "Invalid email or password."
            });
        }

        // Revoke an existing browser session before
        // replacing it with a new one.
        if (Request.Cookies.TryGetValue(
            RefreshCookieName,
            out var previousToken))
        {
            await _refreshTokenService.RevokeAsync(
                previousToken,
                cancellationToken);
        }

        var session = await _refreshTokenService.CreateAsync(
            user,
            cancellationToken);

        SetRefreshCookie(session);

        return CreateAuthenticationResponse(
            user,
            "Login successful.");
    }

    // REFRESH ACCESS TOKEN

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(
        CancellationToken cancellationToken)
    {
        if (!IsTrustedClientOrigin())
        {
            return StatusCode(403, new
            {
                message = "Untrusted request origin."
            });
        }

        if (!Request.Cookies.TryGetValue(
            RefreshCookieName,
            out var refreshToken))
        {
            return Unauthorized(new
            {
                message = "No active session was found."
            });
        }

        var session = await _refreshTokenService.RotateAsync(
            refreshToken,
            cancellationToken);

        if (session == null)
        {
            ClearRefreshCookie();

            return Unauthorized(new
            {
                message =
                    "Your session has expired. Please log in again."
            });
        }

        SetRefreshCookie(session);

        return CreateAuthenticationResponse(
            session.User,
            "Session refreshed successfully.");
    }

    // LOGOUT

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(
        CancellationToken cancellationToken)
    {
        if (!IsTrustedClientOrigin())
        {
            return StatusCode(403, new
            {
                message = "Untrusted request origin."
            });
        }

        if (Request.Cookies.TryGetValue(
            RefreshCookieName,
            out var refreshToken))
        {
            await _refreshTokenService.RevokeAsync(
                refreshToken,
                cancellationToken);
        }

        ClearRefreshCookie();

        Response.Headers["Cache-Control"] = "no-store";

        return Ok(new
        {
            message = "Logged out successfully."
        });
    }

    // FORGOT PASSWORD

[AllowAnonymous]
[EnableRateLimiting("PasswordRecovery")]
[HttpPost("forgot-password")]
public async Task<IActionResult> ForgotPassword(
    ForgotPasswordRequest request,
    CancellationToken cancellationToken)
{
    Response.Headers["Cache-Control"] = "no-store";

    var genericResponse = new
    {
        message =
            "If an eligible account exists for this email address, a password reset link will be sent."
    };

    var email = request.Email.Trim().ToLowerInvariant();

    var user = await _userManager.FindByEmailAsync(email);

    if (user == null ||
        !user.IsActive ||
        !user.EmailConfirmed ||
        !await _userManager.HasPasswordAsync(user))
    {
        return Ok(genericResponse);
    }

    try
    {
        await SendPasswordResetEmailAsync(
            user,
            cancellationToken);
    }
    catch (Exception exception)
    {
        _logger.LogError(
            exception,
            "Password reset email could not be sent for user {UserId}.",
            user.Id);
    }

    return Ok(genericResponse);
}

// RESET PASSWORD

[AllowAnonymous]
[EnableRateLimiting("PasswordRecovery")]
[HttpPost("reset-password")]
public async Task<IActionResult> ResetPassword(
    ResetPasswordRequest request,
    CancellationToken cancellationToken)
{
    Response.Headers["Cache-Control"] = "no-store";

    var user = await _userManager.FindByIdAsync(
        request.UserId);

    if (user == null ||
        !user.IsActive ||
        !user.EmailConfirmed ||
        !await _userManager.HasPasswordAsync(user))
    {
        return BadRequest(new
        {
            message =
                "The password reset link is invalid or has expired."
        });
    }

    string decodedToken;

    try
    {
        decodedToken = Encoding.UTF8.GetString(
            WebEncoders.Base64UrlDecode(request.Token));
    }
    catch (FormatException)
    {
        return BadRequest(new
        {
            message =
                "The password reset link is invalid or has expired."
        });
    }

    var result = await _userManager.ResetPasswordAsync(
        user,
        decodedToken,
        request.NewPassword);

    if (!result.Succeeded)
    {
        if (result.Errors.Any(
            error => error.Code == "InvalidToken"))
        {
            return BadRequest(new
            {
                message =
                    "The password reset link is invalid or has expired."
            });
        }

        return BadRequest(new
        {
            message = "Password reset failed.",

            errors = result.Errors.Select(
                error => error.Description)
        });
    }

    await RevokePasswordSessionsAsync(
        user.Id,
        cancellationToken);

    _logger.LogInformation(
        "Password successfully reset for user {UserId}.",
        user.Id);

    return Ok(new
    {
        message =
            "Your password has been successfully reset. Please log in with your new password."
    });
}

// CHANGE PASSWORD

[Authorize]
[EnableRateLimiting("PasswordChange")]
[HttpPost("change-password")]
public async Task<IActionResult> ChangePassword(
    ChangePasswordRequest request,
    CancellationToken cancellationToken)
{
    Response.Headers["Cache-Control"] = "no-store";

    if (!IsTrustedClientOrigin())
    {
        return StatusCode(403, new
        {
            message = "Untrusted request origin."
        });
    }

    var userId =
        User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? User.FindFirstValue("sub");

    if (string.IsNullOrWhiteSpace(userId))
    {
        return Unauthorized();
    }

    var user = await _userManager.FindByIdAsync(userId);

    if (user == null ||
        !user.IsActive ||
        !user.EmailConfirmed)
    {
        return Unauthorized();
    }

    if (!await _userManager.HasPasswordAsync(user))
    {
        return BadRequest(new
        {
            message =
                "This account does not have a password configured."
        });
    }

    if (request.CurrentPassword == request.NewPassword)
    {
        return BadRequest(new
        {
            message =
                "Your new password must be different from your current password."
        });
    }

    var result = await _userManager.ChangePasswordAsync(
        user,
        request.CurrentPassword,
        request.NewPassword);

    if (!result.Succeeded)
    {
        return BadRequest(new
        {
            message = "Unable to change your password.",

            errors = result.Errors.Select(
                error => error.Description)
        });
    }

    await RevokePasswordSessionsAsync(
        user.Id,
        cancellationToken);

    ClearRefreshCookie();

    _logger.LogInformation(
        "Password successfully changed for user {UserId}.",
        user.Id);

    return Ok(new
    {
        message =
            "Your password has been successfully changed. Please log in again."
    });
}

    // REVOKE PASSWORD SESSIONS

    private async Task RevokePasswordSessionsAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _refreshTokenService.RevokeAllForUserAsync(
                userId,
                cancellationToken);
        }
        catch (Exception exception)
        {
            // Identity has already updated the security stamp.
            // Existing refresh tokens will fail stamp validation.

            _logger.LogError(
                exception,
                "Unable to explicitly revoke refresh sessions for user {UserId}.",
                userId);
        }
    }

    // AUTHENTICATION RESPONSE

    private IActionResult CreateAuthenticationResponse(
        ApplicationUser user,
        string message)
    {
        var accessTokenMinutes = _configuration.GetValue(
            "Jwt:AccessTokenMinutes", 15);

        var expiresAt = DateTime.UtcNow.AddMinutes(
            accessTokenMinutes);

        var accessToken = GenerateJwtToken(
            user,
            expiresAt);

        Response.Headers["Cache-Control"] = "no-store";

        return Ok(new
        {
            message,
            accessToken,
            tokenType = "Bearer",
            expiresAt,
            user = new
            {
                id = user.Id,
                fullName = user.FullName,
                email = user.Email
            }
        });
    }

    // JWT GENERATION

    private string GenerateJwtToken(
        ApplicationUser user,
        DateTime expiresAt)
    {
        var jwtKey = _configuration["Jwt:Key"]
            ?? throw new InvalidOperationException(
                "JWT key is missing.");

        var jwtIssuer = _configuration["Jwt:Issuer"]
            ?? throw new InvalidOperationException(
                "JWT issuer is missing.");

        var jwtAudience = _configuration["Jwt:Audience"]
            ?? throw new InvalidOperationException(
                "JWT audience is missing.");

        var signingKey = new SymmetricSecurityKey(
            Convert.FromBase64String(jwtKey));

        var credentials = new SigningCredentials(
            signingKey,
            SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),

            new(JwtRegisteredClaimNames.Sub, user.Id),

            new(ClaimTypes.Name, user.FullName),

            new(JwtRegisteredClaimNames.Email, user.Email!),

            new(
                JwtRegisteredClaimNames.Jti,
                Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: jwtIssuer,
            audience: jwtAudience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAt,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler()
            .WriteToken(token);
    }

    // REFRESH COOKIE

    private CookieOptions CreateCookieOptions()
    {
        return new CookieOptions
        {
            HttpOnly = true,

            Secure =
                !_environment.IsDevelopment() ||
                Request.IsHttps,

            SameSite = SameSiteMode.Strict,

            Path = "/api/Auth",

            IsEssential = true
        };
    }

    private void SetRefreshCookie(
        RefreshSession session)
    {
        var options = CreateCookieOptions();

        options.Expires = new DateTimeOffset(
            session.ExpiresAt);

        Response.Cookies.Append(
            RefreshCookieName,
            session.Token,
            options);
    }

    private void ClearRefreshCookie()
    {
        Response.Cookies.Delete(
            RefreshCookieName,
            CreateCookieOptions());
    }

    // CSRF PROTECTION

    private bool IsTrustedClientOrigin()
    {
        var expectedOrigin =
            (_configuration["Client:BaseUrl"] ??
             "http://localhost:4200")
            .TrimEnd('/');

        var requestOrigin =
            Request.Headers["Origin"].ToString();

        return !string.IsNullOrWhiteSpace(requestOrigin) &&
            string.Equals(
                requestOrigin,
                expectedOrigin,
                StringComparison.OrdinalIgnoreCase);
    }

        // PASSWORD RESET EMAIL

private async Task SendPasswordResetEmailAsync(
    ApplicationUser user,
    CancellationToken cancellationToken)
{
    var identityToken =
        await _userManager
            .GeneratePasswordResetTokenAsync(user);

    var encodedToken = WebEncoders.Base64UrlEncode(
        Encoding.UTF8.GetBytes(identityToken));

    var clientBaseUrl =
        _configuration["Client:BaseUrl"] ??
        "http://localhost:4200";

    var resetUrl =
        $"{clientBaseUrl.TrimEnd('/')}/reset-password" +
        $"?userId={Uri.EscapeDataString(user.Id)}" +
        $"&token={Uri.EscapeDataString(encodedToken)}";

    var safeName =
        HtmlEncoder.Default.Encode(user.FullName);

    var safeUrl =
        HtmlEncoder.Default.Encode(resetUrl);

    var htmlContent = $"""
        <div style="font-family: Arial, sans-serif;
                    max-width: 600px;
                    margin: auto;
                    color: #1e293b;">

            <h2 style="color: #172554;">
                Reset your DisasterWatch password
            </h2>

            <p>Hello {safeName},</p>

            <p>
                We received a request to reset the password
                for your DisasterWatch account.
            </p>

            <p>
                Click the button below to create a new password.
            </p>

            <p style="margin: 28px 0;">
                <a href="{safeUrl}"
                   style="display: inline-block;
                          padding: 12px 24px;
                          background-color: #2563eb;
                          color: white;
                          text-decoration: none;
                          border-radius: 6px;">
                    Reset Password
                </a>
            </p>

            <p>
                This link is time-limited and can no longer
                be used after a successful password reset.
            </p>

            <p>
                If you did not request a password reset,
                you can safely ignore this email.
                Your password will remain unchanged.
            </p>

            <hr style="border: none;
                       border-top: 1px solid #e2e8f0;
                       margin: 24px 0;">

            <p style="color: #64748b; font-size: 13px;">
                Regards,<br/>
                DisasterWatch Team
            </p>
        </div>
        """;

    var textContent = $"""
        Hello {user.FullName},

        We received a request to reset your
        DisasterWatch password.

        Reset your password using the following link:

        {resetUrl}

        If you did not request this, ignore this email.

        Regards,
        DisasterWatch Team
        """;

    await _emailService.SendEmailAsync(
        user.Email!,
        user.FullName,
        "Reset your DisasterWatch password",
        htmlContent,
        textContent,
        cancellationToken);
}

    // VERIFICATION EMAIL

    private async Task SendVerificationEmailAsync(
        ApplicationUser user,
        CancellationToken cancellationToken)
    {
        var identityToken =
            await _userManager
                .GenerateEmailConfirmationTokenAsync(user);

        var encodedToken = Convert.ToBase64String(
                Encoding.UTF8.GetBytes(identityToken))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        var clientBaseUrl =
            _configuration["Client:BaseUrl"] ??
            "http://localhost:4200";

        var verificationUrl =
            $"{clientBaseUrl.TrimEnd('/')}/verify-email" +
            $"?userId={Uri.EscapeDataString(user.Id)}" +
            $"&token={Uri.EscapeDataString(encodedToken)}";

        var safeName =
            HtmlEncoder.Default.Encode(user.FullName);

        var safeUrl =
            HtmlEncoder.Default.Encode(verificationUrl);

        var htmlContent = $"""
            <div style="font-family: Arial, sans-serif; max-width: 600px; margin: auto;">
                <h2>Welcome to DisasterWatch!</h2>

                <p>Hello {safeName},</p>

                <p>Thank you for registering with DisasterWatch.</p>

                <p>Please verify your email address by clicking the button below:</p>

                <p>
                    <a href="{safeUrl}"
                       style="display: inline-block;
                              padding: 12px 24px;
                              background-color: #2563eb;
                              color: white;
                              text-decoration: none;
                              border-radius: 6px;">
                        Verify Email
                    </a>
                </p>

                <p>If you did not create this account, you can ignore this email.</p>

                <p>Regards,<br/>DisasterWatch Team</p>
            </div>
            """;

        await _emailService.SendEmailAsync(
            user.Email!,
            user.FullName,
            "Verify your DisasterWatch account",
            htmlContent,
            cancellationToken: cancellationToken);
    }
}