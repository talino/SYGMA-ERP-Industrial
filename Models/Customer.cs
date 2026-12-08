namespace SYGMA.Desktop.Models;

public sealed class Customer
{
    public long Id { get; set; }
    public string PersonType { get; set; } = "JURIDICA";
    public string Name { get; set; } = string.Empty;
    public string TradeName { get; set; } = string.Empty;
    public string Document { get; set; } = string.Empty;
    public string StateRegistration { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string MobilePhone { get; set; } = string.Empty;
    public string ZipCode { get; set; } = string.Empty;
    public string Street { get; set; } = string.Empty;
    public string Number { get; set; } = string.Empty;
    public string Complement { get; set; } = string.Empty;
    public string District { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string PriceTable { get; set; } = "PADRAO";
    public string Agreement { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public double CreditLimit { get; set; }
    public bool Active { get; set; } = true;
    public string Status => Active ? "Ativo" : "Inativo";
    public string TypeDisplay => PersonType == "FISICA" ? "Pessoa física" : "Pessoa jurídica";
}
