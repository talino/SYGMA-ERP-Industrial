namespace SYGMA.Desktop.Models;

public sealed class DashboardSummary
{
    public int RegisteredProducts { get; init; }
    public decimal ItemsInStock { get; init; }
    public int LowStockProducts { get; init; }
    public int OpenProductionOrders { get; init; }
}
