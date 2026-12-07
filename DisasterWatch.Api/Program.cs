
using DisasterWatch.Api.Services;
using DisasterWatch.Api.Services.Interfaces;
using DisasterWatch.Api.Data;
using Microsoft.EntityFrameworkCore;
using DisasterWatch.Api.BackgroundServices;
using DisasterWatch.Api.Hubs;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddPolicy("AngularClient", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

builder.Logging.ClearProviders();
builder.Logging.AddConsole();

builder.Services.AddControllers();

builder.Services.AddDbContext<DisasterWatchDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<
    IDisasterEventService,
    DisasterEventService>();

builder.Services.AddOpenApi();

builder.Services.AddHttpClient<
    IUsgsEarthquakeService,
    UsgsEarthquakeService>();

builder.Services.AddHostedService<UsgsEarthquakeBackgroundService>();

builder.Services.AddHttpClient<
    IGdacsDisasterService,
    GdacsDisasterService>();

builder.Services.AddHostedService<GdacsBackgroundService>();

builder.Services.AddScoped<
    ISavedLocationService,
    SavedLocationService>();

builder.Services.AddScoped<
    INearbyDisasterService,
    NearbyDisasterService>();

builder.Services.AddScoped<
    IAlertService,
    AlertService>();

builder.Services.AddSignalR();

builder.Services.AddHttpClient<
    INasaEonetService,
    NasaEonetService>();

builder.Services.AddHostedService<NasaEonetBackgroundService>();

var app = builder.Build();

// Centralized exception handling.
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exceptionFeature =
            context.Features.Get<IExceptionHandlerFeature>();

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
            Title = statusCode == StatusCodes.Status400BadRequest
                ? "Invalid request"
                : "An unexpected error occurred",
            Detail = statusCode == StatusCodes.Status400BadRequest
                ? exception?.Message
                : "The server encountered an unexpected error.",
            Instance = context.Request.Path
        };

        context.Response.StatusCode = statusCode;

        await context.Response.WriteAsJsonAsync(problemDetails);
    });
});

app.UseCors("AngularClient");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.MapHub<NotificationHub>("/hubs/notifications");

app.MapGet("/test", () => "DisasterWatch API is working!");

app.Run();
