namespace OpsDashboard.Domain;

public sealed record Service(int Id, string Name)
{
    #region Properties
    public string Name { get; } = !string.IsNullOrWhiteSpace(Name)
        ? Name
        : throw new ArgumentException(null, nameof(Name));
    #endregion
}
