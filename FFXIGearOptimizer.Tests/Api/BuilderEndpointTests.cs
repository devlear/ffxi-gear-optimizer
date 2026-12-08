using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.API.Endpoints;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Models;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FFXIGearOptimizer.Tests.Api;

public class BuilderEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public BuilderEndpointTests(WebApplicationFactory<Program> factory) => _factory = factory;

    // No budget: the endpoint maps it to 60 s. A short one left the search no time under a busy parallel test run.
    private static BuilderRequest Request(List<StatGoal> goals) =>
        new("WHM", "SCH", 99, 50, goals, new Dictionary<string, GearItem?>());

    [Fact]
    [Trait("Category", "Data")]
    public async Task Run_WhmCurePreset_Returns200WithSet()
    {
        var client = _factory.CreateClient();
        var request = Request(BuilderPresets.All["WHM Cure"].ToList());

        var response = await client.PostAsJsonAsync("/api/builder/run", request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<BuilderResult>();
        result.Should().NotBeNull();
        result!.BestSet.Values.Count(i => i != null).Should().BeGreaterThanOrEqualTo(1);
        result.Totals.Should().Contain(t => t.StatId == "Cure Potency");
    }

    [Fact]
    public async Task Run_UnknownStat_Returns400()
    {
        var client = _factory.CreateClient();
        var request = Request([new StatGoal("No Such Stat", StatGoalKind.Maximize)]);

        var response = await client.PostAsJsonAsync("/api/builder/run", request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("No Such Stat");
    }

    [Fact]
    public async Task Run_NullGoal_Returns400()
    {
        var client = _factory.CreateClient();
        const string body = """
            {"MainJob":"WHM","SubJob":"SCH","MainJobLevel":99,"MasterLevel":0,
             "Goals":[null],"LockedGear":{}}
            """;

        var response = await client.PostAsync("/api/builder/run",
            new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("null");
    }

    [Fact]
    public void Endpoint_NullBudget_IsSixtySeconds()
    {
        // Over HTTP, null must not mean unlimited: one caller could otherwise hold every core forever.
        var request = Request([new StatGoal("MND", StatGoalKind.Maximize)]);

        BuilderEndpoint.WithApiBudget(request with { TimeBudgetMs = null }).TimeBudgetMs.Should().Be(60_000);
        BuilderEndpoint.WithApiBudget(request with { TimeBudgetMs = 5_000 }).TimeBudgetMs.Should().Be(5_000);
    }

    [Fact]
    public void BuilderRequest_RoundTripsNullAndSetBudget_WithDefaultSerializerOptions()
    {
        var unlimited = Request([new StatGoal("MND", StatGoalKind.Maximize)]);
        var bounded = unlimited with { TimeBudgetMs = 5_000 };

        JsonSerializer.Deserialize<BuilderRequest>(JsonSerializer.Serialize(unlimited))!.TimeBudgetMs.Should().BeNull();
        JsonSerializer.Deserialize<BuilderRequest>(JsonSerializer.Serialize(bounded))!.TimeBudgetMs.Should().Be(5_000);
        JsonSerializer.Deserialize<BuilderRequest>("""{"MainJob":"WHM","SubJob":"SCH","Goals":[],"LockedGear":{}}""")!
            .TimeBudgetMs.Should().BeNull("a request without a budget is unlimited until the API maps it");
    }

    [Fact]
    public async Task Stats_ReturnsCatalogue()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/builder/stats");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var stats = await response.Content.ReadFromJsonAsync<List<BuilderStatDefinition>>();
        stats.Should().Contain(s => s.Id == "Magic Reduction");
    }

    [Fact]
    public void StatGoal_RoundTripsKindAndInfiniteCap_WithDefaultSerializerOptions()
    {
        var goal = new StatGoal("Cure Potency", StatGoalKind.AtLeast, 50, 2, double.PositiveInfinity);

        var json = JsonSerializer.Serialize(goal);
        var back = JsonSerializer.Deserialize<StatGoal>(json);

        json.Should().Contain("\"AtLeast\"");
        back.Should().Be(goal);
    }

    [Fact]
    public void StatTotal_RoundTripsGap_WithDefaultSerializerOptions()
    {
        var goal = new StatGoal("SIRD", StatGoalKind.AtLeast, 256);
        var total = new StatTotal("SIRD", 210, 210, 256, goal, false, 46.0 / 256, 46);

        var json = JsonSerializer.Serialize(total);
        var back = JsonSerializer.Deserialize<StatTotal>(json);

        json.Should().Contain("\"Gap\":46");
        back.Should().Be(total);
    }
}
