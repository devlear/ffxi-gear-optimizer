using FFXIGearOptimizer.Core.GearSwap.Models;
using FFXIGearOptimizer.Core.GearSwap.Services;
using FFXIGearOptimizer.Core.Settings;

namespace FFXIGearOptimizer.API.Endpoints;

public static class GearSwapEndpoint
{
    public static void MapGearSwapEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/gearswap").WithTags("GearSwap");
        group.MapGet("/settings", GetSettings);
        group.MapPut("/settings", SaveSettings);
        group.MapGet("/files", GetFiles);
        group.MapGet("/file", GetFile);
        group.MapPost("/parse-content", ParseContent).Accepts<string>("text/plain");
    }

    private static async Task<IResult> GetSettings(AppSettingsService settings)
    {
        var folder = await settings.GetGearSwapFolderAsync();
        return Results.Ok(new { folder });
    }

    private static async Task<IResult> SaveSettings(GearSwapSettingsRequest req, AppSettingsService settings)
    {
        if (!Directory.Exists(req.Folder))
            return Results.BadRequest("Folder not found.");
        await settings.SetGearSwapFolderAsync(req.Folder);
        return Results.Ok();
    }

    private static async Task<IResult> GetFiles(AppSettingsService settings, string? folder = null)
    {
        var resolvedFolder = !string.IsNullOrEmpty(folder) ? folder : await settings.GetGearSwapFolderAsync();
        if (string.IsNullOrEmpty(resolvedFolder) || !Directory.Exists(resolvedFolder))
            return Results.Ok(Array.Empty<string>());

        var files = Directory.GetFiles(resolvedFolder, "*.lua")
            .Select(Path.GetFileName)
            .Where(f => f != null)
            .OrderBy(f => f)
            .ToList();

        return Results.Ok(files);
    }

    private static async Task<IResult> GetFile(
        string path, AppSettingsService settings, GearSwapParser parser, GearSwapImportService importService,
        string? folder = null)
    {
        var resolvedFolder = !string.IsNullOrEmpty(folder) ? folder : await settings.GetGearSwapFolderAsync();
        if (string.IsNullOrEmpty(resolvedFolder))
            return Results.BadRequest("No GearSwap folder configured.");

        var fullPath = Path.GetFullPath(Path.Combine(resolvedFolder, path));
        var normalizedFolder = Path.GetFullPath(resolvedFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        if (!fullPath.StartsWith(normalizedFolder, StringComparison.OrdinalIgnoreCase))
            return Results.Forbid();
        if (!File.Exists(fullPath))
            return Results.NotFound();

        try
        {
            var file = parser.Parse(fullPath);
            await importService.ResolveStatsAsync(file);
            return Results.Ok(file);
        }
        catch (Exception ex)
        {
            return Results.Problem($"Failed to parse file: {ex.Message}");
        }
    }

    private static async Task<IResult> ParseContent(
        HttpRequest request, string? fileName, GearSwapParser parser, GearSwapImportService importService)
    {
        using var reader = new StreamReader(request.Body);
        var content = await reader.ReadToEndAsync();

        if (string.IsNullOrWhiteSpace(content))
            return Results.BadRequest("Content is required.");

        try
        {
            var name = string.IsNullOrWhiteSpace(fileName) ? "pasted" : fileName;
            var file = parser.ParseContent(content, Path.GetFileNameWithoutExtension(name));
            await importService.ResolveStatsAsync(file);
            return Results.Ok(file);
        }
        catch (Exception ex)
        {
            return Results.Problem($"Failed to parse content: {ex.Message}");
        }
    }
}

public record GearSwapSettingsRequest(string Folder);
