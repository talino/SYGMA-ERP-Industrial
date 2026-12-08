namespace SYGMA.Desktop.Models;

public sealed class LensCatalogItem
{
    public int Id { get; init; }
    public string Manufacturer { get; init; } = string.Empty;
    public string Line { get; init; } = string.Empty;
    public string Treatment { get; init; } = string.Empty;
    public string BaseValue { get; init; } = string.Empty;
    public string AdditionValue { get; init; } = string.Empty;
    public string Side { get; init; } = string.Empty;
    public string SideDisplay => string.IsNullOrWhiteSpace(Side) ? "—" : Side;
}
