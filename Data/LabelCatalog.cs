using Microsoft.Data.Sqlite;
using SYGMA.Desktop.Models;

namespace SYGMA.Desktop.Data;

public static class LabelCatalog
{
    public static IReadOnlyList<LabelProduct> Load()
    { SecurityService.Require("Labels",SecurityService.Read); 
        List<LabelProduct> items = [];
        using SqliteConnection connection = new(new SqliteConnectionStringBuilder
        { DataSource = DatabaseService.CurrentDatabasePath, Mode = SqliteOpenMode.ReadOnly }.ToString());
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT p.Name, p.Barcode, COALESCE(m.Name,''), COALESCE(l.Name,p.Name),
                   COALESCE(t.Name,p.Treatment,''), COALESCE(p.LensIndex,''),
                   COALESCE(p.Diameter,''), COALESCE(p.Thickness,''),
                   COALESCE(r.BaseValue,''), COALESCE(r.AdditionValue,p.AdditionValue,''), COALESCE(r.Side,'')
            FROM Products p
            LEFT JOIN LensCatalogRules r ON r.Id=p.CatalogRuleId
            LEFT JOIN LensLines l ON l.Id=r.LensLineId
            LEFT JOIN Manufacturers m ON m.Id=l.ManufacturerId
            LEFT JOIN Treatments t ON t.Id=r.TreatmentId
            WHERE p.Active=1 AND p.Category='LENTE'
            ORDER BY p.Name,p.Barcode;
            """;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            items.Add(new LabelProduct(reader.GetString(0),reader.GetString(1),reader.GetString(2),
                reader.GetString(3),reader.GetString(4),reader.GetString(5),reader.GetString(6),
                reader.GetString(7),reader.GetString(8),reader.GetString(9),reader.GetString(10)));
        return items;
    }
}
