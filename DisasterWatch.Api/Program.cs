using DisasterWatch.Api.Services;
using DisasterWatch.Api.Services.Interfaces;
using DisasterWatch.Api.Data;
using Microsoft.EntityFrameworkCore;
using DisasterWatch.Api.BackgroundServices;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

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

builder.Services.AddScoped<ISavedLocationService, SavedLocationService>();

builder.Services.AddScoped<
    INearbyDisasterService,
    NearbyDisasterService>();

builder.Services.AddScoped<IAlertService, AlertService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

//app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.MapGet("/test", () => "DisasterWatch API is working!");

app.Run();
