using AwesomeAssertions;
using FFXIGearOptimizer.UI.Shared.Services.Workers;

namespace FFXIGearOptimizer.Tests.Workers;

public class ChunkPlannerTests
{
    private const int MinRemoteBatch = 64;

    public static TheoryData<int, int> Sizes()
    {
        var data = new TheoryData<int, int>();
        foreach (var count in new[] { 0, 1, 63, 64, 1000 })
            foreach (var workers in new[] { 1, 3, 8 })
                data.Add(count, workers);
        return data;
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void ChunkPlanner_CoversAllIndicesInOrder(int count, int workers)
    {
        var chunks = ChunkPlanner.Plan(count, workers, MinRemoteBatch);

        int expectedChunks = count == 0 ? 0 : count >= MinRemoteBatch ? Math.Min(count, workers * 2) : 1;
        chunks.Should().HaveCount(expectedChunks);

        var indices = chunks.SelectMany(r =>
        {
            var (offset, length) = r.GetOffsetAndLength(count);
            return Enumerable.Range(offset, length);
        }).ToList();
        indices.Should().Equal(Enumerable.Range(0, count), "the chunks are contiguous and cover [0, count) in order");

        var lengths = chunks.Select(r => r.GetOffsetAndLength(count).Length).ToList();
        lengths.Should().AllSatisfy(l => l.Should().BePositive());
        if (lengths.Count > 0) (lengths.Max() - lengths.Min()).Should().BeLessThanOrEqualTo(1, "chunks are balanced");
    }
}
