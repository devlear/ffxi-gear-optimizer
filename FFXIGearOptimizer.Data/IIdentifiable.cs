public interface IIdentifiable
{
    int Id { get; set; }
}

public record Identifiable : IIdentifiable
{
    public int Id { get; set; }
}
