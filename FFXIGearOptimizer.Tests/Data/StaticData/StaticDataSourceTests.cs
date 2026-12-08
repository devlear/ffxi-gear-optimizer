using System.Net;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data.StaticData;

namespace FFXIGearOptimizer.Tests.Data.StaticData;

public class StaticDataSourceTests
{
    [Fact]
    public async Task FileSource_ReadsRelativeToRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "ffxigo-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "data"));
            File.WriteAllText(Path.Combine(root, "data", "jobs.json"), "[1]");

            (await new FileStaticDataSource(root).ReadTextAsync("data/jobs.json")).Should().Be("[1]");
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task FileSource_Missing_ThrowsFileNotFound()
    {
        var source = new FileStaticDataSource(Path.Combine(Path.GetTempPath(), "ffxigo-missing-" + Guid.NewGuid().ToString("N")));
        await Assert.ThrowsAsync<FileNotFoundException>(() => source.ReadTextAsync("data/jobs.json"));
    }

    private sealed class StubHandler(HttpStatusCode status, string body = "") : HttpMessageHandler
    {
        public Uri? LastUri;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    [Fact]
    public async Task HttpSource_GetsUnderGameData()
    {
        var handler = new StubHandler(HttpStatusCode.OK, "[2]");
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/app/") };

        (await new HttpStaticDataSource(http).ReadTextAsync("data/jobs.json")).Should().Be("[2]");
        handler.LastUri!.ToString().Should().Be("https://example.test/app/GameData/data/jobs.json");
    }

    [Fact]
    public async Task HttpSource_404_ThrowsFileNotFound()
    {
        var http = new HttpClient(new StubHandler(HttpStatusCode.NotFound)) { BaseAddress = new Uri("https://example.test/") };
        await Assert.ThrowsAsync<FileNotFoundException>(() => new HttpStaticDataSource(http).ReadTextAsync("data/jobs.json"));
    }

    private sealed class ContentTypeHandler(string mediaType, string body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, mediaType),
            });
    }

    private static HttpStaticDataSource SourceReturning(string mediaType, string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(new HttpClient(new ContentTypeHandler(mediaType, body, status)) { BaseAddress = new Uri("https://example.test/") });

    // A static host with a SPA fallback (404.html / index.html) answers a missing file with 200 and the app page.
    [Fact]
    public async Task HttpStaticDataSource_ReadTextAsync_HtmlResponse_ThrowsFileNotFound()
    {
        await Assert.ThrowsAsync<FileNotFoundException>(
            () => SourceReturning("text/html", "<!DOCTYPE html>").ReadTextAsync("data/jobs.json"));
    }

    // A host or proxy error page (e.g. 503 with an HTML body) is a failed request, not a missing file.
    [Fact]
    public async Task ReadTextAsync_HtmlErrorStatus_ThrowsHttpRequestException()
    {
        await Assert.ThrowsAsync<HttpRequestException>(
            () => SourceReturning("text/html", "<!DOCTYPE html>", HttpStatusCode.ServiceUnavailable)
                .ReadTextAsync("data/jobs.json", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReadTextAsync_HtmlNotFound_ThrowsFileNotFound()
    {
        await Assert.ThrowsAsync<FileNotFoundException>(
            () => SourceReturning("text/html", "<!DOCTYPE html>", HttpStatusCode.NotFound)
                .ReadTextAsync("data/jobs.json", TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("application/json")]
    [InlineData("application/octet-stream")]
    [InlineData("text/csv")]
    public async Task HttpStaticDataSource_ReadTextAsync_JsonResponse_ReturnsBody(string mediaType)
    {
        (await SourceReturning(mediaType, "[3]").ReadTextAsync("data/jobs.json")).Should().Be("[3]");
    }
}
