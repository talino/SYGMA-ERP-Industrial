using Microsoft.Data.Sqlite;
using System.Globalization;
namespace SYGMA.Desktop.Data;

public sealed record StockDifference(long Id,string Product,double Legacy,double Official);
public static class IntegrityMaintenance
{
    private static SqliteConnection Open(){var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=DatabaseService.CurrentDatabasePath,Mode=SqliteOpenMode.ReadWrite,ForeignKeys=true}.ToString());c.Open();return c;}
    private static SqliteCommand Cmd(SqliteConnection c,SqliteTransaction? t,string sql){var q=c.CreateCommand();q.Transaction=t;q.CommandText=sql;return q;}
    // Keep the original base schema version 8; track this additive migration separately.
    internal static void Initialize()
    {
        using var c=Open();using var t=c.BeginTransaction(deferred:false);
        using(var q=Cmd(c,t,"SELECT Value FROM AppMetadata WHERE Key='SygmaEnvironment'"))
        {var existing=Convert.ToString(q.ExecuteScalar());if(!string.IsNullOrEmpty(existing)&&existing!=DeploymentMode.EnvironmentId)throw new InvalidOperationException("Banco pertence a outro ambiente.");}
        using(var q=Cmd(c,t,"SELECT Value FROM AppMetadata WHERE Key='SygmaMaintenanceVersion'"))
        {var existing=Convert.ToString(q.ExecuteScalar());if(!string.IsNullOrEmpty(existing)&&existing!="1")throw new InvalidOperationException("Versão de manutenção incompatível.");}
        using(var q=Cmd(c,t,"""
            INSERT OR IGNORE INTO AppMetadata(Key,Value) VALUES('SygmaEnvironment',$env);
            CREATE INDEX IF NOT EXISTS IX_Maint_Stock_Product_Id ON StockMovements(ProductId,Id DESC);
            CREATE INDEX IF NOT EXISTS IX_Maint_Purchase_Supplier ON PurchaseOrders(SupplierId);
            CREATE INDEX IF NOT EXISTS IX_Maint_Purchase_Items ON PurchaseOrderItems(PurchaseOrderId,ProductId);
            CREATE INDEX IF NOT EXISTS IX_Maint_Sales_Customer ON SalesOrders(CustomerId);
            CREATE INDEX IF NOT EXISTS IX_Maint_Sales_Items ON SalesOrderItems(SalesOrderId,ProductId);
            INSERT OR IGNORE INTO AppMetadata(Key,Value) VALUES('SygmaMaintenanceVersion','1');
            """)){q.Parameters.AddWithValue("$env",DeploymentMode.EnvironmentId);q.ExecuteNonQuery();}
        t.Commit();
    }
    private static List<StockDifference> Read(SqliteConnection c,SqliteTransaction? t)
    {
        using var q=Cmd(c,t,"SELECT p.Id,p.Name,p.Quantity,i.Quantity FROM Products p JOIN Inventory i ON i.ProductId=p.Id WHERE p.Quantity<>i.Quantity ORDER BY p.Id");using var r=q.ExecuteReader();var result=new List<StockDifference>();while(r.Read())result.Add(new(r.GetInt64(0),r.GetString(1),r.GetDouble(2),r.GetDouble(3)));return result;
    }
    public static List<StockDifference> Preview(){SecurityService.Require("Settings");using var c=Open();return Read(c,null);}
    public static int Reconcile(IReadOnlyList<StockDifference> expected)
    {
        SecurityService.Require("Settings");using var c=Open();using var t=c.BeginTransaction(deferred:false);
        var rows=Read(c,t);if(!rows.SequenceEqual(expected))throw new InvalidOperationException("Os saldos mudaram. Atualize a conferência antes de confirmar.");
        foreach(var row in rows){if(!double.IsFinite(row.Official)||row.Official<0)throw new InvalidOperationException("Saldo oficial inválido. Confira o inventário.");using(var q=Cmd(c,t,"UPDATE Products SET Quantity=$q WHERE Id=$id")){q.Parameters.AddWithValue("$q",row.Official);q.Parameters.AddWithValue("$id",row.Id);if(q.ExecuteNonQuery()!=1)throw new InvalidOperationException("Produto não encontrado.");}
            using(var q=Cmd(c,t,"INSERT INTO SecurityAudit(UserId,Action,Details,CreatedAt) VALUES($u,'ESTOQUE_RECONCILIADO',$d,$t)")){q.Parameters.AddWithValue("$u",SecurityService.Current!.Id);q.Parameters.AddWithValue("$d",FormattableString.Invariant($"Produto {row.Id}: legado {row.Legacy} -> {row.Official}; Inventory inalterado"));q.Parameters.AddWithValue("$t",DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture));q.ExecuteNonQuery();}}
        t.Commit();return rows.Count;
    }
}
