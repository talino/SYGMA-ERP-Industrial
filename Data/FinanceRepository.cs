using Microsoft.Data.Sqlite;
using SYGMA.Desktop.Models;
using System.Globalization;

namespace SYGMA.Desktop.Data;
public sealed record FinanceTitle(long Id,string Kind,string Source,long? SourceId,string Reference,string Party,string Date,string Due,long Cents,long SettledCents,bool Cancelled,string Notes)
{
 public decimal Amount=>Cents/100m;
 public decimal Settled=>SettledCents/100m;
 public decimal Balance=>Cancelled?0:(Cents-SettledCents)/100m;
 public string Type=>Kind=="PAGAR"?"A pagar":"A receber";
 public string Status=>Cancelled?"CANCELADO":Balance==0?"LIQUIDADO":Due.Length==0?"SEM VENCIMENTO":string.CompareOrdinal(Due,DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture))<0?"VENCIDO":SettledCents>0?"PARCIAL":"ABERTO";
}
public sealed record FinancePayment(long Id,long TitleId,string Kind,string Reference,string Party,string Date,decimal Amount,string Method,string Notes,string Operator,bool Reversed,string ReversalReason,string ReversalDate,string ReversalOperator)
{public string Status=>Reversed?"ESTORNADO":"ATIVO";public decimal Cash=>Reversed?0:Kind=="PAGAR"?-Amount:Amount;}
public static class FinanceRepository
{
 private static SqliteCommand Q(SqliteConnection c,SqliteTransaction t,string sql,params (string Key,object Value)[] args){var q=c.CreateCommand();q.Transaction=t;q.CommandText=sql;foreach(var (k,v) in args)q.Parameters.AddWithValue(k,v);return q;}
 private static void Run(SqliteConnection c,SqliteTransaction t,string sql,params (string Key,object Value)[] args){using var q=Q(c,t,sql,args);q.ExecuteNonQuery();}
 private static long Scalar(SqliteConnection c,SqliteTransaction t,string sql,params (string Key,object Value)[] args){using var q=Q(c,t,sql,args);return Convert.ToInt64(q.ExecuteScalar());}
 private static void Need(bool condition,string msg){if(!condition)throw new InvalidOperationException(msg);}
 private static string Today()=>DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
 private static void Date(string date,bool optional=false){Need((optional&&date.Length==0)||DateTime.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _),"Informe data válida (DD/MM/AAAA).");}
 private static long Money(decimal value){Need(value>0&&value<=999999999m&&decimal.Round(value,2)==value,"Informe valor positivo com até duas casas decimais (máximo R$ 999.999.999,00).");return decimal.ToInt64(value*100m);}
 private static void Admin(SqliteConnection c,SqliteTransaction t,UserSession u){Need(Scalar(c,t,"SELECT COUNT(*) FROM Users WHERE Id=$u AND Active=1 ",("$u",u.Id))==1,"Usuário inativo.");}
 internal static void Ensure(SqliteConnection c,SqliteTransaction t)=>Run(c,t,"""
 CREATE TABLE IF NOT EXISTS FinanceTitles(
  Id INTEGER PRIMARY KEY,Kind TEXT NOT NULL CHECK(Kind IN ('PAGAR','RECEBER')),Source TEXT NOT NULL CHECK(Source IN ('COMPRA','VENDA','MANUAL')),
  SourceId INTEGER,Reference TEXT NOT NULL,Party TEXT NOT NULL,IssueDate TEXT NOT NULL,DueDate TEXT NOT NULL DEFAULT '',AmountCents INTEGER NOT NULL CHECK(AmountCents>0),
  Cancelled INTEGER NOT NULL DEFAULT 0 CHECK(Cancelled IN (0,1)),Notes TEXT NOT NULL DEFAULT '',CreatedBy INTEGER REFERENCES Users(Id),CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
  CHECK((Source='MANUAL' AND SourceId IS NULL) OR (Source='COMPRA' AND Kind='PAGAR' AND SourceId IS NOT NULL) OR (Source='VENDA' AND Kind='RECEBER' AND SourceId IS NOT NULL)),UNIQUE(Source,SourceId));
 CREATE TABLE IF NOT EXISTS FinancePayments(Id INTEGER PRIMARY KEY,TitleId INTEGER NOT NULL REFERENCES FinanceTitles(Id),PaidDate TEXT NOT NULL,AmountCents INTEGER NOT NULL CHECK(AmountCents>0),Method TEXT NOT NULL,Notes TEXT NOT NULL,UserId INTEGER NOT NULL REFERENCES Users(Id),CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,ReversedAt TEXT,ReversedBy INTEGER REFERENCES Users(Id),ReversalReason TEXT NOT NULL DEFAULT '');
 CREATE TABLE IF NOT EXISTS FinanceEvents(Id INTEGER PRIMARY KEY,TitleId INTEGER NOT NULL REFERENCES FinanceTitles(Id),UserId INTEGER NOT NULL REFERENCES Users(Id),Action TEXT NOT NULL,Notes TEXT NOT NULL,CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
 CREATE INDEX IF NOT EXISTS IX_FinancePayments_Title ON FinancePayments(TitleId);
 """);
 // Chamado na mesma transação de estoque. Importa somente documentos efetivados, com valor positivo.
 internal static void Sync(SqliteConnection c,SqliteTransaction t)
 {
  Ensure(c,t);
  Run(c,t,"""
  INSERT INTO FinanceTitles(Kind,Source,SourceId,Reference,Party,IssueDate,AmountCents,Notes,CreatedBy)
  SELECT 'RECEBER','VENDA',o.Id,o.OrderNumber,cu.Name,substr(COALESCE(o.UpdatedAt,o.OrderDate),1,10),CAST(ROUND((SUM(ROUND(i.Quantity*i.UnitPrice-i.Discount,2))-o.Discount+o.Freight)*100,0) AS INTEGER),'Confirmação comercial interna; sem emissão fiscal.',o.UserId
  FROM SalesOrders o JOIN Customers cu ON cu.Id=o.CustomerId JOIN SalesOrderItems i ON i.SalesOrderId=o.Id WHERE o.Status='FATURADO' GROUP BY o.Id HAVING ROUND((SUM(ROUND(i.Quantity*i.UnitPrice-i.Discount,2))-o.Discount+o.Freight)*100,0)>0
  ON CONFLICT(Source,SourceId) DO NOTHING;
  INSERT INTO FinanceTitles(Kind,Source,SourceId,Reference,Party,IssueDate,AmountCents,Notes,CreatedBy)
  SELECT 'PAGAR','COMPRA',g.Id,'NF '||g.InvoiceNumber||'/'||g.InvoiceSeries||' (#'||g.Id||')',s.Name,substr(COALESCE(NULLIF(g.ReceiptDate,''),g.FinishedAt,g.CreatedAt),1,10),CAST(ROUND(SUM(i.Quantity*i.UnitCost)*100,0) AS INTEGER),'Valor dos itens efetivamente recebidos; sem impostos adicionais.',g.UserId
  FROM GoodsReceipts g JOIN Suppliers s ON s.Id=g.SupplierId JOIN GoodsReceiptItems i ON i.ReceiptId=g.Id WHERE g.Status='FINALIZADO' GROUP BY g.Id HAVING ROUND(SUM(i.Quantity*i.UnitCost)*100,0)>0
  ON CONFLICT(Source,SourceId) DO NOTHING;
  """);
  const string obsolete="((f.Source='VENDA' AND NOT EXISTS(SELECT 1 FROM SalesOrders o WHERE o.Id=f.SourceId AND o.Status='FATURADO')) OR (f.Source='COMPRA' AND NOT EXISTS(SELECT 1 FROM GoodsReceipts g WHERE g.Id=f.SourceId AND g.Status='FINALIZADO')))";
  Need(Scalar(c,t,"SELECT COUNT(*) FROM FinanceTitles f JOIN FinancePayments p ON p.TitleId=f.Id WHERE f.Cancelled=0 AND p.ReversedAt IS NULL AND "+obsolete)==0,"Documento de origem cancelado com baixa financeira ativa. Não use versões antigas; revise a inconsistência.");
  Run(c,t,"UPDATE FinanceTitles AS f SET Cancelled=1 WHERE f.Cancelled=0 AND "+obsolete);
 }
 internal static void GuardCancellation(SqliteConnection c,SqliteTransaction t,string source,long sourceId){Ensure(c,t);Need(Scalar(c,t,"SELECT COUNT(*) FROM FinancePayments p JOIN FinanceTitles f ON f.Id=p.TitleId WHERE f.Source=$s AND f.SourceId=$id AND p.ReversedAt IS NULL",("$s",source),("$id",sourceId))==0,"Existem baixas financeiras ativas. Estorne-as no Financeiro antes de cancelar a origem.");}
 internal static decimal CustomerExposure(SqliteConnection c,SqliteTransaction t,long customer){Sync(c,t);return Scalar(c,t,"SELECT COALESCE(SUM(f.AmountCents-COALESCE((SELECT SUM(p.AmountCents) FROM FinancePayments p WHERE p.TitleId=f.Id AND p.ReversedAt IS NULL),0)),0) FROM FinanceTitles f JOIN SalesOrders o ON f.Source='VENDA' AND f.SourceId=o.Id WHERE f.Cancelled=0 AND o.CustomerId=$c",("$c",customer))/100m;}
 private static SqliteConnection Open(){var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=DatabaseService.CurrentDatabasePath,Mode=SqliteOpenMode.ReadWrite,ForeignKeys=true}.ToString());c.Open();return c;}
 private static void Prepare(SqliteConnection c,SqliteTransaction t,UserSession u){Admin(c,t,u);Sync(c,t);}
 private static List<FinanceTitle> Read(SqliteConnection c,SqliteTransaction t,long? id=null){using var q=Q(c,t,"""
 SELECT f.Id,f.Kind,f.Source,f.SourceId,f.Reference,f.Party,f.IssueDate,f.DueDate,f.AmountCents,COALESCE(SUM(CASE WHEN p.ReversedAt IS NULL THEN p.AmountCents ELSE 0 END),0),f.Cancelled,f.Notes FROM FinanceTitles f LEFT JOIN FinancePayments p ON p.TitleId=f.Id WHERE ($id IS NULL OR f.Id=$id) GROUP BY f.Id ORDER BY f.Id DESC
 """,("$id",id.HasValue?(object)id.Value:DBNull.Value));using var r=q.ExecuteReader();var a=new List<FinanceTitle>();while(r.Read())a.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.IsDBNull(3)?null:r.GetInt64(3),r.GetString(4),r.GetString(5),r.GetString(6),r.GetString(7),r.GetInt64(8),r.GetInt64(9),r.GetInt64(10)!=0,r.GetString(11)));return a;}
 private static FinanceTitle Get(SqliteConnection c,SqliteTransaction t,long id)=>Read(c,t,id).SingleOrDefault()??throw new InvalidOperationException("Título não encontrado.");
 private static void Event(SqliteConnection c,SqliteTransaction t,UserSession u,long id,string action,string notes)=>Run(c,t,"INSERT INTO FinanceEvents(TitleId,UserId,Action,Notes) VALUES($i,$u,$a,$n)",("$i",id),("$u",u.Id),("$a",action),("$n",notes));
 public static (List<FinanceTitle> Titles,List<FinancePayment> Payments) Snapshot(UserSession u){ SecurityService.Require("Finance",SecurityService.Read); using var c=Open();using var t=c.BeginTransaction(deferred:false);Prepare(c,t,u);var titles=Read(c,t);var payments=new List<FinancePayment>();using(var q=Q(c,t,"""
 SELECT p.Id,p.TitleId,f.Kind,f.Reference,f.Party,p.PaidDate,p.AmountCents,p.Method,p.Notes,u.Name,p.ReversedAt IS NOT NULL,p.ReversalReason,COALESCE(p.ReversedAt,''),COALESCE(ru.Name,'') FROM FinancePayments p JOIN FinanceTitles f ON f.Id=p.TitleId JOIN Users u ON u.Id=p.UserId LEFT JOIN Users ru ON ru.Id=p.ReversedBy ORDER BY p.PaidDate DESC,p.Id DESC
 """))using(var r=q.ExecuteReader()){while(r.Read())payments.Add(new(r.GetInt64(0),r.GetInt64(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetInt64(6)/100m,r.GetString(7),r.GetString(8),r.GetString(9),r.GetInt64(10)!=0,r.GetString(11),r.GetString(12),r.GetString(13)));}t.Commit();return(titles,payments);}
 public static void Create(UserSession u,string kind,string reference,string party,string date,string due,decimal amount,string notes){ SecurityService.Require("Finance",SecurityService.Write); Need(kind is "PAGAR" or "RECEBER","Tipo inválido.");Need(!string.IsNullOrWhiteSpace(reference)&&!string.IsNullOrWhiteSpace(party),"Informe descrição e favorecido/cliente.");Date(date);Date(due,true);long cents=Money(amount);using var c=Open();using var t=c.BeginTransaction(deferred:false);Prepare(c,t,u);Run(c,t,"INSERT INTO FinanceTitles(Kind,Source,Reference,Party,IssueDate,DueDate,AmountCents,Notes,CreatedBy) VALUES($k,'MANUAL',$r,$p,$d,$v,$a,$n,$u)",("$k",kind),("$r",reference.Trim()),("$p",party.Trim()),("$d",date),("$v",due),("$a",cents),("$n",notes.Trim()),("$u",u.Id));Event(c,t,u,Scalar(c,t,"SELECT last_insert_rowid()"),"CRIACAO",notes);t.Commit();}
 public static void SetDue(UserSession u,long id,string due,string reason){ SecurityService.Require("Finance",SecurityService.Write); Date(due,true);Need(!string.IsNullOrWhiteSpace(reason),"Informe motivo.");using var c=Open();using var t=c.BeginTransaction(deferred:false);Prepare(c,t,u);var f=Get(c,t,id);Need(!f.Cancelled&&f.Balance>0,"Título encerrado.");Run(c,t,"UPDATE FinanceTitles SET DueDate=$d WHERE Id=$id",("$d",due),("$id",id));Event(c,t,u,id,"VENCIMENTO",$"{f.Due} -> {due}: {reason.Trim()}");t.Commit();}
 public static void Settle(UserSession u,long id,string date,decimal amount,string method,string notes){ SecurityService.Require("Finance",SecurityService.Approve); Date(date);Need(string.CompareOrdinal(date,Today())<=0,"Baixa futura não permitida.");Need(!string.IsNullOrWhiteSpace(method),"Informe a forma de pagamento.");long cents=Money(amount);using var c=Open();using var t=c.BeginTransaction(deferred:false);Prepare(c,t,u);var f=Get(c,t,id);Need(!f.Cancelled&&cents<=f.Cents-f.SettledCents,"Valor supera saldo disponível ou título cancelado.");Run(c,t,"INSERT INTO FinancePayments(TitleId,PaidDate,AmountCents,Method,Notes,UserId) VALUES($i,$d,$a,$m,$n,$u)",("$i",id),("$d",date),("$a",cents),("$m",method.Trim()),("$n",notes.Trim()),("$u",u.Id));long paymentId=Scalar(c,t,"SELECT last_insert_rowid()");Event(c,t,u,id,"BAIXA",$"Baixa #{paymentId}");t.Commit();}
 public static void Reverse(UserSession u,long payment,string reason){ SecurityService.Require("Settings");  SecurityService.Require("Finance",SecurityService.Write); Need(!string.IsNullOrWhiteSpace(reason),"Informe motivo.");using var c=Open();using var t=c.BeginTransaction(deferred:false);Prepare(c,t,u);long title=Scalar(c,t,"SELECT COALESCE((SELECT TitleId FROM FinancePayments WHERE Id=$p AND ReversedAt IS NULL),0)",("$p",payment));Need(title>0,"Baixa inexistente ou já estornada.");Run(c,t,"UPDATE FinancePayments SET ReversedAt=CURRENT_TIMESTAMP,ReversedBy=$u,ReversalReason=$n WHERE Id=$p",("$u",u.Id),("$n",reason.Trim()),("$p",payment));Event(c,t,u,title,"ESTORNO",$"Baixa #{payment}: {reason.Trim()}");t.Commit();}
 public static void CancelManual(UserSession u,long id,string reason){ SecurityService.Require("Settings");  SecurityService.Require("Finance",SecurityService.Write); Need(!string.IsNullOrWhiteSpace(reason),"Informe motivo.");using var c=Open();using var t=c.BeginTransaction(deferred:false);Prepare(c,t,u);var f=Get(c,t,id);Need(!f.Cancelled&&f.Source=="MANUAL"&&f.SettledCents==0,"Somente títulos manuais sem baixa ativa podem ser cancelados. Para compras e vendas, cancele a origem.");Run(c,t,"UPDATE FinanceTitles SET Cancelled=1 WHERE Id=$id",("$id",id));Event(c,t,u,id,"CANCELAMENTO",reason.Trim());t.Commit();}
 public static List<string> Events(UserSession u,long id){ SecurityService.Require("Finance",SecurityService.Read); using var c=Open();using var t=c.BeginTransaction(deferred:false);Prepare(c,t,u);var a=new List<string>();using(var q=Q(c,t,"SELECT e.CreatedAt,u.Name,e.Action,e.Notes FROM FinanceEvents e JOIN Users u ON u.Id=e.UserId WHERE e.TitleId=$id ORDER BY e.Id DESC",("$id",id)))using(var r=q.ExecuteReader()){while(r.Read())a.Add($"{BrazilianDate.Display(r.GetString(0))} UTC | {r.GetString(1)} | {r.GetString(2)} | {r.GetString(3)}");}t.Commit();return a;}
}
