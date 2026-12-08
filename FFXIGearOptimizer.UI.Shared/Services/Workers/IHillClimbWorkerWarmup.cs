namespace FFXIGearOptimizer.UI.Shared.Services.Workers;

/// <summary>Starts the hill-climb's worker pool in the background, so it is warm by the time a run needs it.</summary>
public interface IHillClimbWorkerWarmup
{
    /// <summary>Starts the pool if it has not been started; returns at once. Safe to call any number of times.</summary>
    void EnsureStarted();
}

/// <summary>For hosts without a worker pool (the desktop app): there is nothing to start.</summary>
public sealed class NullHillClimbWorkerWarmup : IHillClimbWorkerWarmup
{
    public void EnsureStarted() { }
}
