using DisasterWatch.Api.Services;
using DisasterWatch.Api.Services.Interfaces;
using DisasterWatch.Api.Data;
using Microsoft.EntityFrameworkCore;
using DisasterWatch.Api.BackgroundServices;
using DisasterWatch.Api.Hubs;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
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
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddHttpClient<
    IUsgsEarthquakeService,
    UsgsEarthquakeService>();

builder.Services.AddHostedService<UsgsEarthquakeBackgroundService>();

builder.Services.AddHttpClient<IGdacsDisasterService, GdacsDisasterService>();

builder.Services.AddHostedService<GdacsBackgroundService>();

builder.Services.AddScoped<ISavedLocationService, SavedLocationService>();

builder.Services.AddScoped<
    INearbyDisasterService,
    NearbyDisasterService>();

builder.Services.AddScoped<IAlertService, AlertService>();

builder.Services.AddSignalR();

builder.Services.AddHttpClient<INasaEonetService, NasaEonetService>();

builder.Services.AddHostedService<NasaEonetBackgroundService>();


var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseCors("AngularClient");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

//app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.MapHub<NotificationHub>("/hubs/notifications");

app.MapGet("/test", () => "DisasterWatch API is working!");

app.Run();
