using Microsoft.Data.Sqlite;
using SYGMA.Desktop.Models;
using System.Globalization;
namespace SYGMA.Desktop.Data;

public sealed record ProductionProduct(long Id,string Name,string Barcode,decimal Balance,bool Active)
{ public string Display=> $"{Name} • {Barcode}"; }
public sealed record ProductionOrder(long Id,string Number,long ProductId,string Product,string Barcode,string Status,string Stage,int Planned,int Good,int Rejected,string Batch,string Expected,string Notes,string MaterialNotes,string QualityNotes,string Created,string Operator,long? MovementId)
{ public int NotProduced=>Math.Max(0,Planned-Good-Rejected); }
public sealed record ProductionEvent(string Date,string Operator,string Stage,string Notes);

public static class ProductionRepository
{
    private static SqliteConnection Open()
    {
        var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=DatabaseService.CurrentDatabasePath,Mode=SqliteOpenMode.ReadWrite,ForeignKeys=true}.ToString());
        try { c.Open(); using var cmd=c.CreateCommand();cmd.CommandText="""
            CREATE TABLE IF NOT EXISTS ProductionDetails(
                OrderId INTEGER PRIMARY KEY REFERENCES ProductionOrders(Id),
                Number TEXT NOT NULL UNIQUE, ProductId INTEGER NOT NULL REFERENCES Products(Id),
                Planned INTEGER NOT NULL CHECK(Planned>0), Good INTEGER NOT NULL DEFAULT 0 CHECK(Good>=0),
                Rejected INTEGER NOT NULL DEFAULT 0 CHECK(Rejected>=0),
                Stage TEXT NOT NULL DEFAULT 'PLANEJAMENTO', Batch TEXT NOT NULL, Expected TEXT NOT NULL DEFAULT '',
                Notes TEXT NOT NULL DEFAULT '', MaterialNotes TEXT NOT NULL DEFAULT '', QualityNotes TEXT NOT NULL DEFAULT '',
                CreatedBy INTEGER NOT NULL REFERENCES Users(Id), MovementId INTEGER UNIQUE REFERENCES StockMovements(Id),
                ReversalId INTEGER UNIQUE REFERENCES StockMovements(Id), CHECK(Good+Rejected<=Planned)
            );
            CREATE TABLE IF NOT EXISTS ProductionEvents(
                Id INTEGER PRIMARY KEY AUTOINCREMENT, OrderId INTEGER NOT NULL REFERENCES ProductionDetails(OrderId),
                UserId INTEGER NOT NULL REFERENCES Users(Id), Stage TEXT NOT NULL, Notes TEXT NOT NULL,
                CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
            );
            """;cmd.ExecuteNonQuery();return c;}catch{c.Dispose();throw;}
    }
    private static SqliteCommand Cmd(SqliteConnection c,SqliteTransaction? t,string sql,params (string Key,object Value)[] args)
    {var cmd=c.CreateCommand();cmd.Transaction=t;cmd.CommandText=sql;foreach(var (k,v) in args)cmd.Parameters.AddWithValue(k,v);return cmd;}
    private static int Exec(SqliteConnection c,SqliteTransaction t,string sql,params (string Key,object Value)[] args){using var cmd=Cmd(c,t,sql,args);return cmd.ExecuteNonQuery();}
    private static long Last(SqliteConnection c,SqliteTransaction t){using var cmd=Cmd(c,t,"SELECT last_insert_rowid()");return Convert.ToInt64(cmd.ExecuteScalar(),CultureInfo.InvariantCulture);}
    private static void User(SqliteConnection c,SqliteTransaction t,UserSession user,bool admin=false)
    {using var cmd=Cmd(c,t,"SELECT Role FROM Users WHERE Id=$id AND Active=1",("$id",user.Id));var role=cmd.ExecuteScalar() as string;if(role==null||(admin&&!role.Equals("ADMIN",StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Usuário sem autorização.");}
    private static decimal D(SqliteDataReader r,int i)=>Convert.ToDecimal(r.GetValue(i),CultureInfo.InvariantCulture);
    private const string Query="""
        SELECT o.Id,d.Number,d.ProductId,p.Name,p.Barcode,o.Status,d.Stage,d.Planned,d.Good,d.Rejected,d.Batch,d.Expected,d.Notes,d.MaterialNotes,d.QualityNotes,o.CreatedAt,COALESCE(u.Name,''),d.MovementId
        FROM ProductionOrders o JOIN ProductionDetails d ON d.OrderId=o.Id JOIN Products p ON p.Id=d.ProductId LEFT JOIN Users u ON u.Id=d.CreatedBy
        """;
    private static ProductionOrder Row(SqliteDataReader r)=>new(r.GetInt64(0),r.GetString(1),r.GetInt64(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetString(6),r.GetInt32(7),r.GetInt32(8),r.GetInt32(9),r.GetString(10),r.GetString(11),r.GetString(12),r.GetString(13),r.GetString(14),r.GetString(15),r.GetString(16),r.IsDBNull(17)?null:r.GetInt64(17));
    private static ProductionOrder Read(SqliteConnection c,SqliteTransaction t,long id){using var cmd=Cmd(c,t,Query+" WHERE o.Id=$id",("$id",id));using var r=cmd.ExecuteReader();if(!r.Read())throw new InvalidOperationException("Ordem não encontrada ou legada sem detalhes.");return Row(r);}
    public static List<ProductionOrder> Orders(){ SecurityService.Require("Production",SecurityService.Read); using var c=Open();using var cmd=Cmd(c,null,Query+" ORDER BY o.Id DESC");using var r=cmd.ExecuteReader();var l=new List<ProductionOrder>();while(r.Read())l.Add(Row(r));return l;}
    public static List<ProductionProduct> Products(){ SecurityService.Require("Production",SecurityService.Read); using var c=Open();using var cmd=Cmd(c,null,"SELECT p.Id,p.Name,p.Barcode,COALESCE(i.Quantity,0),p.Active FROM Products p LEFT JOIN Inventory i ON i.ProductId=p.Id WHERE p.CatalogRuleId IS NOT NULL AND UPPER(TRIM(p.Unit))='UN' ORDER BY p.Name,p.Id");using var r=cmd.ExecuteReader();var l=new List<ProductionProduct>();while(r.Read())l.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),D(r,3),r.GetInt64(4)==1));return l;}
    public static List<ProductionEvent> Events(long id){ SecurityService.Require("Production",SecurityService.Read); using var c=Open();using var cmd=Cmd(c,null,"SELECT e.CreatedAt,COALESCE(u.Name,''),e.Stage,e.Notes FROM ProductionEvents e LEFT JOIN Users u ON u.Id=e.UserId WHERE e.OrderId=$id ORDER BY e.Id DESC",("$id",id));using var r=cmd.ExecuteReader();var l=new List<ProductionEvent>();while(r.Read())l.Add(new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3)));return l;}
    private static void Event(SqliteConnection c,SqliteTransaction t,UserSession user,long id,string stage,string notes)=>Exec(c,t,"INSERT INTO ProductionEvents(OrderId,UserId,Stage,Notes) VALUES($id,$u,$s,$n)",("$id",id),("$u",user.Id),("$s",stage),("$n",notes));
    private static decimal Balance(SqliteConnection c,SqliteTransaction t,long id,bool active=true)
    {using var cmd=Cmd(c,t,"SELECT COALESCE(i.Quantity,0),p.Active,p.Unit,p.CatalogRuleId FROM Products p LEFT JOIN Inventory i ON i.ProductId=p.Id WHERE p.Id=$id",("$id",id));using var r=cmd.ExecuteReader();if(!r.Read()||(active&&r.GetInt64(1)!=1)||!r.GetString(2).Trim().Equals("UN",StringComparison.OrdinalIgnoreCase)||r.IsDBNull(3))throw new InvalidOperationException("Selecione uma lente cadastrada em UN"+(active?" e ativa.":"."));decimal b=D(r,0);if(b<0||decimal.Truncate(b)!=b||b>999999999m)throw new InvalidOperationException("Saldo inválido para produto em UN. Confira o estoque.");return b;}
    public static void Save(UserSession user,long? id,long product,int planned,string batch,string expected,string notes)
    { SecurityService.Require("Production",SecurityService.Write); 
        batch=batch.Trim();expected=expected.Trim();notes=notes.Trim();if(planned<=0||planned>100000000||batch.Length==0||batch.Length>100)throw new InvalidOperationException("Informe quantidade inteira de 1 a 100.000.000 e lote de até 100 caracteres.");
        if(expected.Length>0&&!DateTime.TryParseExact(expected,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))throw new InvalidOperationException("Previsão inválida. Use DD/MM/AAAA.");
        using var c=Open();using var t=c.BeginTransaction(deferred:false);User(c,t,user);Balance(c,t,product);
        long orderId;
        if(id.HasValue){var o=Read(c,t,id.Value);if(o.Status!="ABERTA")throw new InvalidOperationException("Somente ordens abertas podem ser editadas.");orderId=o.Id;Exec(c,t,"UPDATE ProductionDetails SET ProductId=$p,Planned=$q,Batch=$b,Expected=$e,Notes=$n WHERE OrderId=$id",("$p",product),("$q",planned),("$b",batch),("$e",expected),("$n",notes),("$id",orderId));}
        else {Exec(c,t,"INSERT INTO ProductionOrders(Status) VALUES('ABERTA')");orderId=Last(c,t);string number=$"OP-{DateTime.Now:yyyyMMdd}-{orderId:D4}";Exec(c,t,"INSERT INTO ProductionDetails(OrderId,Number,ProductId,Planned,Batch,Expected,Notes,CreatedBy) VALUES($id,$num,$p,$q,$b,$e,$n,$u)",("$id",orderId),("$num",number),("$p",product),("$q",planned),("$b",batch),("$e",expected),("$n",notes),("$u",user.Id));}
        Event(c,t,user,orderId,"PLANEJAMENTO",id.HasValue?"Ordem editada":"Ordem criada");t.Commit();
    }
    public static void Advance(UserSession user,long id,string notes)
    { SecurityService.Require("Production",SecurityService.Write); 
        notes=notes.Trim();if(notes.Length==0)throw new InvalidOperationException("Informe o registro da etapa.");using var c=Open();using var t=c.BeginTransaction(deferred:false);User(c,t,user);var o=Read(c,t,id);Balance(c,t,o.ProductId);
        string next=(o.Status,o.Stage) switch{("ABERTA","PLANEJAMENTO")=>"SEPARACAO",("EM_PRODUCAO","SEPARACAO")=>"FABRICACAO",("EM_PRODUCAO","FABRICACAO")=>"QUALIDADE",_=>throw new InvalidOperationException("Não há próxima etapa disponível. Em qualidade, utilize Finalizar.")};
        Exec(c,t,"UPDATE ProductionOrders SET Status='EM_PRODUCAO' WHERE Id=$id",("$id",id));
        Exec(c,t,"UPDATE ProductionDetails SET Stage=$s,MaterialNotes=CASE WHEN $s='FABRICACAO' THEN $n ELSE MaterialNotes END WHERE OrderId=$id",("$s",next),("$n",notes),("$id",id));Event(c,t,user,id,next,notes);t.Commit();
    }
    private static long Move(SqliteConnection c,SqliteTransaction t,UserSession user,ProductionOrder o,decimal before,decimal after,string type,string notes)
    {
        if(after<0||after>999999999m||after==before)throw new InvalidOperationException("Movimentação de produção inválida.");
        Exec(c,t,"INSERT INTO Inventory(ProductId,Quantity,UpdatedAt) VALUES($p,$q,CURRENT_TIMESTAMP) ON CONFLICT(ProductId) DO UPDATE SET Quantity=excluded.Quantity,UpdatedAt=excluded.UpdatedAt",("$p",o.ProductId),("$q",(double)after));
        Exec(c,t,"UPDATE Products SET Quantity=$q WHERE Id=$p",("$q",(double)after),("$p",o.ProductId));
        Exec(c,t,"INSERT INTO StockMovements(ProductId,UserId,MovementType,Quantity,PreviousQuantity,NewQuantity,BatchNumber,Notes) VALUES($p,$u,$type,$q,$b,$a,$lot,$n)",("$p",o.ProductId),("$u",user.Id),("$type",type),("$q",(double)Math.Abs(after-before)),("$b",(double)before),("$a",(double)after),("$lot",o.Batch),("$n",$"{o.Number}: {notes}"));return Last(c,t);
    }
    public static void Finish(UserSession user,long id,int good,int rejected,string notes)
    { SecurityService.Require("Production",SecurityService.Approve); 
        notes=notes.Trim();if(good<0||rejected<0||notes.Length==0)throw new InvalidOperationException("Informe quantidades não negativas e o parecer de qualidade.");using var c=Open();using var t=c.BeginTransaction(deferred:false);User(c,t,user);var o=Read(c,t,id);
        if(o.Status!="EM_PRODUCAO"||o.Stage!="QUALIDADE"||o.MovementId.HasValue)throw new InvalidOperationException("Somente ordens em qualidade podem ser finalizadas.");if((long)good+rejected>o.Planned)throw new InvalidOperationException("Aprovadas + rejeitadas não podem superar o planejado.");
        decimal before=Balance(c,t,o.ProductId);long? movement=good>0?Move(c,t,user,o,before,before+good,"ENTRADA PRODUCAO",notes):null;
        Exec(c,t,"UPDATE ProductionDetails SET Good=$g,Rejected=$r,QualityNotes=$n,Stage='FINALIZADA',MovementId=$m WHERE OrderId=$id",("$g",good),("$r",rejected),("$n",notes),("$m",movement.HasValue?(object)movement.Value:DBNull.Value),("$id",id));Exec(c,t,"UPDATE ProductionOrders SET Status='FINALIZADA' WHERE Id=$id",("$id",id));Event(c,t,user,id,"FINALIZADA",$"Aprovadas: {good}; rejeitadas: {rejected}; não produzidas: {o.Planned-good-rejected}. {notes}");t.Commit();
    }
    public static void Cancel(UserSession user,long id,string reason)
    { SecurityService.Require("Production",SecurityService.Write); 
        reason=reason.Trim();if(reason.Length==0)throw new InvalidOperationException("Informe o motivo.");using var c=Open();using var t=c.BeginTransaction(deferred:false);User(c,t,user,true);var o=Read(c,t,id);if(o.Status is not ("ABERTA" or "EM_PRODUCAO" or "FINALIZADA"))throw new InvalidOperationException("Ordem já cancelada ou situação não suportada.");long? reverse=null;
        if(o.Status=="FINALIZADA"&&o.Good>0){if(!o.MovementId.HasValue)throw new InvalidOperationException("Movimento original não localizado.");decimal before,after;
            using(var cmd=Cmd(c,t,"SELECT PreviousQuantity,NewQuantity FROM StockMovements WHERE Id=$m AND ProductId=$p AND MovementType='ENTRADA PRODUCAO' AND Id=(SELECT MAX(Id) FROM StockMovements WHERE ProductId=$p)",("$m",o.MovementId.Value),("$p",o.ProductId)))using(var r=cmd.ExecuteReader()){if(!r.Read())throw new InvalidOperationException("Há movimentação posterior. Estorno bloqueado.");before=D(r,0);after=D(r,1);}
            if(Balance(c,t,o.ProductId,false)!=after||after-before!=o.Good)throw new InvalidOperationException("Saldo divergente. Estorno bloqueado.");reverse=Move(c,t,user,o,after,before,"ESTORNO PRODUCAO",reason);
        }
        Exec(c,t,"UPDATE ProductionDetails SET Stage='CANCELADA',ReversalId=$r WHERE OrderId=$id",("$r",reverse.HasValue?(object)reverse.Value:DBNull.Value),("$id",id));Exec(c,t,"UPDATE ProductionOrders SET Status='CANCELADA' WHERE Id=$id",("$id",id));Event(c,t,user,id,"CANCELADA",reason);t.Commit();
    }
}
