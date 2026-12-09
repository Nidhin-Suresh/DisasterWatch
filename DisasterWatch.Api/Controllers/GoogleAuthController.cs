using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using DisasterWatch.Api.Data;
using DisasterWatch.Api.Models;
using DisasterWatch.Api.Models.Requests;
using DisasterWatch.Api.Services.Interfaces;
using Google.Apis.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;

namespace DisasterWatch.Api.Controllers;

[ApiController]
[Route("api/Auth")]
public class GoogleAuthController : ControllerBase
{
    private const string GoogleProvider = "Google";

    private const string RefreshCookieName =
        "disasterwatch_refresh";

    private readonly UserManager<ApplicationUser> _userManager;

    private readonly IRefreshTokenService _refreshTokenService;

    private readonly DisasterWatchDbContext _context;

    private readonly IConfiguration _configuration;

    private readonly IWebHostEnvironment _environment;

    private readonly ILogger<GoogleAuthController> _logger;

    public GoogleAuthController(
        UserManager<ApplicationUser> userManager,
        IRefreshTokenService refreshTokenService,
        DisasterWatchDbContext context,
        IConfiguration configuration,
        IWebHostEnvironment environment,
        ILogger<GoogleAuthController> logger)
    {
        _userManager = userManager;

        _refreshTokenService = refreshTokenService;

        _context = context;

        _configuration = configuration;

        _environment = environment;

        _logger = logger;
    }

    // GOOGLE LOGIN

    [AllowAnonymous]
    [EnableRateLimiting("GoogleLogin")]
    [HttpPost("google-login")]
    public async Task<IActionResult> GoogleLogin(
        GoogleLoginRequest request,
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

        var clientId =
            _configuration["Google:ClientId"]?.Trim();

        if (string.IsNullOrWhiteSpace(clientId))
        {
            _logger.LogError(
                "Google Client ID has not been configured.");

            return StatusCode(503, new
            {
                message =
                    "Google Sign-In is currently unavailable."
            });
        }

        GoogleJsonWebSignature.Payload payload;

        try
        {
            var validationSettings =
                new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = new[] { clientId }
                };

            payload =
                await GoogleJsonWebSignature.ValidateAsync(
                    request.Credential,
                    validationSettings);
        }
        catch (InvalidJwtException)
        {
            return Unauthorized(new
            {
                message =
                    "Google authentication failed. Please try again."
            });
        }

        // Validate the Google identity.

        if (string.IsNullOrWhiteSpace(payload.Subject) ||
            string.IsNullOrWhiteSpace(payload.Email) ||
            !payload.EmailVerified)
        {
            return Unauthorized(new
            {
                message =
                    "A verified Google email address is required."
            });
        }

        var email =
            payload.Email.Trim().ToLowerInvariant();

        // Google is authoritative for Gmail and
        // managed Google Workspace email addresses.

        var isGoogleManagedEmail =
            email.EndsWith(
                "@gmail.com",
                StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrWhiteSpace(
                payload.HostedDomain);

        // Find an account using Google's unique
        // account identifier, not the email address.

        var user = await _userManager.FindByLoginAsync(
            GoogleProvider,
            payload.Subject);

        if (user == null)
        {
            // Do not automatically link accounts
            // using matching email addresses.

            var existingUser =
                await _userManager.FindByEmailAsync(email);

            if (existingUser != null)
            {
                return Conflict(new
                {
                    message =
                        "An account with this email address already exists. Please sign in using your existing authentication method."
                });
            }

            // Do not automatically confirm ownership
            // of third-party email addresses.

            if (!isGoogleManagedEmail)
            {
                return BadRequest(new
                {
                    message =
                        "Please use a Gmail or Google Workspace account, or register using your email address."
                });
            }

            // Create a new Google-based account.

            var fullName =
                string.IsNullOrWhiteSpace(payload.Name)
                    ? email.Split('@')[0]
                    : payload.Name.Trim();

            user = new ApplicationUser
            {
                FullName = fullName,

                UserName = email,

                Email = email,

                EmailConfirmed = true,

                IsActive = true,

                LockoutEnabled = true,

                CreatedAt = DateTime.UtcNow
            };

            // Create the user and external login
            // within the same database transaction.

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    cancellationToken);

            var createResult =
                await _userManager.CreateAsync(user);

            if (!createResult.Succeeded)
            {
                await transaction.RollbackAsync(
                    cancellationToken);

                _logger.LogWarning(
                    "Google account creation failed. Identity error codes: {ErrorCodes}",
                    string.Join(
                        ", ",
                        createResult.Errors.Select(
                            error => error.Code)));

                return BadRequest(new
                {
                    message =
                        "Unable to create your Google account. Please try again."
                });
            }

            var loginInfo = new UserLoginInfo(
                GoogleProvider,
                payload.Subject,
                GoogleProvider);

            var loginResult =
                await _userManager.AddLoginAsync(
                    user,
                    loginInfo);

            if (!loginResult.Succeeded)
            {
                await transaction.RollbackAsync(
                    cancellationToken);

                _logger.LogWarning(
                    "Unable to associate Google login with user {UserId}.",
                    user.Id);

                return BadRequest(new
                {
                    message =
                        "Unable to configure Google Sign-In. Please try again."
                });
            }

            await transaction.CommitAsync(
                cancellationToken);

            _logger.LogInformation(
                "Google account created for user {UserId}.",
                user.Id);
        }

