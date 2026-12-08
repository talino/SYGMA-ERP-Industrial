using Microsoft.Data.Sqlite;
using SYGMA.Desktop.Models;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;

namespace SYGMA.Desktop.Data;

public static class DatabaseService
{
    private static readonly string DatabaseDirectory =
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            DeploymentMode.DataFolder);

    private static readonly string DatabasePath =
        Path.Combine(DatabaseDirectory, "sygma.db");

    private static string ConnectionString =>
        $"Data Source={DatabasePath};Foreign Keys=True";

    public static string CurrentDatabasePath => DatabasePath;

    public static void Initialize()
    {
        Directory.CreateDirectory(DatabaseDirectory);

        // A versão recuperada do banco (8) é mais recente que esta base de código (2).
        // Não executar a inicialização antiga sobre uma cópia do banco mais recente.
        if (File.Exists(DatabasePath))
        {
            using SqliteConnection check = new(new SqliteConnectionStringBuilder
            { DataSource = DatabasePath, Mode = SqliteOpenMode.ReadOnly }.ToString());
            check.Open();
            using SqliteCommand version = check.CreateCommand();
            version.CommandText = "SELECT Value FROM AppMetadata WHERE Key = 'DatabaseVersion';";
            if (int.TryParse(Convert.ToString(version.ExecuteScalar()), out int number) && number == 8)
            {
                check.Close();
                IntegrityMaintenance.Initialize();
                return;
            }
            throw new InvalidOperationException("Versão de banco incompatível. Esta versão requer DatabaseVersion 8.");
        }
        throw new InvalidOperationException("Copie o banco recuperado para %LOCALAPPDATA%\\SYGMA_Etiquetas_Teste\\sygma.db antes de iniciar. Veja LEIA-ME.");
    }

    // Inicialização legada, mantida apenas como referência. Não é chamada nesta etapa.
    private static void InitializeLegacy()
    {
        using SqliteConnection connection = OpenConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();

        ExecuteNonQuery(connection, transaction,
        """
        CREATE TABLE IF NOT EXISTS AppMetadata
        (
            Key TEXT PRIMARY KEY,
            Value TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS Users
        (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Name TEXT NOT NULL,
            Email TEXT NOT NULL COLLATE NOCASE UNIQUE,
            PasswordHash TEXT NOT NULL,
            PasswordSalt TEXT NOT NULL,
            Role TEXT NOT NULL DEFAULT 'OPERADOR',
            Active INTEGER NOT NULL DEFAULT 1 CHECK (Active IN (0, 1)),
            CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
        );

        CREATE TABLE IF NOT EXISTS Manufacturers
        (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Name TEXT NOT NULL COLLATE NOCASE UNIQUE,
            Active INTEGER NOT NULL DEFAULT 1 CHECK (Active IN (0, 1))
        );

        CREATE TABLE IF NOT EXISTS LensLines
        (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            ManufacturerId INTEGER NOT NULL,
            Name TEXT NOT NULL COLLATE NOCASE,
            HasSide INTEGER NOT NULL DEFAULT 1 CHECK (HasSide IN (0, 1)),
            Active INTEGER NOT NULL DEFAULT 1 CHECK (Active IN (0, 1)),
            UNIQUE (ManufacturerId, Name),
            FOREIGN KEY (ManufacturerId) REFERENCES Manufacturers(Id)
        );

        CREATE TABLE IF NOT EXISTS Treatments
        (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Name TEXT NOT NULL COLLATE NOCASE UNIQUE,
            Active INTEGER NOT NULL DEFAULT 1 CHECK (Active IN (0, 1))
        );

        CREATE TABLE IF NOT EXISTS LensCatalogRules
        (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            LensLineId INTEGER NOT NULL,
            TreatmentId INTEGER NOT NULL,
            BaseValue TEXT NOT NULL,
            AdditionValue TEXT NOT NULL,
            Side TEXT NOT NULL DEFAULT '',
            Active INTEGER NOT NULL DEFAULT 1 CHECK (Active IN (0, 1)),
            UNIQUE (LensLineId, TreatmentId, BaseValue, AdditionValue, Side),
            FOREIGN KEY (LensLineId) REFERENCES LensLines(Id),
            FOREIGN KEY (TreatmentId) REFERENCES Treatments(Id)
        );

        CREATE TABLE IF NOT EXISTS Products
        (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            CatalogRuleId INTEGER,
            Barcode TEXT NOT NULL UNIQUE,
            InternalCode TEXT,
            Name TEXT NOT NULL,
            Category TEXT NOT NULL DEFAULT 'LENTE',
            Material TEXT,
            LensIndex TEXT,
            Diameter TEXT,
            Thickness TEXT,
            Location TEXT,
            Unit TEXT NOT NULL DEFAULT 'UN',
            MinimumStock REAL NOT NULL DEFAULT 0,
            MaximumStock REAL NOT NULL DEFAULT 0,
            CostPrice REAL NOT NULL DEFAULT 0,
            SalePrice REAL NOT NULL DEFAULT 0,
            Active INTEGER NOT NULL DEFAULT 1 CHECK (Active IN (0, 1)),
            CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
            FOREIGN KEY (CatalogRuleId) REFERENCES LensCatalogRules(Id)
        );

        CREATE TABLE IF NOT EXISTS Inventory
        (
            ProductId INTEGER PRIMARY KEY,
            Quantity REAL NOT NULL DEFAULT 0,
            UpdatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
            FOREIGN KEY (ProductId) REFERENCES Products(Id)
        );

        CREATE TABLE IF NOT EXISTS StockMovements
        (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            ProductId INTEGER NOT NULL,
            UserId INTEGER,
            MovementType TEXT NOT NULL,
            Quantity REAL NOT NULL CHECK (Quantity > 0),
            PreviousQuantity REAL NOT NULL,
            NewQuantity REAL NOT NULL,
            BatchNumber TEXT,
            Notes TEXT,
            CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
            FOREIGN KEY (ProductId) REFERENCES Products(Id),
            FOREIGN KEY (UserId) REFERENCES Users(Id)
        );

        CREATE TABLE IF NOT EXISTS ProductionOrders
        (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            OrderNumber TEXT NOT NULL UNIQUE,
            Status TEXT NOT NULL DEFAULT 'ABERTA',
            CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
            CompletedAt TEXT
        );

        CREATE INDEX IF NOT EXISTS IX_Products_Barcode ON Products(Barcode);
        CREATE INDEX IF NOT EXISTS IX_StockMovements_CreatedAt ON StockMovements(CreatedAt DESC);
        CREATE INDEX IF NOT EXISTS IX_LensCatalogRules_Line ON LensCatalogRules(LensLineId);
        """);

        EnsureColumn(connection, transaction, "Products", "CatalogRuleId", "INTEGER");
        EnsureColumn(connection, transaction, "Products", "Thickness", "TEXT");

        SeedAdministrator(connection, transaction);
        SeedLensCatalog(connection, transaction);

        ExecuteNonQuery(connection, transaction,
        """
        INSERT INTO AppMetadata(Key, Value)
        VALUES ('DatabaseVersion', '2')
        ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value;
        """);

        transaction.Commit();
    }

    public static UserSession? Authenticate(string email, string password) => SecurityService.Authenticate(email,password);

    public static IReadOnlyList<LensCatalogItem> GetLensCatalog(string? searchText = null)
    {
        SecurityService.Require("Products");
        List<LensCatalogItem> items = [];

        using SqliteConnection connection = OpenConnection();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText =
        """
        SELECT
            r.Id,
            m.Name,
            l.Name,
            t.Name,
            r.BaseValue,
            r.AdditionValue,
            r.Side
        FROM LensCatalogRules r
        INNER JOIN LensLines l ON l.Id = r.LensLineId
        INNER JOIN Manufacturers m ON m.Id = l.ManufacturerId
        INNER JOIN Treatments t ON t.Id = r.TreatmentId
        WHERE r.Active = 1
          AND l.Active = 1
          AND m.Active = 1
          AND t.Active = 1
          AND (
              $search = '' OR
              m.Name LIKE $pattern OR
              l.Name LIKE $pattern OR
              t.Name LIKE $pattern OR
              r.BaseValue LIKE $pattern OR
              r.AdditionValue LIKE $pattern OR
              r.Side LIKE $pattern
          )
        ORDER BY m.Name, l.Name, t.Name, r.BaseValue, r.AdditionValue, r.Side;
        """;

        string normalizedSearch = searchText?.Trim() ?? string.Empty;
        command.Parameters.AddWithValue("$search", normalizedSearch);
        command.Parameters.AddWithValue("$pattern", $"%{normalizedSearch}%");

        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            items.Add(new LensCatalogItem
            {
                Id = reader.GetInt32(0),
                Manufacturer = reader.GetString(1),
                Line = reader.GetString(2),
                Treatment = reader.GetString(3),
                BaseValue = reader.GetString(4),
                AdditionValue = reader.GetString(5),
                Side = reader.GetString(6)
            });
        }

        return items;
    }

    public static DashboardSummary GetDashboardSummary()
    { SecurityService.Require("Dashboard",SecurityService.Read); 
        using SqliteConnection connection = OpenConnection();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText =
        """
        SELECT
            (SELECT COUNT(*) FROM Products WHERE Active = 1),
            (SELECT COALESCE(SUM(i.Quantity), 0)
               FROM Inventory i
               INNER JOIN Products p ON p.Id = i.ProductId
              WHERE p.Active = 1),
            (SELECT COUNT(*)
               FROM Inventory i
               INNER JOIN Products p ON p.Id = i.ProductId
              WHERE p.Active = 1
                AND i.Quantity <= p.MinimumStock),
            (SELECT COUNT(*) FROM ProductionOrders WHERE Status IN ('ABERTA', 'EM_PRODUCAO'));
        """;

        using SqliteDataReader reader = command.ExecuteReader();
        reader.Read();

        return new DashboardSummary
        {
            RegisteredProducts = reader.GetInt32(0),
            ItemsInStock = Convert.ToDecimal(reader.GetValue(1), CultureInfo.InvariantCulture),
            LowStockProducts = reader.GetInt32(2),
            OpenProductionOrders = reader.GetInt32(3)
        };
    }

    public static IReadOnlyList<StockMovementItem> GetRecentStockMovements(int limit = 8)
    { SecurityService.Require("Dashboard",SecurityService.Read); 
        List<StockMovementItem> items = [];

        using SqliteConnection connection = OpenConnection();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText =
        """
        SELECT p.Name, sm.MovementType, sm.Quantity, sm.CreatedAt
        FROM StockMovements sm
        INNER JOIN Products p ON p.Id = sm.ProductId
        ORDER BY sm.Id DESC
        LIMIT $limit;
        """;
        command.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 50));

        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            DateTime.TryParse(reader.GetString(3), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal, out DateTime createdAt);

            items.Add(new StockMovementItem
            {
                ProductName = reader.GetString(0),
                MovementType = reader.GetString(1),
                Quantity = Convert.ToDecimal(reader.GetValue(2), CultureInfo.InvariantCulture),
                CreatedAt = createdAt
            });
        }

        return items;
    }

    private static SqliteConnection OpenConnection()
    {
        SqliteConnection connection = new(ConnectionString);
        connection.Open();

        using SqliteCommand pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON; PRAGMA journal_mode = WAL;";
        pragma.ExecuteNonQuery();

        return connection;
    }

    private static void SeedAdministrator(SqliteConnection connection, SqliteTransaction transaction)
    {
        using SqliteCommand checkCommand = connection.CreateCommand();
        checkCommand.Transaction = transaction;
        checkCommand.CommandText = "SELECT COUNT(*) FROM Users WHERE Email = $email;";
        checkCommand.Parameters.AddWithValue("$email", "admin@sygma.local");

        if (Convert.ToInt64(checkCommand.ExecuteScalar()) > 0)
        {
            return;
        }

        string salt = GenerateSalt();
        string hash = HashPassword("admin123", salt);

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
        """
        INSERT INTO Users(Name, Email, PasswordHash, PasswordSalt, Role, Active)
        VALUES ($name, $email, $hash, $salt, 'ADMIN', 1);
        """;
        command.Parameters.AddWithValue("$name", "Administrador");
        command.Parameters.AddWithValue("$email", "admin@sygma.local");
        command.Parameters.AddWithValue("$hash", hash);
        command.Parameters.AddWithValue("$salt", salt);
        command.ExecuteNonQuery();
    }

    private static void SeedLensCatalog(SqliteConnection connection, SqliteTransaction transaction)
    {
        string[] additions = ["1.00", "1.25", "1.50", "1.75", "2.00", "2.25", "2.50", "2.75", "3.00", "3.25", "3.50"];
        string[] sidedTreatments = ["Incolor", "Foto"];

        int sygmaId = EnsureManufacturer(connection, transaction, "SYGMA");
        int kriptokId = EnsureManufacturer(connection, transaction, "KRIPTOK");
        int ultexId = EnsureManufacturer(connection, transaction, "ULTEX");

        int incolorId = EnsureTreatment(connection, transaction, "Incolor");
        int photoId = EnsureTreatment(connection, transaction, "Foto");

        int amplitudeId = EnsureLensLine(connection, transaction, sygmaId, "Amplitude Extra", true);
        int premiumId = EnsureLensLine(connection, transaction, sygmaId, "Premium", true);
        int plusId = EnsureLensLine(connection, transaction, sygmaId, "Plus", true);
        int kriptokLineId = EnsureLensLine(connection, transaction, kriptokId, "Kriptok", true);
        int ultexLineId = EnsureLensLine(connection, transaction, ultexId, "Ultex", false);

        foreach (string treatment in sidedTreatments)
        {
            int treatmentId = treatment == "Incolor" ? incolorId : photoId;
            SeedRuleCombinations(connection, transaction, amplitudeId, treatmentId, ["4.37"], additions, ["D", "E"]);
            SeedRuleCombinations(connection, transaction, premiumId, treatmentId, ["4.00", "6.00"], additions, ["D", "E"]);
            SeedRuleCombinations(connection, transaction, plusId, treatmentId, ["3.37", "5.62"], additions, ["D", "E"]);
            SeedRuleCombinations(connection, transaction, kriptokLineId, treatmentId, ["4.00", "6.00"], additions, ["D", "E"]);
            SeedRuleCombinations(connection, transaction, ultexLineId, treatmentId, ["4.00", "6.00"], additions, [""]);
        }
    }

    private static int EnsureManufacturer(SqliteConnection connection, SqliteTransaction transaction, string name) =>
        EnsureNamedEntity(connection, transaction, "Manufacturers", name);

    private static int EnsureTreatment(SqliteConnection connection, SqliteTransaction transaction, string name) =>
        EnsureNamedEntity(connection, transaction, "Treatments", name);

    private static int EnsureNamedEntity(SqliteConnection connection, SqliteTransaction transaction, string table, string name)
    {
        using SqliteCommand insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = $"INSERT OR IGNORE INTO {table}(Name) VALUES ($name);";
        insert.Parameters.AddWithValue("$name", name);
        insert.ExecuteNonQuery();

        using SqliteCommand select = connection.CreateCommand();
        select.Transaction = transaction;
        select.CommandText = $"SELECT Id FROM {table} WHERE Name = $name;";
        select.Parameters.AddWithValue("$name", name);
        return Convert.ToInt32(select.ExecuteScalar());
    }

    private static int EnsureLensLine(SqliteConnection connection, SqliteTransaction transaction, int manufacturerId, string name, bool hasSide)
    {
        using SqliteCommand insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText =
        """
        INSERT OR IGNORE INTO LensLines(ManufacturerId, Name, HasSide)
        VALUES ($manufacturerId, $name, $hasSide);
        """;
        insert.Parameters.AddWithValue("$manufacturerId", manufacturerId);
        insert.Parameters.AddWithValue("$name", name);
        insert.Parameters.AddWithValue("$hasSide", hasSide ? 1 : 0);
        insert.ExecuteNonQuery();

        using SqliteCommand select = connection.CreateCommand();
        select.Transaction = transaction;
        select.CommandText = "SELECT Id FROM LensLines WHERE ManufacturerId = $manufacturerId AND Name = $name;";
        select.Parameters.AddWithValue("$manufacturerId", manufacturerId);
        select.Parameters.AddWithValue("$name", name);
        return Convert.ToInt32(select.ExecuteScalar());
    }

    private static void SeedRuleCombinations(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int lensLineId,
        int treatmentId,
        IEnumerable<string> bases,
        IEnumerable<string> additions,
        IEnumerable<string> sides)
    {
        foreach (string baseValue in bases)
        foreach (string addition in additions)
        foreach (string side in sides)
        {
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText =
            """
            INSERT OR IGNORE INTO LensCatalogRules
                (LensLineId, TreatmentId, BaseValue, AdditionValue, Side)
            VALUES
                ($line, $treatment, $base, $addition, $side);
            """;
            command.Parameters.AddWithValue("$line", lensLineId);
            command.Parameters.AddWithValue("$treatment", treatmentId);
            command.Parameters.AddWithValue("$base", baseValue);
            command.Parameters.AddWithValue("$addition", addition);
            command.Parameters.AddWithValue("$side", side);
            command.ExecuteNonQuery();
        }
    }


    private static void EnsureColumn(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string tableName,
        string columnName,
        string columnDefinition)
    {
        using SqliteCommand check = connection.CreateCommand();
        check.Transaction = transaction;
        check.CommandText = $"PRAGMA table_info({tableName});";

        using SqliteDataReader reader = check.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        using SqliteCommand alter = connection.CreateCommand();
        alter.Transaction = transaction;
        alter.CommandText = $"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnDefinition};";
        alter.ExecuteNonQuery();
    }

    private static void ExecuteNonQuery(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static string GenerateSalt() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));

    private static string HashPassword(string password, string salt)
    {
        byte[] saltBytes = Convert.FromBase64String(salt);
        byte[] passwordHash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            saltBytes,
            100_000,
            HashAlgorithmName.SHA256,
            32);

        return Convert.ToBase64String(passwordHash);
    }
}
