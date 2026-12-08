using System.Net;

namespace FFXIGearOptimizer.Core.Data.StaticData;

/// <summary>Fetches static data over HTTP from <c>GameData/&lt;path&gt;</c>, relative to the client's BaseAddress.</summary>
/// <remarks>
/// A static host with a single-page-app fallback answers a missing file with 200 and the app's HTML page, so a
/// successful HTML response is treated as a missing file too (no data file is HTML).
/// </remarks>
public sealed class HttpStaticDataSource(HttpClient http) : IStaticDataSource
{
    public async Task<string> ReadTextAsync(string relativePath, CancellationToken ct = default)
    {
        using var response = await http.GetAsync("GameData/" + relativePath, ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new FileNotFoundException($"Static data file not found: {relativePath}");
        // Any other failure (e.g. a 503 error page, which is HTML too) is a failed request, not a missing file.
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentType?.MediaType == "text/html")
            throw new FileNotFoundException($"Static data file not found: {relativePath}");
        return await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
    }
}
