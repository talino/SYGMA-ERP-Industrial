using Microsoft.Data.Sqlite;
using SYGMA.Desktop.Models;
using System.Globalization;

namespace SYGMA.Desktop.Data;

public static class StockRepository
{
    private static SqliteConnection Open()
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=DatabaseService.CurrentDatabasePath, Mode=SqliteOpenMode.ReadWrite, ForeignKeys=true }.ToString());
        try { c.Open(); using var cmd=c.CreateCommand(); cmd.CommandText="""
            CREATE TABLE IF NOT EXISTS StockManualAudit (
                MovementId INTEGER PRIMARY KEY REFERENCES StockMovements(Id),
                ReversesMovementId INTEGER UNIQUE REFERENCES StockManualAudit(MovementId)
            );
            """; cmd.ExecuteNonQuery(); return c; }
        catch { c.Dispose(); throw; }
    }
    private static SqliteCommand Cmd(SqliteConnection c, SqliteTransaction? t, string sql, params (string Key,object Value)[] args)
    {
        var cmd=c.CreateCommand(); cmd.Transaction=t; cmd.CommandText=sql;
        foreach(var (key,value) in args) cmd.Parameters.AddWithValue(key,value); return cmd;
    }
    private static decimal D(SqliteDataReader r,int n)=>Convert.ToDecimal(r.GetValue(n),CultureInfo.InvariantCulture);
    public static List<StockRecord> GetStock()
    { SecurityService.Require("Stock",SecurityService.Read); 
        using var c=Open(); using var cmd=Cmd(c,null,"""
            SELECT p.Id,p.Name,p.Barcode,COALESCE(p.Unit,'UN'),COALESCE(i.Quantity,0),p.MinimumStock,p.MaximumStock,p.CostPrice,COALESCE(p.Location,''),p.Active
            FROM Products p LEFT JOIN Inventory i ON i.ProductId=p.Id ORDER BY p.Name COLLATE NOCASE,p.Id
            """); using var r=cmd.ExecuteReader(); var list=new List<StockRecord>();
        while(r.Read()) list.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3),D(r,4),D(r,5),D(r,6),D(r,7),r.GetString(8),r.GetInt64(9)==1));
        return list;
    }
    public static List<StockEvent> GetHistory()
    { SecurityService.Require("Stock",SecurityService.Read); 
        using var c=Open(); using var cmd=Cmd(c,null,"""
            SELECT sm.Id,sm.ProductId,p.Name,p.Barcode,sm.MovementType,sm.Quantity,sm.PreviousQuantity,sm.NewQuantity,
                COALESCE(sm.BatchNumber,''),COALESCE(sm.Notes,''),sm.CreatedAt,COALESCE(u.Name,'Não identificado'),
                a.MovementId IS NOT NULL,a.ReversesMovementId, EXISTS(SELECT 1 FROM StockManualAudit x WHERE x.ReversesMovementId=sm.Id)
            FROM StockMovements sm JOIN Products p ON p.Id=sm.ProductId LEFT JOIN Users u ON u.Id=sm.UserId
            LEFT JOIN StockManualAudit a ON a.MovementId=sm.Id ORDER BY sm.Id DESC
            """); using var r=cmd.ExecuteReader(); var list=new List<StockEvent>();
        while(r.Read()) list.Add(new(r.GetInt64(0),r.GetInt64(1),r.GetString(2),r.GetString(3),r.GetString(4),D(r,5),D(r,6),D(r,7),r.GetString(8),r.GetString(9),r.GetString(10),r.GetString(11),r.GetInt64(12)==1,r.IsDBNull(13)?null:r.GetInt64(13),r.GetInt64(14)==1));
        return list;
    }
    private static (decimal Balance,bool Active,string Unit) ReadBalance(SqliteConnection c,SqliteTransaction t,long id)
    {
        using var cmd=Cmd(c,t,"SELECT COALESCE(i.Quantity,0),p.Active,COALESCE(p.Unit,'UN') FROM Products p LEFT JOIN Inventory i ON i.ProductId=p.Id WHERE p.Id=$id",("$id",id));
        using var r=cmd.ExecuteReader(); if(!r.Read()) throw new InvalidOperationException("Produto não encontrado.");
        return (D(r,0),r.GetInt64(1)==1,r.GetString(2));
    }
    private static void CheckUser(SqliteConnection c,SqliteTransaction t,UserSession user,bool admin=false)
    {
        using var cmd=Cmd(c,t,"SELECT Role FROM Users WHERE Id=$id AND Active=1",("$id",user.Id));
        string? role=cmd.ExecuteScalar() as string;
        if(role==null || (admin && !role.Equals("ADMIN",StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException("Usuário sem autorização para esta operação.");
    }
    private static void Validate(decimal value,string unit)
    {
        if(value<0 || value>999999999m || decimal.Round(value,3)!=value) throw new InvalidOperationException("Quantidade deve ser de 0 a 999.999.999, com até 3 casas decimais.");
        if(unit.Trim().Equals("UN",StringComparison.OrdinalIgnoreCase) && decimal.Truncate(value)!=value) throw new InvalidOperationException("Produtos em UN exigem quantidade inteira.");
    }
    public static long Move(UserSession user,long id,decimal expected,string operation,decimal quantity,string batch,string notes)
    { SecurityService.Require("Stock",SecurityService.Write); 
        using var c=Open(); using var t=c.BeginTransaction(deferred:false); CheckUser(c,t,user);
        var p=ReadBalance(c,t,id); if(!p.Active) throw new InvalidOperationException("Produto inativo. Reative antes de movimentar.");
        if(p.Balance!=expected) throw new InvalidOperationException("O saldo mudou. Atualize a tela e confira a quantidade novamente.");
        Validate(quantity,p.Unit);
        decimal next=operation switch { "ENTRADA"=>p.Balance+quantity,"SAIDA"=>p.Balance-quantity,"AJUSTE" or "INVENTARIO"=>quantity,_=>throw new InvalidOperationException("Operação inválida.") };
        if(next<0) throw new InvalidOperationException("Saldo insuficiente. Estoque negativo não permitido.");
        Validate(next,p.Unit);
        if(next==p.Balance) throw new InvalidOperationException("Não há alteração de saldo para registrar.");
        if(string.IsNullOrWhiteSpace(notes)) throw new InvalidOperationException("Informe a justificativa da movimentação.");
        long move=Write(c,t,user,id,operation,p.Balance,next,batch.Trim(),notes.Trim(),null); t.Commit(); return move;
    }
    public static long Reverse(UserSession user,long movementId,string notes)
    { SecurityService.Require("Stock",SecurityService.Write); 
        if(string.IsNullOrWhiteSpace(notes)) throw new InvalidOperationException("Informe o motivo do estorno.");
        using var c=Open(); using var t=c.BeginTransaction(deferred:false); CheckUser(c,t,user,true);
        long product; decimal before,after;
        using(var cmd=Cmd(c,t,"""
            SELECT sm.ProductId,sm.PreviousQuantity,sm.NewQuantity FROM StockMovements sm JOIN StockManualAudit a ON a.MovementId=sm.Id
            WHERE sm.Id=$id AND a.ReversesMovementId IS NULL AND NOT EXISTS(SELECT 1 FROM StockManualAudit x WHERE x.ReversesMovementId=sm.Id)
            AND sm.Id=(SELECT MAX(s.Id) FROM StockMovements s WHERE s.ProductId=sm.ProductId)
            """,("$id",movementId)))
        using(var r=cmd.ExecuteReader()) {if(!r.Read()) throw new InvalidOperationException("Só é possível estornar a última movimentação manual do produto, se ainda não estornada.");product=r.GetInt64(0);before=D(r,1);after=D(r,2);}
        var p=ReadBalance(c,t,product); if(p.Balance!=after) throw new InvalidOperationException("O saldo atual não coincide com a movimentação.");
        Validate(before,p.Unit);
        long move=Write(c,t,user,product,"ESTORNO MANUAL",after,before,"",$"Estorno #{movementId}: {notes.Trim()}",movementId);t.Commit();return move;
    }
    private static long Write(SqliteConnection c,SqliteTransaction t,UserSession user,long product,string operation,decimal before,decimal after,string batch,string notes,long? reverses)
    {
        using(var cmd=Cmd(c,t,"""
            INSERT INTO Inventory(ProductId,Quantity,UpdatedAt) VALUES($p,$next,CURRENT_TIMESTAMP)
            ON CONFLICT(ProductId) DO UPDATE SET Quantity=excluded.Quantity,UpdatedAt=excluded.UpdatedAt;
            """,("$p",product),("$next",(double)after)))cmd.ExecuteNonQuery();
        // Mantém a coluna legada sincronizada apenas para o produto movimentado.
        using(var cmd=Cmd(c,t,"UPDATE Products SET Quantity=$next WHERE Id=$p",("$p",product),("$next",(double)after)))cmd.ExecuteNonQuery();
        using(var cmd=Cmd(c,t,"""
            INSERT INTO StockMovements(ProductId,UserId,MovementType,Quantity,PreviousQuantity,NewQuantity,BatchNumber,Notes)
            VALUES($p,$user,$op,$qty,$before,$after,$batch,$notes);
            """,("$p",product),("$user",user.Id),("$op",operation),("$qty",(double)Math.Abs(after-before)),("$before",(double)before),("$after",(double)after),("$batch",batch),("$notes",notes)))cmd.ExecuteNonQuery();
        long id;using(var cmd=Cmd(c,t,"SELECT last_insert_rowid()"))id=Convert.ToInt64(cmd.ExecuteScalar(),CultureInfo.InvariantCulture);
        using(var cmd=Cmd(c,t,"INSERT INTO StockManualAudit(MovementId,ReversesMovementId) VALUES($id,$reverses)",("$id",id),("$reverses",reverses.HasValue?(object)reverses.Value:DBNull.Value)))cmd.ExecuteNonQuery();
        return id;
    }
}
