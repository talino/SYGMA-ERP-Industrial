namespace SYGMA.Desktop.Models;

public sealed record LabelProduct(string Name, string Barcode, string Manufacturer, string Line,
    string Treatment, string Index, string Diameter, string Thickness, string Base, string Addition, string Side)
{
    public string Display => $"{Barcode} — {Name}";
}
