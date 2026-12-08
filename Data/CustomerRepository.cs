using Microsoft.Data.Sqlite;
using SYGMA.Desktop.Models;
using System.Text.RegularExpressions;

namespace SYGMA.Desktop.Data;

public static class CustomerRepository
{
    private static SqliteConnection Open()
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabaseService.CurrentDatabasePath,
            Mode = SqliteOpenMode.ReadWrite,
            ForeignKeys = true
        }.ToString());
        try { c.Open(); return c; } catch { c.Dispose(); throw; }
    }

    public static string NormalizeDocument(string value) => Regex.Replace(value.Trim(), @"[.\/\-\s]", "").ToUpperInvariant();

    public static List<Customer> GetAll()
    { SecurityService.Require("Customers",SecurityService.Read); 
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT Id, PersonType, Name, TradeName, Document, StateRegistration, Email, Phone, MobilePhone, ZipCode, Street, Number, Complement, District, City, State, PriceTable, Agreement, Notes, CreditLimit, Active FROM Customers ORDER BY Name COLLATE NOCASE, Id";
        using var r = cmd.ExecuteReader();
        var result = new List<Customer>();
        while (r.Read())
        {
            string S(int i) => r.IsDBNull(i) ? string.Empty : r.GetString(i);
            result.Add(new Customer
            {
                Id = r.GetInt64(0),
                PersonType = S(1),
                Name = S(2),
                TradeName = S(3),
                Document = S(4),
                StateRegistration = S(5),
                Email = S(6),
                Phone = S(7),
                MobilePhone = S(8),
                ZipCode = S(9),
                Street = S(10),
                Number = S(11),
                Complement = S(12),
                District = S(13),
                City = S(14),
                State = S(15),
                PriceTable = S(16),
                Agreement = S(17),
                Notes = S(18),
                CreditLimit = r.GetDouble(19),
                Active = r.GetInt64(20) == 1
            });
        }
        return result;
    }

    public static void Save(Customer value)
    { SecurityService.Require("Customers",SecurityService.Write); 
        if (string.IsNullOrWhiteSpace(value.Name)) throw new ArgumentException("Informe o nome ou razão social.");
        if (value.PersonType is not ("FISICA" or "JURIDICA")) throw new ArgumentException("Selecione o tipo de pessoa.");
        if (!double.IsFinite(value.CreditLimit) || value.CreditLimit < 0) throw new ArgumentException("Limite de crédito inválido.");
        value.Document = NormalizeDocument(value.Document);
        using var c = Open();
        using var tx = c.BeginTransaction();
        // Preserve historical records on read; new saves must have valid check digits (or no document).
        if (value.Document.Length > 0 && !BrazilianDocument.IsValid(value.Document,value.PersonType))
            throw new ArgumentException("CPF/CNPJ inválido. Confira o tipo de pessoa e os dígitos verificadores.");
        if (value.Document.Length > 0)
        {
            using var check = c.CreateCommand();
            check.Transaction = tx;
            check.CommandText = "SELECT Document FROM Customers WHERE Id <> $id AND Document IS NOT NULL";
            check.Parameters.AddWithValue("$id", value.Id);
            using var reader = check.ExecuteReader();
            while (reader.Read())
                if (NormalizeDocument(reader.GetString(0)) == value.Document)
                    throw new InvalidOperationException("CPF/CNPJ já cadastrado, inclusive em cliente inativo.");
        }
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = value.Id == 0
            ? "INSERT INTO Customers (PersonType, Name, TradeName, Document, StateRegistration, Email, Phone, MobilePhone, ZipCode, Street, Number, Complement, District, City, State, PriceTable, Agreement, Notes, CreditLimit, Active) VALUES ($PersonType, $Name, $TradeName, $Document, $StateRegistration, $Email, $Phone, $MobilePhone, $ZipCode, $Street, $Number, $Complement, $District, $City, $State, $PriceTable, $Agreement, $Notes, $CreditLimit, $Active)"
            : "UPDATE Customers SET PersonType=$PersonType, Name=$Name, TradeName=$TradeName, Document=$Document, StateRegistration=$StateRegistration, Email=$Email, Phone=$Phone, MobilePhone=$MobilePhone, ZipCode=$ZipCode, Street=$Street, Number=$Number, Complement=$Complement, District=$District, City=$City, State=$State, PriceTable=$PriceTable, Agreement=$Agreement, Notes=$Notes, CreditLimit=$CreditLimit, Active=$Active, UpdatedAt=CURRENT_TIMESTAMP WHERE Id=$id";
        if (value.Id != 0) cmd.Parameters.AddWithValue("$id", value.Id);
        cmd.Parameters.AddWithValue("$PersonType", value.PersonType);
        cmd.Parameters.AddWithValue("$Name", value.Name);
        cmd.Parameters.AddWithValue("$TradeName", value.TradeName);
        cmd.Parameters.AddWithValue("$Document", (object?) (value.Document.Length == 0 ? null : value.Document) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$StateRegistration", value.StateRegistration);
        cmd.Parameters.AddWithValue("$Email", value.Email);
        cmd.Parameters.AddWithValue("$Phone", value.Phone);
        cmd.Parameters.AddWithValue("$MobilePhone", value.MobilePhone);
        cmd.Parameters.AddWithValue("$ZipCode", value.ZipCode);
        cmd.Parameters.AddWithValue("$Street", value.Street);
        cmd.Parameters.AddWithValue("$Number", value.Number);
        cmd.Parameters.AddWithValue("$Complement", value.Complement);
        cmd.Parameters.AddWithValue("$District", value.District);
        cmd.Parameters.AddWithValue("$City", value.City);
        cmd.Parameters.AddWithValue("$State", value.State);
        cmd.Parameters.AddWithValue("$PriceTable", value.PriceTable);
        cmd.Parameters.AddWithValue("$Agreement", value.Agreement);
        cmd.Parameters.AddWithValue("$Notes", value.Notes);
        cmd.Parameters.AddWithValue("$CreditLimit", value.CreditLimit);
        cmd.Parameters.AddWithValue("$Active", value.Active ? 1 : 0);
        if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("Cliente não localizado ou alteração não gravada.");
        tx.Commit();
    }

    public static void SetActive(long id, bool active)
    { SecurityService.Require("Customers",SecurityService.Write); 
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE Customers SET Active=$active, UpdatedAt=CURRENT_TIMESTAMP WHERE Id=$id";
        cmd.Parameters.AddWithValue("$active", active ? 1 : 0);
        cmd.Parameters.AddWithValue("$id", id);
        if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("Cliente não localizado.");
    }
}
