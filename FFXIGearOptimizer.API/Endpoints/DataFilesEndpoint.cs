using System.Text.Json;

namespace FFXIGearOptimizer.API.Endpoints;

public static class DataFilesEndpoint
{
    public static void MapDataFilesEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/datafiles").WithTags("DataFiles");

        group.MapGet("/", GetFiles)
            .WithName("GetDataFiles")
            .WithDescription("List named data files configured in application settings.");

        group.MapGet("/{key}", GetFileContent)
            .WithName("GetDataFileContent")
            .WithDescription("Get the JSON content of the configured data file by key.");

        group.MapPut("/{key}", SaveFileContent)
            .WithName("SaveDataFileContent")
            .WithDescription("Overwrite the configured data file with the provided JSON array body.");
    }

    private static IResult GetFiles(IConfiguration config)
    {
        var section = config.GetSection("DataPaths");
        if (!section.Exists()) return Results.Ok(Array.Empty<object>());

        var entries = section.GetChildren()
            .Select(c => new { Key = c.Key, Path = c.Value })
            .ToList();

        return Results.Ok(entries);
    }

    private static IResult GetFileContent(string key, IConfiguration config)
    {
        var path = GetPathForKey(key, config);
        if (path == null) return Results.NotFound();
        if (!File.Exists(path)) return Results.NotFound();

        try
        {
            var text = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement.Clone();
            return Results.Json(root);
        }
        catch (JsonException)
        {
            // Return raw text if not valid JSON
            var text = File.ReadAllText(path);
            return Results.Text(text, "application/json");
        }
    }

    private static async Task<IResult> SaveFileContent(string key, HttpRequest request, IConfiguration config)
    {
        var path = GetPathForKey(key, config);
        if (path == null) return Results.NotFound();

        using var reader = new StreamReader(request.Body);
        var body = await reader.ReadToEndAsync();

        // Validate JSON (expect array)
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return Results.BadRequest("Expected a JSON array as the request body.");
            }

            // Write pretty JSON back
            var options = new JsonSerializerOptions { WriteIndented = true };
            var parsed = JsonSerializer.Deserialize<JsonElement>(body);
            var serialized = JsonSerializer.Serialize(parsed, options);
            File.WriteAllText(path, serialized);

            return Results.Ok();
        }
        catch (JsonException ex)
        {
            return Results.BadRequest($"Invalid JSON: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Results.Problem(ex.Message);
        }
    }

    private static string? GetPathForKey(string key, IConfiguration config)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        var section = config.GetSection("DataPaths");
        if (!section.Exists()) return null;
        var matching = section.GetChildren()
            .FirstOrDefault(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase));
        return matching?.Value;
    }
}
