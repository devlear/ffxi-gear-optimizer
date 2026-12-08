namespace FFXIGearOptimizer.UI.Shared.Services.Workers;

/// <summary>How a hill-climb batch is split into chunks for the worker pool.</summary>
public static class ChunkPlanner
{
    /// <summary>
    /// Contiguous index ranges covering [0, <paramref name="count"/>) in order, their lengths differing by at most one:
    /// <c>min(count, workers * 2)</c> chunks when <paramref name="count"/> is at least <paramref name="minRemoteBatch"/>
    /// (two per worker: the pool hands each chunk to whichever worker is free next, so a worker that finishes early takes
    /// another chunk), else one. An empty batch has no chunks.
    /// </summary>
    public static IReadOnlyList<Range> Plan(int count, int workers, int minRemoteBatch)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfLessThan(workers, 1);
        if (count == 0) return [];

        int chunks = count >= minRemoteBatch ? Math.Min(count, workers * 2) : 1;
        int size = count / chunks, extra = count % chunks, start = 0;
        var ranges = new Range[chunks];
        for (int i = 0; i < chunks; i++)
        {
            int end = start + size + (i < extra ? 1 : 0);
            ranges[i] = start..end;
            start = end;
        }
        return ranges;
    }
}
