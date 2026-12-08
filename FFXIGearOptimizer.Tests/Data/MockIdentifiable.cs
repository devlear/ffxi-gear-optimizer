namespace FFXIGearOptimizer.Tests.Data;

public class MockIdentifiable : IIdentifiable
{
    public string Name { get; internal set; }
    public int Id { get; set; }
}