namespace SYGMA.Desktop.Models;

public sealed class StockMovementItem
{
    public string ProductName { get; init; } = string.Empty;
    public string MovementType { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public DateTime CreatedAt { get; init; }
}
