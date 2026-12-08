using AwesomeAssertions;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.UI.Shared.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace FFXIGearOptimizer.Tests.Components;

/// <summary>
/// What the engine could not take as picked is shown, never swallowed (step 6 Review Focus 1 and 3): the stats panel, the
/// calculator boxes, the debuffs dialog and the hill-climb result all list their warnings through this component.
/// </summary>
public class EngineWarningListTests
{
    private static async Task<string> Render(IReadOnlyList<EngineWarning>? warnings, string? title = null)
    {
        await using var sp = new ServiceCollection().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(sp, NullLoggerFactory.Instance);
        var parameters = new Dictionary<string, object?> { [nameof(EngineWarningList.Warnings)] = warnings };
        if (title is not null) parameters[nameof(EngineWarningList.Title)] = title;
        return await renderer.Dispatcher.InvokeAsync(() =>
            renderer.BeginRenderingComponent<EngineWarningList>(ParameterView.FromDictionary(parameters)).ToHtmlString());
    }

    [Fact]
    public async Task ListsEverySubjectAndMessage()
    {
        var html = await Render(
        [
            new EngineWarning("head: Old Hat", "is not in the engine's item catalog for this slot (renamed, or from an older export); the slot counts as empty."),
            new EngineWarning("Goal \"Foo\"", "has no engine equivalent; it is skipped."),
        ]);

        html.Should().Contain("head: Old Hat").And.Contain("the slot counts as empty")
            .And.Contain("Goal &quot;Foo&quot;").And.Contain("it is skipped");
        html.Should().Contain("role=\"status\"");
    }

    [Fact]
    public async Task ShowsTheTitle_AboveTheList()
    {
        var html = await Render([new EngineWarning("Weapon skill", "MissingData: no fTP for this weapon skill.")], "Not computed as picked:");

        html.Should().Contain("Not computed as picked:").And.Contain("MissingData: no fTP for this weapon skill.");
        html.IndexOf("Not computed as picked:", StringComparison.Ordinal).Should().BeLessThan(html.IndexOf("Weapon skill", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RendersNothing_WithoutWarnings()
    {
        (await Render([])).Trim().Should().BeEmpty();
        (await Render(null)).Trim().Should().BeEmpty();
    }
}
