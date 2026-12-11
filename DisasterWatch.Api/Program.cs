using DisasterWatch.Api.Services;
using DisasterWatch.Api.Services.Interfaces;
using DisasterWatch.Api.Data;
using DisasterWatch.Api.Models;
using DisasterWatch.Api.BackgroundServices;
using DisasterWatch.Api.Hubs;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Angular client configuration.

var clientOrigin =
    (builder.Configuration["Client:BaseUrl"] ??
     "http://localhost:4200")
    .TrimEnd('/');

// CORS configuration.

builder.Services.AddCors(options =>
{
    options.AddPolicy("AngularClient", policy =>
    {
        policy.WithOrigins(clientOrigin)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

builder.Logging.ClearProviders();

builder.Logging.AddConsole();

builder.Services.AddControllers();

// Database.

builder.Services.AddDbContext<DisasterWatchDbContext>(
    options =>
        options.UseSqlite(
            builder.Configuration.GetConnectionString(
                "DefaultConnection")));

// ASP.NET Core Identity.

builder.Services
    .AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;

        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireNonAlphanumeric = true;

        options.SignIn.RequireConfirmedEmail = true;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<DisasterWatchDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

// JWT configuration.

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException(
        "JWT key is missing.");

var jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException(
        "JWT issuer is missing.");

var jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException(
        "JWT audience is missing.");

var signingKey = new SymmetricSecurityKey(
    Convert.FromBase64String(jwtKey));

// JWT authentication.

builder.Services
    .AddAuthentication(
        JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwtIssuer,

                ValidateAudience = true,
                ValidAudience = jwtAudience,

                ValidateIssuerSigningKey = true,
                IssuerSigningKey = signingKey,

                ValidateLifetime = true,

                ClockSkew = TimeSpan.FromMinutes(1)
            };

        // Allows SignalR to receive JWT access tokens.

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken =
                    context.Request.Query["access_token"];

                var requestPath =
                    context.HttpContext.Request.Path;

                if (!string.IsNullOrEmpty(accessToken) &&
                    requestPath.StartsWithSegments(
                        "/hubs/notifications"))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

// Authentication endpoint rate limiting.

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode =
        StatusCodes.Status429TooManyRequests;

    // Password recovery.

    options.AddPolicy(
        "PasswordRecovery",
        context =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey:
                    context.Connection.RemoteIpAddress?
                        .ToString() ?? "unknown",

                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,

                    Window = TimeSpan.FromMinutes(15),

                    QueueLimit = 0,

                    AutoReplenishment = true
                }));

    // Change password.

    options.AddPolicy(
        "PasswordChange",
        context =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey:
                    context.User.FindFirstValue(
                        ClaimTypes.NameIdentifier)
                    ?? context.Connection.RemoteIpAddress?
                        .ToString()
                    ?? "unknown",

                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 5,

                    Window = TimeSpan.FromMinutes(15),

                    QueueLimit = 0,

                    AutoReplenishment = true
                }));

    // Google Sign-In.

    options.AddPolicy(
        "GoogleLogin",
        context =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey:
                    context.Connection.RemoteIpAddress?
                        .ToString() ?? "unknown",

                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 20,

                    Window = TimeSpan.FromMinutes(15),

                    QueueLimit = 0,

                    AutoReplenishment = true
                }));

    options.OnRejected = async (context, cancellationToken) =>
    {
        await context.HttpContext.Response.WriteAsJsonAsync(
            new
            {
                message =
                    "Too many attempts. Please try again later."
            },
            cancellationToken);
    };
});

// Refresh token service.

builder.Services.AddScoped<
    IRefreshTokenService,
    RefreshTokenService>();

// Disaster event services.

builder.Services.AddScoped<
    IDisasterEventService,
    DisasterEventService>();

builder.Services.AddOpenApi();

// USGS.

builder.Services.AddHttpClient<
    IUsgsEarthquakeService,
    UsgsEarthquakeService>();

builder.Services.AddHostedService<
    UsgsEarthquakeBackgroundService>();

// GDACS.

builder.Services.AddHttpClient<
    IGdacsDisasterService,
    GdacsDisasterService>();

builder.Services.AddHostedService<
    GdacsBackgroundService>();

// Saved locations.

builder.Services.AddScoped<
    ISavedLocationService,
    SavedLocationService>();

// Nearby disasters.

builder.Services.AddScoped<
    INearbyDisasterService,
    NearbyDisasterService>();

// Alerts.

builder.Services.AddScoped<
    IAlertService,
    AlertService>();

// SignalR.

builder.Services.AddSignalR();

// NASA EONET.

builder.Services.AddHttpClient<
    INasaEonetService,
    NasaEonetService>();

builder.Services.AddHostedService<
    NasaEonetBackgroundService>();

// Brevo email service.

builder.Services.AddHttpClient<
    IEmailService,
    BrevoEmailService>();

// Disaster alert email notifications.

builder.Services.AddScoped<
    IDisasterAlertEmailService,
    DisasterAlertEmailService>();

var app = builder.Build();

// Centralized exception handling.

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exceptionFeature =
            context.Features
                .Get<IExceptionHandlerFeature>();

        var exception = exceptionFeature?.Error;

        var logger = context.RequestServices
            .GetRequiredService<ILogger<Program>>();

        logger.LogError(
            exception,
            "An unexpected error occurred while processing the request.");

        var statusCode = exception is ArgumentException
            ? StatusCodes.Status400BadRequest
            : StatusCodes.Status500InternalServerError;

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,

            Title =
                statusCode == StatusCodes.Status400BadRequest
                    ? "Invalid request"
                    : "An unexpected error occurred",

            Detail =
                statusCode == StatusCodes.Status400BadRequest
                    ? exception?.Message
                    : "The server encountered an unexpected error.",

            Instance = context.Request.Path
        };

        context.Response.StatusCode = statusCode;

        await context.Response.WriteAsJsonAsync(
            problemDetails);
    });
});

// Require HTTPS outside development.

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();

    app.UseHttpsRedirection();
}

app.UseCors("AngularClient");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Authentication must run before authorization.

app.UseAuthentication();

app.UseAuthorization();

app.UseRateLimiter();

app.MapControllers();

app.MapHub<NotificationHub>(
    "/hubs/notifications");

app.MapGet(
    "/test",
    () => "DisasterWatch API is working!");

app.Run();