using Microsoft.Data.Sqlite;
using SYGMA.Desktop.Models;
using System.Data;
using System.Globalization;
using System.IO;

namespace SYGMA.Desktop.Data;

public sealed record ReportColumn(string Title, string Format="text");
public sealed record ReportMetric(string Title, string Value);
public sealed record ReportSeries(string Month, decimal Sales, decimal Purchases);
public sealed record ReportResult(string Title, string Note, ReportColumn[] Columns, DataTable Table, List<ReportMetric> Metrics, List<ReportSeries> Series);

// Reports are read-only. Missing auxiliary tables mean that a module has not yet been initialized.
public static class AnalyticsRepository
{
    private static readonly CultureInfo Pt=CultureInfo.GetCultureInfo("pt-BR");
    public static readonly string[] Sections={"Visão geral","Vendas","Compras","Estoque atual","Produção","Financeiro","Clientes","Curva ABC","Etiquetas"};
    private static ReportColumn C(string title,string format="text")=>new(title,format);
    private static string Money(decimal v)=>v.ToString("C2",Pt);
    private static string Num(decimal v)=>v.ToString("N3",Pt);
    private static string Count(decimal v)=>v.ToString("N0",Pt);
    private static string Percent(decimal v)=>v.ToString("N2",Pt)+"%";
    private static bool Exists(SqliteConnection c,SqliteTransaction t,string name){using var q=c.CreateCommand();q.Transaction=t;q.CommandText="SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=$name";q.Parameters.AddWithValue("$name",name);return Convert.ToInt64(q.ExecuteScalar())>0;}
    private static DataTable Query(SqliteConnection c,SqliteTransaction t,string sql,ReportColumn[] columns,string from,string to,int userId){
        using var q=c.CreateCommand();q.Transaction=t;q.CommandText=sql;
        foreach(var (key,value) in new (string,object)[]{("$from",from),("$to",to),("$user",userId)})if(sql.Contains(key,StringComparison.Ordinal))q.Parameters.AddWithValue(key,value);
        var data=new DataTable();for(int i=0;i<columns.Length;i++)data.Columns.Add("C"+i,columns[i].Format is "money" or "number" or "count" or "percent"?typeof(decimal):typeof(string));
        using var r=q.ExecuteReader();if(r.FieldCount!=columns.Length)throw new InvalidOperationException("Colunas de relatório incompatíveis.");while(r.Read()){var row=data.NewRow();for(int i=0;i<columns.Length;i++){if(r.IsDBNull(i))row[i]=DBNull.Value;else if(data.Columns[i].DataType==typeof(decimal))row[i]=Convert.ToDecimal(r.GetValue(i),CultureInfo.InvariantCulture);else row[i]=Convert.ToString(r.GetValue(i),CultureInfo.InvariantCulture)??"";}data.Rows.Add(row);}return data;
    }
    private static decimal Sum(DataTable d,int index)=>d.Rows.Cast<DataRow>().Where(r=>!r.IsNull(index)).Sum(r=>(decimal)r[index]);
    private static string SaleCte(bool details,bool costs)=>"""
        WITH Sales AS (
         SELECT o.Id,o.OrderNumber,cu.Id CustomerId,cu.Name Customer,
        """+ (details?"substr(COALESCE(NULLIF(d.ConfirmedAt,''),NULLIF(o.UpdatedAt,''),o.OrderDate),1,10)":"substr(COALESCE(NULLIF(o.UpdatedAt,''),o.OrderDate),1,10)")+"""
         AS Day, ROUND(SUM(ROUND(i.Quantity*i.UnitPrice-i.Discount,2))-o.Discount+o.Freight,2) Total,
         ROUND(SUM(ROUND(i.Quantity*i.UnitPrice-i.Discount,2))-o.Discount,2) ProductNet,
        """+(costs?"CASE WHEN COUNT(k.LineId)=COUNT(i.Id) THEN ROUND(SUM(i.Quantity*k.Cost),2) ELSE NULL END":"NULL")+"""
         AS Cost
         FROM SalesOrders o JOIN Customers cu ON cu.Id=o.CustomerId JOIN SalesOrderItems i ON i.SalesOrderId=o.Id
        """+(details?" LEFT JOIN SaleOrderDetails d ON d.OrderId=o.Id ":"")+(costs?" LEFT JOIN SaleLineCost k ON k.LineId=i.Id ":"")+"""
         WHERE o.Status='FATURADO' GROUP BY o.Id
        ), PeriodSales AS (SELECT * FROM Sales WHERE Day BETWEEN $from AND $to)
        """;
    private const string ReceiptCte="""
        WITH Receipts AS (SELECT g.Id,s.Name Supplier, g.InvoiceNumber||'/'||g.InvoiceSeries Document,
          substr(COALESCE(NULLIF(g.ReceiptDate,''),g.FinishedAt,g.CreatedAt),1,10) Day,
          SUM(i.Quantity) Qty, ROUND(SUM(i.Quantity*i.UnitCost),2) Total
          FROM GoodsReceipts g JOIN Suppliers s ON s.Id=g.SupplierId JOIN GoodsReceiptItems i ON i.ReceiptId=g.Id
          WHERE g.Status='FINALIZADO' GROUP BY g.Id), PeriodReceipts AS (SELECT * FROM Receipts WHERE Day BETWEEN $from AND $to)
        """;
    private const string StockSql="""
        SELECT p.Barcode,p.Name,p.Unit,COALESCE(i.Quantity,0),p.MinimumStock,p.MaximumStock,p.CostPrice,
          ROUND(COALESCE(i.Quantity,0)*p.CostPrice,2),COALESCE(p.Location,''),
          CASE WHEN p.Active=0 THEN 'Inativo' WHEN COALESCE(i.Quantity,0)<=p.MinimumStock THEN 'Estoque baixo' WHEN p.MaximumStock>0 AND COALESCE(i.Quantity,0)>p.MaximumStock THEN 'Acima do máximo' ELSE 'Normal' END
          FROM Products p LEFT JOIN Inventory i ON i.ProductId=p.Id ORDER BY p.Name,p.Id
        """;
    private const string ProductionSql="""
        SELECT d.Number,p.Name,d.Batch,substr((SELECT MAX(e.CreatedAt) FROM ProductionEvents e WHERE e.OrderId=o.Id AND e.Stage='FINALIZADA'),1,10),
          d.Planned,d.Good,d.Rejected,d.Planned-d.Good-d.Rejected
          FROM ProductionOrders o JOIN ProductionDetails d ON d.OrderId=o.Id JOIN Products p ON p.Id=d.ProductId
          WHERE o.Status='FINALIZADA' AND substr((SELECT MAX(e.CreatedAt) FROM ProductionEvents e WHERE e.OrderId=o.Id AND e.Stage='FINALIZADA'),1,10) BETWEEN $from AND $to
          ORDER BY 4 DESC,d.Number
        """;
    private const string CashSql="""
        SELECT p.PaidDate,f.Kind,f.Reference,f.Party,p.Method,p.AmountCents/100.0,
          CASE WHEN f.Kind='RECEBER' THEN p.AmountCents/100.0 ELSE -p.AmountCents/100.0 END
          FROM FinancePayments p JOIN FinanceTitles f ON f.Id=p.TitleId
          WHERE p.ReversedAt IS NULL AND f.Cancelled=0 AND p.PaidDate BETWEEN $from AND $to
          ORDER BY p.PaidDate DESC,p.Id DESC
        """;
    private const string OpenTitlesSql="""
        SELECT f.Kind,f.DueDate,(f.AmountCents-COALESCE((SELECT SUM(p.AmountCents) FROM FinancePayments p WHERE p.TitleId=f.Id AND p.ReversedAt IS NULL),0))/100.0
          FROM FinanceTitles f WHERE f.Cancelled=0
        """;
    private static DataTable Labels(string from,string to,ReportColumn[] columns,int userId){
        string path=Path.Combine(Path.GetDirectoryName(DatabaseService.CurrentDatabasePath)!,"etiquetas_historico.db");
        var empty=new DataTable();for(int i=0;i<columns.Length;i++)empty.Columns.Add("C"+i,columns[i].Format=="count"?typeof(decimal):typeof(string));
        if(!File.Exists(path))return empty;
        using var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=path,Mode=SqliteOpenMode.ReadOnly}.ToString());c.Open();using var t=c.BeginTransaction(deferred:true);
        if(!Exists(c,t,"LabelExports"))return empty;
        // Timestamp saved with its local UTC offset; date prefix is the original operator's local day.
        return Query(c,t,"SELECT substr(Timestamp,1,10),UserName,Operation,ProjectCount,Projects FROM LabelExports WHERE substr(Timestamp,1,10) BETWEEN $from AND $to ORDER BY Timestamp DESC,Id DESC",columns,from,to,userId);
    }
    public static ReportResult Load(UserSession user,string section,DateTime start,DateTime end){ SecurityService.Require("Reports",SecurityService.Read); 
        if(start>end||end.Year-start.Year>3||(end-start).TotalDays>1096)throw new InvalidOperationException("Selecione um período válido de até três anos.");
        string from=start.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),to=end.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        using var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=DatabaseService.CurrentDatabasePath,Mode=SqliteOpenMode.ReadOnly}.ToString());c.Open();using var t=c.BeginTransaction(deferred:true);
        using(var auth=c.CreateCommand()){auth.Transaction=t;auth.CommandText="SELECT COUNT(*) FROM Users WHERE Id=$id AND Active=1 ";auth.Parameters.AddWithValue("$id",user.Id);if(Convert.ToInt64(auth.ExecuteScalar())!=1)throw new InvalidOperationException("Usuário inativo.");}
        bool details=Exists(c,t,"SaleOrderDetails"),costs=Exists(c,t,"SaleLineCost");
        string sales=SaleCte(details,costs);bool finance=Exists(c,t,"FinanceTitles")&&Exists(c,t,"FinancePayments");
        var metrics=new List<ReportMetric>();var series=new List<ReportSeries>();
        DataTable Q(string sql,ReportColumn[] cols)=>Query(c,t,sql,cols,from,to,user.Id);
        ReportResult Result(string note,ReportColumn[] cols,DataTable data)=>new(section,note,cols,data,metrics,series);
        void M(string title,string value)=>metrics.Add(new(title,value));
        ReportColumn[] saleCols={C("Pedido"),C("Cliente"),C("Confirmação","date"),C("Valor confirmado","money"),C("Produtos líquidos","money"),C("Custo registrado","money"),C("Resultado bruto","money")};
        DataTable SaleRows()=>Q(sales+" SELECT OrderNumber,Customer,Day,Total,ProductNet,Cost,ROUND(ProductNet-Cost,2) FROM PeriodSales ORDER BY Day DESC,Id DESC",saleCols);
        ReportColumn[] receiptCols={C("Documento"),C("Fornecedor"),C("Recebimento","date"),C("Qtd. itens (un. diversas)","number"),C("Valor recebido","money")};
        DataTable ReceiptRows()=>Q(ReceiptCte+" SELECT Document,Supplier,Day,Qty,Total FROM PeriodReceipts ORDER BY Day DESC,Id DESC",receiptCols);
        ReportColumn[] stockCols={C("Código"),C("Produto"),C("Unidade"),C("Saldo","number"),C("Mínimo","number"),C("Máximo","number"),C("Custo unitário","money"),C("Valor a custo","money"),C("Local"),C("Situação")};
        DataTable StockRows()=>Q(StockSql,stockCols);
        switch(section){
            case "Visão geral":{
                var s=SaleRows();var r=ReceiptRows();var st=StockRows();
                M("Vendas confirmadas",Money(Sum(s,3)));M("Compras recebidas",Money(Sum(r,4)));M("Estoque atual a custo",Money(Sum(st,7)));M("Ativos no mínimo ou abaixo",Count(st.Rows.Cast<DataRow>().Count(x=>(string)x[9]=="Estoque baixo")));
                var sm=Q(sales+" SELECT substr(Day,1,7),SUM(Total) FROM PeriodSales GROUP BY 1",new[]{C("Mês"),C("Vendas","money")});
                var rm=Q(ReceiptCte+" SELECT substr(Day,1,7),SUM(Total) FROM PeriodReceipts GROUP BY 1",new[]{C("Mês"),C("Compras","money")});
                var lookupS=sm.Rows.Cast<DataRow>().ToDictionary(x=>(string)x[0],x=>(decimal)x[1]);var lookupR=rm.Rows.Cast<DataRow>().ToDictionary(x=>(string)x[0],x=>(decimal)x[1]);
                var cols=new[]{C("Mês"),C("Vendas confirmadas","money"),C("Compras recebidas","money")};var data=new DataTable();data.Columns.Add("C0",typeof(string));data.Columns.Add("C1",typeof(decimal));data.Columns.Add("C2",typeof(decimal));
                for(var m=new DateTime(start.Year,start.Month,1);m<=end;){string key=m.ToString("yyyy-MM",CultureInfo.InvariantCulture);string display=m.ToString("MM/yyyy",Pt);decimal sv=lookupS.GetValueOrDefault(key),rv=lookupR.GetValueOrDefault(key);series.Add(new(display,sv,rv));data.Rows.Add(display,sv,rv);if(m.Year==end.Year&&m.Month==end.Month)break;m=m.AddMonths(1);}
                return Result("Vendas confirmadas internamente (não NF-e); compras efetivamente recebidas. Estoque é o saldo atual, não histórico. A diferença entre vendas e compras não representa lucro.",cols,data);
            }
            case "Vendas":{
                var d=SaleRows();decimal total=Sum(d,3);M("Vendas confirmadas",Money(total));M("Pedidos confirmados",Count(d.Rows.Count));M("Ticket médio",Money(d.Rows.Count==0?0:total/d.Rows.Count));bool complete=d.Rows.Cast<DataRow>().All(x=>!x.IsNull(5));decimal net=Sum(d,4);M("Margem bruta dos produtos",!complete||net<=0?"—":Percent(Sum(d,6)/net*100));
                return Result("Somente FATURADO (confirmação interna), por data de confirmação. Legados sem data específica usam UpdatedAt/OrderDate. Custo histórico ausente fica em branco; margem exclui frete e impostos.",saleCols,d);
            }
            case "Compras":{
                var d=ReceiptRows();M("Compras recebidas",Money(Sum(d,4)));M("Recebimentos",Count(d.Rows.Count));M("Fornecedores no período",Count(d.Rows.Cast<DataRow>().Select(x=>(string)x[1]).Distinct().Count()));return Result("Somente recebimentos FINALIZADO e não cancelados; data de recebimento. Não inclui pedidos ainda abertos.",receiptCols,d);
            }
            case "Estoque atual":{
                var d=StockRows();M("Produtos",Count(d.Rows.Count));M("Valor atual a custo",Money(Sum(d,7)));M("Ativos no mínimo ou abaixo",Count(d.Rows.Cast<DataRow>().Count(x=>(string)x[9]=="Estoque baixo")));M("Produtos sem custo",Count(d.Rows.Cast<DataRow>().Count(x=>(decimal)x[6]==0)));return Result("Fotografia atual de Inventory, independente do período. Valor a custo cadastrado, não avaliação contábil. Não soma quantidades de unidades diferentes.",stockCols,d);
            }
            case "Produção":{
                var cols=new[]{C("Ordem"),C("Produto"),C("Lote"),C("Finalização","date"),C("Planejadas","count"),C("Aprovadas","count"),C("Rejeitadas","count"),C("Não produzidas","count")};bool ready=Exists(c,t,"ProductionDetails")&&Exists(c,t,"ProductionEvents");var d=Q(ready?ProductionSql:"SELECT '', '', '', '', 0, 0, 0, 0 WHERE 0",cols);decimal planned=Sum(d,4),good=Sum(d,5),bad=Sum(d,6);M("Ordens finalizadas",Count(d.Rows.Count));M("Lentes aprovadas",Count(good));M("Lentes rejeitadas",Count(bad));M("Aproveitamento do planejado",planned>0?Percent(good/planned*100):"—");return Result(ready?"Ordens FINALIZADA por data do evento de finalização (UTC registrado). Ordens canceladas excluídas.":"Produção ainda não possui tabelas complementares inicializadas; nenhum resultado disponível.",cols,d);
            }
            case "Financeiro":{
                var cols=new[]{C("Data da baixa","date"),C("Tipo"),C("Documento"),C("Favorecido"),C("Forma"),C("Valor","money"),C("Fluxo líquido","money")};var d=Q(finance?CashSql:"SELECT '', '', '', '', '', 0, 0 WHERE 0",cols);decimal entry=d.Rows.Cast<DataRow>().Where(x=>(string)x[1]=="RECEBER").Sum(x=>(decimal)x[5]);decimal exit=d.Rows.Cast<DataRow>().Where(x=>(string)x[1]=="PAGAR").Sum(x=>(decimal)x[5]);M("Recebimentos no período",Money(entry));M("Pagamentos no período",Money(exit));M("Fluxo líquido registrado",Money(entry-exit));
                if(finance){var open=Q(OpenTitlesSql,new[]{C("Tipo"),C("Vencimento","date"),C("Saldo","money")});M("Saldo vencido atual (ambos)",Money(open.Rows.Cast<DataRow>().Where(x=>!x.IsNull(1)&&((string)x[1]).Length>0&&string.CompareOrdinal((string)x[1],DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture))<0).Sum(x=>(decimal)x[2])));}else M("Saldo vencido atual (ambos)","—");return Result(finance?"Baixas ativas, excluindo estornos e títulos cancelados; fluxo não é saldo bancário. Vencidos referem-se ao dia atual, não ao período. Para sincronizar documentos legados, abra Financeiro.":"Financeiro ainda não inicializado; abra o módulo Financeiro para sincronizar os documentos.",cols,d);
            }
            case "Clientes":{
                var cols=new[]{C("Cliente"),C("Pedidos confirmados","count"),C("Valor confirmado","money"),C("Ticket médio","money")};var d=Q(sales+" SELECT Customer,COUNT(*),ROUND(SUM(Total),2),ROUND(AVG(Total),2) FROM PeriodSales GROUP BY CustomerId,Customer ORDER BY 3 DESC,Customer",cols);M("Clientes compradores",Count(d.Rows.Count));M("Vendas confirmadas",Money(Sum(d,2)));return Result("Ranking por valor de pedidos confirmados no período, sem vendas canceladas.",cols,d);
            }
            case "Curva ABC":{
                var cols=new[]{C("Código"),C("Produto"),C("Unidade"),C("Quantidade","number"),C("Receita dos itens","money"),C("Participação (%)","percent"),C("Acumulado (%)","percent"),C("Classe")};
                var d=Q(sales+" SELECT p.Barcode,p.Name,p.Unit,SUM(i.Quantity),ROUND(SUM(ROUND(i.Quantity*i.UnitPrice-i.Discount,2)),2),0,0,'' FROM PeriodSales s JOIN SalesOrderItems i ON i.SalesOrderId=s.Id JOIN Products p ON p.Id=i.ProductId GROUP BY p.Id ORDER BY 5 DESC,p.Id",cols);decimal total=Sum(d,4),acc=0;foreach(DataRow row in d.Rows){decimal value=(decimal)row[4];decimal before=acc;acc+=value;row[5]=total>0?value/total*100:0;row[6]=total>0?acc/total*100:0;row[7]=total<=0||value<=0?"—":before/total<0.8m?"A":before/total<0.95m?"B":"C";}M("Produtos vendidos",Count(d.Rows.Count));M("Receita dos itens",Money(total));M("Classe A",Count(d.Rows.Cast<DataRow>().Count(x=>(string)x[7]=="A")));return Result("Curva ABC por receita dos itens após desconto individual, antes do desconto geral e frete. Classes por acumulado anterior ao item: A <80%, B <95%, C restante. Sem receita positiva: sem classe.",cols,d);
            }
            case "Etiquetas":{
                var cols=new[]{C("Data local","date"),C("Operador"),C("Operação"),C("Projetos","count"),C("Identificadores")};var d=Labels(from,to,cols,user.Id);M("Exportações registradas",Count(d.Rows.Count));M("Projetos exportados",Count(Sum(d,3)));return Result("Histórico local de exportações GM670. Projetos exportados não são unidades impressas. Não conta operações anteriores à criação do histórico.",cols,d);
            }
            default:throw new InvalidOperationException("Relatório não reconhecido.");
        }
    }
}