        // Validate the DisasterWatch account.

        if (!user.IsActive || !user.EmailConfirmed)
        {
            return Unauthorized(new
            {
                message =
                    "This account is unavailable."
            });
        }

        if (_userManager.SupportsUserLockout &&
            await _userManager.IsLockedOutAsync(user))
        {
            return Unauthorized(new
            {
                message =
                    "Your account is temporarily locked. Please try again later."
            });
        }

        // Revoke any existing browser refresh session.

        if (Request.Cookies.TryGetValue(
            RefreshCookieName,
            out var previousToken))
        {
            await _refreshTokenService.RevokeAsync(
                previousToken,
                cancellationToken);
        }

        // Create the DisasterWatch refresh session.

        var session =
            await _refreshTokenService.CreateAsync(
                user,
                cancellationToken);

        SetRefreshCookie(session);

        _logger.LogInformation(
            "Google login successful for user {UserId}.",
            user.Id);

        return CreateAuthenticationResponse(user);
    }

    // AUTHENTICATION RESPONSE

    private IActionResult CreateAuthenticationResponse(
        ApplicationUser user)
    {
        var accessTokenMinutes =
            _configuration.GetValue(
                "Jwt:AccessTokenMinutes",
                15);

        var expiresAt =
            DateTime.UtcNow.AddMinutes(
                accessTokenMinutes);

        var accessToken =
            GenerateJwtToken(
                user,
                expiresAt);

        Response.Headers["Cache-Control"] = "no-store";

        return Ok(new
        {
            message = "Google login successful.",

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
        var jwtKey =
            _configuration["Jwt:Key"]
            ?? throw new InvalidOperationException(
                "JWT key is missing.");

        var jwtIssuer =
            _configuration["Jwt:Issuer"]
            ?? throw new InvalidOperationException(
                "JWT issuer is missing.");

        var jwtAudience =
            _configuration["Jwt:Audience"]
            ?? throw new InvalidOperationException(
                "JWT audience is missing.");

        var signingKey =
            new SymmetricSecurityKey(
                Convert.FromBase64String(jwtKey));

        var credentials =
            new SigningCredentials(
                signingKey,
                SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(
                ClaimTypes.NameIdentifier,
                user.Id),

            new(
                JwtRegisteredClaimNames.Sub,
                user.Id),

            new(
                ClaimTypes.Name,
                user.FullName),

            new(
                JwtRegisteredClaimNames.Email,
                user.Email!),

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

    private void SetRefreshCookie(
        RefreshSession session)
    {
        var options = new CookieOptions
        {
            HttpOnly = true,

            Secure =
                !_environment.IsDevelopment() ||
                Request.IsHttps,

            SameSite = SameSiteMode.Strict,

            Path = "/api/Auth",

            IsEssential = true,

            Expires = new DateTimeOffset(
                session.ExpiresAt)
        };

        Response.Cookies.Append(
            RefreshCookieName,
            session.Token,
            options);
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

        return
            !string.IsNullOrWhiteSpace(requestOrigin) &&
            string.Equals(
                requestOrigin,
                expectedOrigin,
                StringComparison.OrdinalIgnoreCase);
    }
}