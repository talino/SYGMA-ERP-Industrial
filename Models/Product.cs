namespace SYGMA.Desktop.Models;

public sealed class Product
{
    public long Id { get; set; }
    public long RuleId { get; set; }
    public string Barcode { get; set; } = "";
    public string InternalCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "LENTE";
    public string Manufacturer { get; set; } = "";
    public string Line { get; set; } = "";
    public string Treatment { get; set; } = "";
    public string Base { get; set; } = "";
    public string Addition { get; set; } = "";
    public string Side { get; set; } = "";
    public string Material { get; set; } = "RESINA";
    public string Index { get; set; } = "1.50";
    public string Diameter { get; set; } = "";
    public string Thickness { get; set; } = "";
    public string Location { get; set; } = "";
    public string Unit { get; set; } = "UN";
    public decimal Minimum { get; set; }
    public decimal Maximum { get; set; }
    public decimal Cost { get; set; }
    public decimal Sale { get; set; }
    public decimal Stock { get; set; }
    public bool Active { get; set; } = true;
    public long SupplierId { get; set; }
    public string Supplier { get; set; } = "";
    public string Status => Active ? "Ativo" : "Inativo";
    public string Margin => Sale > 0 ? ((Sale - Cost)/Sale).ToString("P2", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) : "—";
    public Product Copy() => (Product)MemberwiseClone();
}
public sealed record OpticalRule(long Id, string Manufacturer, string Line, string Treatment, string Base, string Addition, string Side, bool Active)
{
    public string Display => $"{Manufacturer} / {Line} / {Treatment} / Base {Base} / ADD {Addition} {Side}" + (Active ? "" : " (inativa)");
}
public sealed record ProductSupplier(long Id, string Name, bool Active)
{
    public string Display => Name + (Active ? "" : " (inativo)");
}
