using Microsoft.Data.Sqlite;
using SYGMA.Desktop.Models;
using System.Globalization;

namespace SYGMA.Desktop.Data;
public static class ProductRepository
{
    private static SqliteConnection Open()
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=DatabaseService.CurrentDatabasePath, Mode=SqliteOpenMode.ReadWrite, ForeignKeys=true }.ToString());
        try { c.Open(); using var cmd=c.CreateCommand(); cmd.CommandText="CREATE TABLE IF NOT EXISTS ProductPreferredSupplier (ProductId INTEGER PRIMARY KEY REFERENCES Products(Id), SupplierId INTEGER NOT NULL REFERENCES Suppliers(Id));"; cmd.ExecuteNonQuery(); return c; }
        catch { c.Dispose(); throw; }
    }
    public static List<Product> GetAll()
    { SecurityService.Require("Products",SecurityService.Read); 
        using var c=Open(); using var cmd=c.CreateCommand();
        cmd.CommandText="""
        SELECT p.Id, COALESCE(p.CatalogRuleId,0), p.Barcode, p.InternalCode, p.Name, p.Category,
          m.Name,l.Name,COALESCE(t.Name,p.Treatment),r.BaseValue,COALESCE(r.AdditionValue,p.AdditionValue),r.Side,
          p.Material,p.LensIndex,p.Diameter,p.Thickness,p.Location,p.Unit,p.MinimumStock,p.MaximumStock,p.CostPrice,p.SalePrice,
          COALESCE(i.Quantity,0),p.Active,COALESCE(ps.SupplierId,0),s.Name
        FROM Products p LEFT JOIN LensCatalogRules r ON r.Id=p.CatalogRuleId
        LEFT JOIN LensLines l ON l.Id=r.LensLineId LEFT JOIN Manufacturers m ON m.Id=l.ManufacturerId
        LEFT JOIN Treatments t ON t.Id=r.TreatmentId LEFT JOIN Inventory i ON i.ProductId=p.Id
        LEFT JOIN ProductPreferredSupplier ps ON ps.ProductId=p.Id LEFT JOIN Suppliers s ON s.Id=ps.SupplierId
        ORDER BY p.Name COLLATE NOCASE,p.Id
        """;
        using var r=cmd.ExecuteReader(); var list=new List<Product>();
        while(r.Read()) {
            string S(int n)=>r.IsDBNull(n)?"":r.GetString(n);
            decimal D(int n)=>r.IsDBNull(n)?0:Convert.ToDecimal(r.GetValue(n),CultureInfo.InvariantCulture);
            list.Add(new Product{Id=r.GetInt64(0),RuleId=r.GetInt64(1),Barcode=S(2),InternalCode=S(3),Name=S(4),Category=S(5),Manufacturer=S(6),Line=S(7),Treatment=S(8),Base=S(9),Addition=S(10),Side=S(11),Material=S(12),Index=S(13),Diameter=S(14),Thickness=S(15),Location=S(16),Unit=S(17),Minimum=D(18),Maximum=D(19),Cost=D(20),Sale=D(21),Stock=D(22),Active=r.GetInt64(23)==1,SupplierId=r.GetInt64(24),Supplier=S(25)});
        }
        return list;
    }
    public static List<OpticalRule> Rules()
    { SecurityService.Require("Products",SecurityService.Read); 
        using var c=Open(); using var cmd=c.CreateCommand();
        cmd.CommandText="SELECT r.Id,m.Name,l.Name,t.Name,r.BaseValue,r.AdditionValue,r.Side,(r.Active=1 AND l.Active=1 AND m.Active=1 AND t.Active=1) FROM LensCatalogRules r JOIN LensLines l ON l.Id=r.LensLineId JOIN Manufacturers m ON m.Id=l.ManufacturerId JOIN Treatments t ON t.Id=r.TreatmentId ORDER BY m.Name,l.Name,t.Name,r.BaseValue,r.AdditionValue,r.Side";
        using var r=cmd.ExecuteReader(); var list=new List<OpticalRule>();
        while(r.Read()) list.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetString(6),r.GetInt64(7)==1));
        return list;
    }
    public static List<ProductSupplier> Suppliers()
    { SecurityService.Require("Products",SecurityService.Read); 
        using var c=Open(); using var cmd=c.CreateCommand(); cmd.CommandText="SELECT Id,Name,Active FROM Suppliers ORDER BY Name";
        var list=new List<ProductSupplier>{new(0,"Sem fornecedor preferencial",true)}; using var r=cmd.ExecuteReader();
        while(r.Read()) list.Add(new(r.GetInt64(0),r.GetString(1),r.GetInt64(2)==1)); return list;
    }
    private static SqliteCommand Command(SqliteConnection c,SqliteTransaction tx,string sql,params (string Key,object Value)[] args)
    {
        var cmd=c.CreateCommand();cmd.Transaction=tx;cmd.CommandText=sql;
        foreach(var (key,value) in args) cmd.Parameters.AddWithValue(key,value);return cmd;
    }
    private static long Scalar(SqliteConnection c,SqliteTransaction tx,string sql,params (string Key,object Value)[] args)
    { using var cmd=Command(c,tx,sql,args);return Convert.ToInt64(cmd.ExecuteScalar()??0,CultureInfo.InvariantCulture); }
    private static void Exec(SqliteConnection c,SqliteTransaction tx,string sql,params (string Key,object Value)[] args)
    {using var cmd=Command(c,tx,sql,args);cmd.ExecuteNonQuery();}
    public static long CreateRule(string manufacturer,string line,string treatment,string baseValue,string addition,string side,bool hasSide)
    { SecurityService.Require("Products",SecurityService.Write); 
        manufacturer=manufacturer.Trim();line=line.Trim();treatment=treatment.Trim();side=side.Trim().ToUpperInvariant();
        if(new[]{manufacturer,line,treatment}.Any(s=>s.Length==0||s.Length>100)) throw new ArgumentException("Informe fabricante, linha e tratamento (até 100 caracteres).");
        string Normalize(string s){if(!decimal.TryParse(s.Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var n)||n<0||n>99||decimal.Round(n,2)!=n)throw new ArgumentException("Base e adição: informe valores de 0 a 99 com até duas casas decimais.");return n.ToString("0.00",CultureInfo.InvariantCulture);}
        baseValue=Normalize(baseValue);addition=Normalize(addition);
        if(hasSide ? side is not ("D" or "E") : side!="") throw new ArgumentException("Informe D ou E para linha com lado; deixe vazio para linha sem lado.");
        using var c=Open(); using var tx=c.BeginTransaction();
        Exec(c,tx,"INSERT INTO Manufacturers(Name) VALUES($n) ON CONFLICT(Name) DO NOTHING",("$n",manufacturer));
        long mid=Scalar(c,tx,"SELECT Id FROM Manufacturers WHERE Name=$n AND Active=1",("$n",manufacturer));if(mid==0)throw new InvalidOperationException("Fabricante inativo.");
        Exec(c,tx,"INSERT INTO LensLines(ManufacturerId,Name,HasSide) VALUES($m,$n,$s) ON CONFLICT(ManufacturerId,Name) DO NOTHING",("$m",mid),("$n",line),("$s",hasSide?1:0));
        long lid=Scalar(c,tx,"SELECT Id FROM LensLines WHERE ManufacturerId=$m AND Name=$n AND HasSide=$s AND Active=1",("$m",mid),("$n",line),("$s",hasSide?1:0));if(lid==0)throw new InvalidOperationException("Linha inativa ou configuração de lado diferente da linha já cadastrada.");
        Exec(c,tx,"INSERT INTO Treatments(Name) VALUES($n) ON CONFLICT(Name) DO NOTHING",("$n",treatment));
        long tid=Scalar(c,tx,"SELECT Id FROM Treatments WHERE Name=$n AND Active=1",("$n",treatment));if(tid==0)throw new InvalidOperationException("Tratamento inativo.");
        Exec(c,tx,"INSERT INTO LensCatalogRules(LensLineId,TreatmentId,BaseValue,AdditionValue,Side) VALUES($l,$t,$b,$a,$s) ON CONFLICT(LensLineId,TreatmentId,BaseValue,AdditionValue,Side) DO NOTHING",("$l",lid),("$t",tid),("$b",baseValue),("$a",addition),("$s",side));
        long id=Scalar(c,tx,"SELECT Id FROM LensCatalogRules WHERE LensLineId=$l AND TreatmentId=$t AND BaseValue=$b AND AdditionValue=$a AND Side=$s AND Active=1",("$l",lid),("$t",tid),("$b",baseValue),("$a",addition),("$s",side));if(id==0)throw new InvalidOperationException("Combinação inativa.");tx.Commit();return id;
    }
    public static void Save(Product p)
    { SecurityService.Require("Products",SecurityService.Write); 
        p.Name=p.Name.Trim();p.Barcode=p.Barcode.Trim();p.Unit=p.Unit.Trim();
        if(p.Name.Length==0||p.Unit.Length==0)throw new ArgumentException("Informe nome e unidade.");
        if(p.Barcode.Length==0||p.Barcode.Length>24||p.Barcode.Any(ch=>ch<32||ch>126))throw new ArgumentException("Código de barras: 1 a 24 caracteres ASCII imprimíveis (Code 128 B).");
        if(p.Minimum<0||p.Maximum<0||p.Cost<0||p.Sale<0||(p.Maximum>0&&p.Maximum<p.Minimum))throw new ArgumentException("Valores não negativos; estoque máximo deve ser maior ou igual ao mínimo, ou zero (sem limite).");
        using var c=Open();using var tx=c.BeginTransaction();
        if(Scalar(c,tx,"SELECT COUNT(*) FROM Products WHERE Barcode=$b COLLATE NOCASE AND Id<>$id",("$b",p.Barcode),("$id",p.Id))>0)throw new ArgumentException("Código de barras já cadastrado, inclusive em produto inativo.");
        if(p.Id==0){
            if(Scalar(c,tx,"SELECT COUNT(*) FROM LensCatalogRules r JOIN LensLines l ON l.Id=r.LensLineId JOIN Manufacturers m ON m.Id=l.ManufacturerId JOIN Treatments t ON t.Id=r.TreatmentId WHERE r.Id=$r AND r.Active=1 AND l.Active=1 AND m.Active=1 AND t.Active=1",("$r",p.RuleId))!=1)throw new ArgumentException("Selecione uma combinação óptica ativa.");
            if(Scalar(c,tx,"SELECT COUNT(*) FROM Products WHERE CatalogRuleId=$r",("$r",p.RuleId))>0)throw new ArgumentException("Já existe produto para esta combinação, inclusive inativo. Edite o cadastro existente ou crie outra combinação.");
        } else if(Scalar(c,tx,"SELECT COUNT(*) FROM Products WHERE Id=$id AND Barcode=$b AND COALESCE(CatalogRuleId,0)=$r",("$id",p.Id),("$b",p.Barcode),("$r",p.RuleId))!=1)throw new InvalidOperationException("Cadastro alterado ou código/combinação divergente. Atualize a lista.");
        if(p.SupplierId!=0 && Scalar(c,tx,"SELECT COUNT(*) FROM Suppliers WHERE Id=$s AND (Active=1 OR Id=COALESCE((SELECT SupplierId FROM ProductPreferredSupplier WHERE ProductId=$id),0))",("$s",p.SupplierId),("$id",p.Id))!=1)throw new ArgumentException("Selecione um fornecedor ativo.");
        var fields=new (string Key,object Value)[]{("$name",p.Name),("$code",p.InternalCode),("$material",p.Material),("$idx",p.Index),("$dia",p.Diameter),("$thick",p.Thickness),("$loc",p.Location),("$unit",p.Unit),("$min",(double)p.Minimum),("$max",(double)p.Maximum),("$cost",(double)p.Cost),("$sale",(double)p.Sale),("$active",p.Active?1:0)};
        long id=p.Id;
        if(id==0){
            Exec(c,tx,"INSERT INTO Products(Barcode,InternalCode,Name,Category,Material,LensIndex,Diameter,Thickness,Location,Unit,MinimumStock,MaximumStock,CostPrice,SalePrice,Active,CatalogRuleId,Quantity) VALUES($barcode,$code,$name,'LENTE',$material,$idx,$dia,$thick,$loc,$unit,$min,$max,$cost,$sale,$active,$rule,0)",fields.Concat(new (string,object)[]{("$barcode",p.Barcode),("$rule",p.RuleId)}).ToArray());
            id=Scalar(c,tx,"SELECT last_insert_rowid()");Exec(c,tx,"INSERT INTO Inventory(ProductId,Quantity) VALUES($id,0)",("$id",id));
        }else{
            Exec(c,tx,"UPDATE Products SET Name=$name,InternalCode=$code,Material=$material,LensIndex=$idx,Diameter=$dia,Thickness=$thick,Location=$loc,Unit=$unit,MinimumStock=$min,MaximumStock=$max,CostPrice=$cost,SalePrice=$sale,Active=$active WHERE Id=$id",fields.Append(("$id",(object)id)).ToArray());
        }
        if(p.SupplierId==0)Exec(c,tx,"DELETE FROM ProductPreferredSupplier WHERE ProductId=$id",("$id",id));
        else Exec(c,tx,"INSERT INTO ProductPreferredSupplier(ProductId,SupplierId) VALUES($id,$s) ON CONFLICT(ProductId) DO UPDATE SET SupplierId=excluded.SupplierId",("$id",id),("$s",p.SupplierId));
        tx.Commit();p.Id=id;
    }
    public static void SetActive(long id,bool active)
    { SecurityService.Require("Products",SecurityService.Write); using var c=Open();using var tx=c.BeginTransaction();Exec(c,tx,"UPDATE Products SET Active=$a WHERE Id=$id",("$a",active?1:0),("$id",id));tx.Commit();}
    public static List<string> History(long id)
    { SecurityService.Require("Products",SecurityService.Read); 
        using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT CreatedAt,MovementType,Quantity,PreviousQuantity,NewQuantity FROM StockMovements WHERE ProductId=$id ORDER BY Id DESC LIMIT 200";cmd.Parameters.AddWithValue("$id",id);using var r=cmd.ExecuteReader();var list=new List<string>();while(r.Read())list.Add($"{BrazilianDate.Display(r.GetString(0))} | {r.GetString(1)} | qtd. {r.GetValue(2)} | {r.GetValue(3)} → {r.GetValue(4)}");return list;
    }
}
