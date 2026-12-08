using System.Globalization;
using System.Text.RegularExpressions;

namespace SYGMA.Desktop.Services;

public static class Gm670ProjectNumberService
{
    private const long FirstNumber = 2201;
    private const long LastSupportedNumber = 999999999;
    private static readonly Regex SprNumber = new(@"(?<![0-9A-Za-z_])([0-9]{3,9})\.spr(?![0-9A-Za-z_])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // One atomic reservation per new preview; never recycle a number after cancellation.
    // Keep the counter in the existing local export-history database, not the product DB.
    public static string Reserve(IReadOnlyList<Gm670Model> models)
    { SYGMA.Desktop.Data.SecurityService.Require("Labels",SYGMA.Desktop.Data.SecurityService.Export); 
        if (models.Count == 0) throw new InvalidOperationException("Biblioteca original indisponível. Não é possível reservar um número com segurança.");
        long highest = FirstNumber - 1;
        foreach (var model in models)
        {
            if (long.TryParse(model.Id, NumberStyles.None, CultureInfo.InvariantCulture, out long id))
                highest = Math.Max(highest, id);
        }
        using var connection = LabelHistoryService.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Gm670ProjectSequence (
                Id INTEGER PRIMARY KEY CHECK(Id = 1),
                LastNumber INTEGER NOT NULL CHECK(LastNumber >= 2200 AND LastNumber <= 999999999)
            );
            INSERT OR IGNORE INTO Gm670ProjectSequence(Id, LastNumber) VALUES (1, 2200);
            """;
        command.ExecuteNonQuery();
        command.CommandText = "SELECT LastNumber FROM Gm670ProjectSequence WHERE Id = 1";
        highest = Math.Max(highest, Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture));
        // Include older manually numbered exports recorded by stages 04 and 05.
        command.CommandText = "SELECT Projects FROM LabelExports WHERE Operation LIKE 'ZIP%' OR Operation LIKE 'USB%'";
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                foreach (Match match in SprNumber.Matches(reader.GetString(0)))
                    if (long.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out long id))
                        highest = Math.Max(highest, id);
        }
        if (highest >= LastSupportedNumber) throw new InvalidOperationException("Limite de numeração atingido. Consulte o administrador.");
        long next = highest + 1;
        command.CommandText = "UPDATE Gm670ProjectSequence SET LastNumber = $next WHERE Id = 1";
        command.Parameters.AddWithValue("$next", next);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Não foi possível reservar o número.");
        transaction.Commit();
        return next.ToString(CultureInfo.InvariantCulture);
    }
}
