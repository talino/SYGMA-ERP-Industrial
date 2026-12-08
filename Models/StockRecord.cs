namespace SYGMA.Desktop.Models;

public sealed record StockRecord(long Id, string Product, string Barcode, string Unit,
    decimal Balance, decimal Minimum, decimal Maximum, decimal Cost, string Location, bool Active)
{
    public decimal Value => Balance * Cost;
    public string Status => !Active ? "Inativo" : Balance <= Minimum ? "Estoque baixo" : Maximum > 0 && Balance > Maximum ? "Acima do máximo" : "Normal";
}
public sealed record StockEvent(long Id, long ProductId, string Product, string Barcode, string Operation,
    decimal Quantity, decimal Before, decimal After, string Batch, string Notes, string Created, string Operator,
    bool Managed, long? ReversesId, bool Reversed)
{
    public string Origin => ReversesId.HasValue ? $"Estorno de #{ReversesId}" : Reversed ? "Estornada" : Managed ? "Manual" : Operation.Contains("COMPRA", StringComparison.OrdinalIgnoreCase) ? "Compras" : "Legado";
    public bool CanReverse => Managed && !ReversesId.HasValue && !Reversed;
}
