using FFXIGearOptimizer.API.Endpoints;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Data;
using FFXIGearOptimizer.ServiceDefaults;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Add Aspire service defaults
builder.AddServiceDefaults();

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen();

// Single source of truth for all Core/Data registrations (repositories with
// decorators, domain services, state). Do NOT re-register any of them here —
// last-wins would silently bypass decorators or change lifetimes.
builder.Services.AddCoreServices();
builder.Services.AddFileStaticDataSource();
// Saved data (settings, profiles) under <base>/userdata; imports the legacy files once, leaving them in place.
builder.Services.AddFileUserDataStore(UserDataServiceCollectionExtensions.ApiRoot);

builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddEndpointsApiExplorer();

var app = builder.Build();

// Static game data must be in memory before the first request.
await app.Services.LoadStaticDataAsync();

// Map default endpoints (health checks)
app.MapDefaultEndpoints();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Enable Swagger UI (available in all environments for Aspire visibility)
app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "FFXI Gear Optimizer API v1");
    options.RoutePrefix = string.Empty; // Serve at root
});

app.UseHttpsRedirection();

// ============== Map Endpoints ==============

app.MapJobsEndpoints();
app.MapEnemiesEndpoints();
app.MapEquipmentEndpoints();
app.MapCalculatorEndpoints();
app.MapWeaponSkillsEndpoints();
app.MapOptimizationEndpoints();
app.MapBuilderEndpoints();
app.MapDataFilesEndpoints();
app.MapGearSwapEndpoints();

app.Run();

public partial class Program { }
