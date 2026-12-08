namespace SYGMA.Desktop.Models;
public sealed class Supplier
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TradeName { get; set; } = string.Empty;
    public string Document { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string PersonType { get; set; } = "JURIDICA";
    public string StateRegistration { get; set; } = string.Empty;
    public string MobilePhone { get; set; } = string.Empty;
    public string ZipCode { get; set; } = string.Empty;
    public string Street { get; set; } = string.Empty;
    public string Number { get; set; } = string.Empty;
    public string Complement { get; set; } = string.Empty;
    public string District { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string PaymentTerms { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public bool Active { get; set; } = true;
    public long PurchaseCount { get; set; }
    public string Status => Active ? "Ativo" : "Inativo";
    public string TypeDisplay => PersonType == "FISICA" ? "Pessoa física" : PersonType == "JURIDICA" ? "Pessoa jurídica" : "Não informado";
}
public sealed record SupplierPurchase(string OrderNumber, string OrderDate, string Status, double Total);
public sealed record SupplierProduct(string Barcode, string Name, double Ordered, double Received);
