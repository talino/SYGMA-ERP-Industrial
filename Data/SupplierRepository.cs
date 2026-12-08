using Microsoft.Data.Sqlite;
using SYGMA.Desktop.Models;
using System.Text.RegularExpressions;

namespace SYGMA.Desktop.Data;
public static class SupplierRepository
{
    private static SqliteConnection Open()
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder
        { DataSource = DatabaseService.CurrentDatabasePath, Mode = SqliteOpenMode.ReadWrite, ForeignKeys = true }.ToString());
        try { c.Open(); return c; } catch { c.Dispose(); throw; }
    }
    private static void EnsureDetails(SqliteConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = "CREATE TABLE IF NOT EXISTS SupplierDetails (SupplierId INTEGER PRIMARY KEY REFERENCES Suppliers(Id) ON DELETE CASCADE, PersonType TEXT NOT NULL DEFAULT '', StateRegistration TEXT NOT NULL DEFAULT '', MobilePhone TEXT NOT NULL DEFAULT '', ZipCode TEXT NOT NULL DEFAULT '', Street TEXT NOT NULL DEFAULT '', Number TEXT NOT NULL DEFAULT '', Complement TEXT NOT NULL DEFAULT '', District TEXT NOT NULL DEFAULT '', City TEXT NOT NULL DEFAULT '', State TEXT NOT NULL DEFAULT '', Category TEXT NOT NULL DEFAULT '', PaymentTerms TEXT NOT NULL DEFAULT '', Notes TEXT NOT NULL DEFAULT '');";
        cmd.ExecuteNonQuery();
    }
    public static string NormalizeDocument(string value) => CustomerRepository.NormalizeDocument(value);
    public static List<Supplier> GetAll()
    { SecurityService.Require("Suppliers",SecurityService.Read); 
        using var c = Open(); EnsureDetails(c);
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT s.Id, s.Name, s.TradeName, s.Document, s.Email, s.Phone, s.Active, d.PersonType, d.StateRegistration, d.MobilePhone, d.ZipCode, d.Street, d.Number, d.Complement, d.District, d.City, d.State, d.Category, d.PaymentTerms, d.Notes, (SELECT COUNT(*) FROM PurchaseOrders po WHERE po.SupplierId=s.Id) FROM Suppliers s LEFT JOIN SupplierDetails d ON d.SupplierId=s.Id ORDER BY s.Name COLLATE NOCASE, s.Id";
        using var r = cmd.ExecuteReader();
        var result = new List<Supplier>();
        while (r.Read())
        {
            string S(int i) => r.IsDBNull(i) ? string.Empty : r.GetString(i);
            string type = S(7);
            if (type.Length == 0) type = NormalizeDocument(S(3)).Length switch { 11 => "FISICA", 14 => "JURIDICA", _ => "" };
            result.Add(new Supplier {
                Id = r.GetInt64(0),
                Name = S(1),
                TradeName = S(2),
                Document = S(3),
                Email = S(4),
                Phone = S(5),
                Active = r.GetInt64(6) == 1,
                PersonType = type,
                StateRegistration = S(8),
                MobilePhone = S(9),
                ZipCode = S(10),
                Street = S(11),
                Number = S(12),
                Complement = S(13),
                District = S(14),
                City = S(15),
                State = S(16),
                Category = S(17),
                PaymentTerms = S(18),
                Notes = S(19),
                PurchaseCount = r.GetInt64(20)
            });
        }
        return result;
    }
    public static void Save(Supplier v)
    { SecurityService.Require("Suppliers",SecurityService.Write); 
        if (string.IsNullOrWhiteSpace(v.Name)) throw new ArgumentException("Informe o nome ou razão social.");
        if (v.PersonType is not ("FISICA" or "JURIDICA" or "")) throw new ArgumentException("Tipo de pessoa inválido.");
        v.Document = NormalizeDocument(v.Document);
        using var c = Open(); EnsureDetails(c);
        using var tx = c.BeginTransaction();
        // Preserve historical records on read; new saves must have valid check digits (or no document).
        if (v.Document.Length > 0 && !BrazilianDocument.IsValid(v.Document,v.PersonType))
            throw new ArgumentException("CPF/CNPJ inválido. Confira o tipo de pessoa e os dígitos verificadores.");
        if (v.Document.Length > 0)
        {
            using var check = c.CreateCommand(); check.Transaction = tx;
            check.CommandText = "SELECT Document FROM Suppliers WHERE Id <> $id AND Document IS NOT NULL";
            check.Parameters.AddWithValue("$id", v.Id);
            using var r = check.ExecuteReader();
            while (r.Read()) if (NormalizeDocument(r.GetString(0)) == v.Document)
                throw new InvalidOperationException("Documento já cadastrado, inclusive em fornecedor inativo.");
        }
        using var cmd = c.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = v.Id == 0 ? "INSERT INTO Suppliers (Name, TradeName, Document, Email, Phone, Active) VALUES ($Name, $TradeName, $Document, $Email, $Phone, $Active)" : "UPDATE Suppliers SET Name=$Name, TradeName=$TradeName, Document=$Document, Email=$Email, Phone=$Phone, Active=$Active WHERE Id=$id";
        if (v.Id != 0) cmd.Parameters.AddWithValue("$id", v.Id);
        cmd.Parameters.AddWithValue("$Name", v.Name);
        cmd.Parameters.AddWithValue("$TradeName", v.TradeName);
        cmd.Parameters.AddWithValue("$Document", (object?) (v.Document.Length == 0 ? null : v.Document) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$Email", v.Email);
        cmd.Parameters.AddWithValue("$Phone", v.Phone);
        cmd.Parameters.AddWithValue("$Active", v.Active ? 1 : 0);
        if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("Fornecedor não localizado ou alteração não gravada.");
        long id = v.Id;
        if (id == 0) { using var key = c.CreateCommand(); key.Transaction = tx; key.CommandText = "SELECT last_insert_rowid()"; id = Convert.ToInt64(key.ExecuteScalar()); }
        using var details = c.CreateCommand(); details.Transaction = tx;
        details.CommandText = "INSERT INTO SupplierDetails (SupplierId, PersonType, StateRegistration, MobilePhone, ZipCode, Street, Number, Complement, District, City, State, Category, PaymentTerms, Notes) VALUES ($id, $PersonType, $StateRegistration, $MobilePhone, $ZipCode, $Street, $Number, $Complement, $District, $City, $State, $Category, $PaymentTerms, $Notes) ON CONFLICT(SupplierId) DO UPDATE SET PersonType=excluded.PersonType, StateRegistration=excluded.StateRegistration, MobilePhone=excluded.MobilePhone, ZipCode=excluded.ZipCode, Street=excluded.Street, Number=excluded.Number, Complement=excluded.Complement, District=excluded.District, City=excluded.City, State=excluded.State, Category=excluded.Category, PaymentTerms=excluded.PaymentTerms, Notes=excluded.Notes";
        details.Parameters.AddWithValue("$id", id);
        details.Parameters.AddWithValue("$PersonType", v.PersonType);
        details.Parameters.AddWithValue("$StateRegistration", v.StateRegistration);
        details.Parameters.AddWithValue("$MobilePhone", v.MobilePhone);
        details.Parameters.AddWithValue("$ZipCode", v.ZipCode);
        details.Parameters.AddWithValue("$Street", v.Street);
        details.Parameters.AddWithValue("$Number", v.Number);
        details.Parameters.AddWithValue("$Complement", v.Complement);
        details.Parameters.AddWithValue("$District", v.District);
        details.Parameters.AddWithValue("$City", v.City);
        details.Parameters.AddWithValue("$State", v.State);
        details.Parameters.AddWithValue("$Category", v.Category);
        details.Parameters.AddWithValue("$PaymentTerms", v.PaymentTerms);
        details.Parameters.AddWithValue("$Notes", v.Notes);
        details.ExecuteNonQuery(); tx.Commit();
    }
    public static void SetActive(long id, bool active)
    { SecurityService.Require("Suppliers",SecurityService.Write); 
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE Suppliers SET Active=$active WHERE Id=$id";
        cmd.Parameters.AddWithValue("$active", active ? 1 : 0); cmd.Parameters.AddWithValue("$id", id);
        if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("Fornecedor não localizado.");
    }
    public static List<SupplierPurchase> GetPurchases(long id)
    { SecurityService.Require("Suppliers",SecurityService.Read); 
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT po.OrderNumber, po.OrderDate, po.Status, COALESCE(SUM(i.Quantity*i.UnitCost),0) FROM PurchaseOrders po LEFT JOIN PurchaseOrderItems i ON i.PurchaseOrderId=po.Id WHERE po.SupplierId=$id GROUP BY po.Id ORDER BY po.OrderDate DESC, po.Id DESC";
        cmd.Parameters.AddWithValue("$id",id); using var r=cmd.ExecuteReader(); var list=new List<SupplierPurchase>();
        while(r.Read()) list.Add(new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetDouble(3))); return list;
    }
    public static List<SupplierProduct> GetProducts(long id)
    { SecurityService.Require("Suppliers",SecurityService.Read); 
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT p.Barcode, p.Name, SUM(i.Quantity), SUM(i.ReceivedQuantity) FROM PurchaseOrders po JOIN PurchaseOrderItems i ON i.PurchaseOrderId=po.Id JOIN Products p ON p.Id=i.ProductId WHERE po.SupplierId=$id AND po.Status<>'CANCELADO' GROUP BY p.Id ORDER BY p.Name COLLATE NOCASE";
        cmd.Parameters.AddWithValue("$id",id); using var r=cmd.ExecuteReader(); var list=new List<SupplierProduct>();
        while(r.Read()) list.Add(new(r.GetString(0),r.GetString(1),r.GetDouble(2),r.GetDouble(3))); return list;
    }
}
