namespace FFXIGearOptimizer.Tests.Player;

/// <summary>
/// Historically PlayerState kept job data in static fields that tests mutated, so its test classes
/// ran sequentially in this collection. Job data is now per instance (from a StaticDataStore); the
/// collection is kept so these classes keep running serially as before.
/// </summary>
[CollectionDefinition("PlayerState")]
public class PlayerStateCollection
{
}
