using FFXIGearOptimizer.API.Endpoints;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Data;
using FFXIGearOptimizer.ServiceDefaults;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen();

builder.Services.AddCoreServices();
builder.Services.AddFileStaticDataSource();
builder.Services.AddFileUserDataStore(UserDataServiceCollectionExtensions.ApiRoot);

builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddEndpointsApiExplorer();

var app = builder.Build();

await app.Services.LoadStaticDataAsync();

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "FFXI Gear Optimizer API v1");
    options.RoutePrefix = string.Empty;
});

app.UseHttpsRedirection();

app.MapJobsEndpoints();
app.MapEnemiesEndpoints();
app.MapEquipmentEndpoints();
app.MapCalculatorEndpoints();
app.MapWeaponSkillsEndpoints();
app.MapBuilderEndpoints();
app.MapDataFilesEndpoints();
app.MapGearSwapEndpoints();

app.Run();

public partial class Program { }
