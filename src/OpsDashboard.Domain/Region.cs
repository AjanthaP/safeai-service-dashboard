namespace OpsDashboard.Domain;

public sealed record Region(int Id, string Code)
{
    #region Properties
    public string Code { get; } = !string.IsNullOrWhiteSpace(Code)
        ? Code
        : throw new ArgumentException(null, nameof(Code));
    #endregion
}
