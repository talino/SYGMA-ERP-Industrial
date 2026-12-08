#if SYGMA_INTEGRATION
using System.IO;
using System.IO.Compression;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using SYGMA.Desktop.Services;

namespace SYGMA.Desktop.Tests;
internal static class IntegrationRunner
{
    internal static readonly string Root = Path.Combine(Path.GetTempPath(), "SYGMA_Integracao_" + Guid.NewGuid().ToString("N"));
    private static int passed;
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("FALHA: " + name);
        Console.WriteLine($"OK {++passed:D2}: {name}");
    }
    private static void Reject(Action action, string message, string name)
    {
        bool rejected = false;
        try { action(); }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException || ex is InvalidDataException)
        { if (!ex.Message.Contains(message, StringComparison.OrdinalIgnoreCase)) throw; rejected = true; }
        Check(rejected, name);
    }
    private static object? Scalar(string sql, params (string, object)[] args)
    {
        using var c = new SqliteConnection(new SqliteConnectionStringBuilder {DataSource=DatabaseService.CurrentDatabasePath,Mode=SqliteOpenMode.ReadOnly,Pooling=false}.ToString());
        c.Open(); using var q = c.CreateCommand(); q.CommandText=sql;
        foreach(var (key,value) in args) q.Parameters.AddWithValue(key,value);
        return q.ExecuteScalar();
    }
    private static decimal Balance(long id) => Convert.ToDecimal(Scalar("SELECT COALESCE((SELECT Quantity FROM Inventory WHERE ProductId=$id),0)",("$id",id)));
    private static void Integrity()
    {
        Check(Convert.ToString(Scalar("PRAGMA integrity_check"))=="ok", "SQLite integro");
        Check(Scalar("PRAGMA foreign_key_check")==null, "Chaves estrangeiras integras");
        Check(Convert.ToInt64(Scalar("SELECT COUNT(*) FROM Inventory WHERE Quantity<0"))==0,"Sem estoque negativo");
        Check(Convert.ToInt64(Scalar("SELECT COUNT(*) FROM Products p JOIN Inventory i ON i.ProductId=p.Id WHERE p.Quantity<>i.Quantity"))==0,"Saldo legado sincronizado");
    }
    [STAThread]
    public static int Main()
    {
        try { Run(); Console.WriteLine($"RESULTADO: {passed} verificacoes aprovadas."); return 0; }
        catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally { SqliteConnection.ClearAllPools(); try { if(Directory.Exists(Root)) Directory.Delete(Root,true); } catch(Exception ex) { Console.Error.WriteLine("Pasta temporaria nao removida: "+Root+"; "+ex.GetType().Name); } }
    }
    private static void Run()
    {
        string db=DatabaseService.CurrentDatabasePath;
        if(!Path.GetFullPath(db).StartsWith(Root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase) || Directory.Exists(Root)) throw new InvalidOperationException("Isolamento invalido.");
        Directory.CreateDirectory(Path.GetDirectoryName(db)!);
        File.Copy(Path.Combine(AppContext.BaseDirectory,"InstallAssets","catalogo_inicial.db"),db,false);
        string email="admin@example.invalid", password="Test-"+Guid.NewGuid().ToString("N");
        using(var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=db,Pooling=false,ForeignKeys=true}.ToString()))
        { c.Open(); using var q=c.CreateCommand(); q.CommandText="INSERT INTO Users(Name,Email,PasswordHash,PasswordSalt,Role,Active) VALUES('Administrador sintetico',$e,$h,$s,'ADMIN',1)";
          byte[] salt=RandomNumberGenerator.GetBytes(16); q.Parameters.AddWithValue("$e",email); q.Parameters.AddWithValue("$s",Convert.ToBase64String(salt)); q.Parameters.AddWithValue("$h","v2:"+Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(password,salt,600000,HashAlgorithmName.SHA256,32))); q.ExecuteNonQuery(); }
        DatabaseService.Initialize(); SecurityService.Initialize();
        Check(SecurityService.Authenticate(email,"wrong") is null,"Login incorreto rejeitado");
        var u=SecurityService.Authenticate(email,password)??throw new Exception("Login admin falhou");
        Check(SecurityService.Allowed("Settings") && !SecurityService.MustChange(),"Login e autorizacao administrativa");
        Check(Convert.ToInt64(Scalar("SELECT COUNT(*) FROM Products"))==352,"Catalogo inicial com 352 produtos");
        Check(BrazilianDate.ToIso("05/12/2026")=="2026-12-05" && BrazilianDate.Display("2026-12-05")=="05/12/2026","Datas BR e ISO");
        Reject(()=>BrazilianDate.ToIso("31/02/2026"),"data válida","Data inexistente rejeitada");
        CustomerRepository.Save(new Customer{Name="Cliente sintetico",PersonType="FISICA",Document="52998224725",CreditLimit=10000});
        long customer=CustomerRepository.GetAll().Single(x=>x.Name=="Cliente sintetico").Id;
        Reject(()=>CustomerRepository.Save(new Customer{Name="Duplicado",PersonType="FISICA",Document="52998224725"}),"já cadastrado","CPF duplicado rejeitado");
        Reject(()=>CustomerRepository.Save(new Customer{Name="Invalido",PersonType="FISICA",Document="52998224726"}),"inválido","CPF invalido rejeitado");
        SupplierRepository.Save(new Supplier{Name="Fornecedor sintetico",PersonType="JURIDICA",Document="11222333000181"});
        long supplier=SupplierRepository.GetAll().Single(x=>x.Name=="Fornecedor sintetico").Id;
        Check(customer>0&&supplier>0,"Cadastros comerciais persistidos");
        long p=Convert.ToInt64(Scalar("SELECT Id FROM Products WHERE Active=1 AND Unit='UN' AND CatalogRuleId IS NOT NULL ORDER BY Id LIMIT 1"));
        Check(Balance(p)==0,"Estoque inicial zerado");
        string today=DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        long po=PurchaseRepository.Save(u,null,supplier,today,"Teste integrado",[new(p,10,20)]);
        PurchaseRepository.Approve(u,po); var line=PurchaseRepository.Lines(po).Single();
        PurchaseRepository.Receive(u,po,"TESTE-01","1",today,[new(line.Id,4,"LOTE-TESTE")]);
        Check(Balance(p)==4&&PurchaseRepository.Orders().Single(x=>x.Id==po).Status=="PARCIAL","Compra parcial atualiza estoque");
        Reject(()=>PurchaseRepository.Receive(u,po,"TESTE-01","1",today,[new(line.Id,1,"LOTE-TESTE")]),"já registradas","Nota duplicada rejeitada");
        Check(Balance(p)==4,"Nota duplicada nao alterou saldo");
        PurchaseRepository.Receive(u,po,"TESTE-02","1",today,[new(line.Id,6,"LOTE-TESTE")]);
        Check(Balance(p)==10&&PurchaseRepository.Orders().Single(x=>x.Id==po).Status=="RECEBIDO","Compra total atualiza estoque");
        var payable=FinanceRepository.Snapshot(u).Titles.Where(x=>x.Source=="COMPRA").ToList();
        Check(payable.Count==2&&payable.Sum(x=>x.Amount)==200,"Dois titulos a pagar de R$ 200 no total");
        var receipt=PurchaseRepository.Receipts(po).Single(x=>x.Invoice=="TESTE-02");
        var title=payable.Single(x=>x.SourceId==receipt.Id);
        FinanceRepository.Settle(u,title.Id,today,20,"PIX","Teste");
        Reject(()=>PurchaseRepository.Reverse(u,po,receipt.Id,"Teste"),"baixas financeiras","Estorno de compra com baixa bloqueado");
        FinanceRepository.Reverse(u,FinanceRepository.Snapshot(u).Payments.Single(x=>x.TitleId==title.Id).Id,"Teste");
        PurchaseRepository.Reverse(u,po,receipt.Id,"Teste");
        Check(Balance(p)==4&&FinanceRepository.Snapshot(u).Titles.Single(x=>x.Id==title.Id).Cancelled,"Estorno de compra reverte estoque e titulo");
        long move=StockRepository.Move(u,p,4,"ENTRADA",2,"TESTE","Teste");
        Check(Balance(p)==6,"Entrada manual");
        Reject(()=>StockRepository.Move(u,p,6,"SAIDA",7,"TESTE","Teste"),"Saldo insuficiente","Saida negativa rejeitada");
        StockRepository.Reverse(u,move,"Teste"); Check(Balance(p)==4,"Estorno manual");
        ProductionRepository.Save(u,null,p,10,"OP-TESTE",today,"Teste");
        long op=ProductionRepository.Orders().Single().Id;
        for(int i=0;i<3;i++) ProductionRepository.Advance(u,op,"Teste etapa");
        Reject(()=>ProductionRepository.Finish(u,op,10,1,"Teste"),"superar","Producao acima do planejado rejeitada");
        ProductionRepository.Finish(u,op,8,2,"Teste qualidade");
        Check(Balance(p)==12&&ProductionRepository.Orders().Single().Good==8,"Producao: apenas aprovadas entram no estoque");
        var product=SalesRepository.Products().Single(x=>x.Id==p);
        long Sale(decimal qty)=>SalesRepository.Save(u,null,customer,today,"Teste","PIX",0,0,[new(0,p,product.Name,product.Unit,qty,35,0,product.Cost,Balance(p))]);
        long excessive=Sale(13); Reject(()=>SalesRepository.Approve(u,excessive),"Estoque insuficiente","Venda acima do saldo rejeitada");
        SalesRepository.Cancel(u,excessive,"Teste");
        long sale=Sale(5); SalesRepository.Approve(u,sale); Check(Balance(p)==12,"Aprovacao nao baixa estoque");
        SalesRepository.Confirm(u,sale); Check(Balance(p)==7,"Confirmacao baixa estoque uma vez");
        Reject(()=>SalesRepository.Confirm(u,sale),"aprovados","Confirmacao duplicada rejeitada");
        var receivable=FinanceRepository.Snapshot(u).Titles.Single(x=>x.Source=="VENDA"&&x.SourceId==sale);
        Check(receivable.Amount==175,"Venda gerou titulo de R$ 175");
        FinanceRepository.Settle(u,receivable.Id,today,50,"PIX","Teste");
        Check(FinanceRepository.Snapshot(u).Titles.Single(x=>x.Id==receivable.Id).Balance==125,"Baixa parcial reduz saldo a receber");
        Reject(()=>SalesRepository.Cancel(u,sale,"Teste"),"baixas financeiras","Estorno de venda com baixa bloqueado");
        // Wide date window includes UTC date rollover at midnight.
        var from=DateTime.Today.AddDays(-1); var to=DateTime.Today.AddDays(1);
        Check(AnalyticsRepository.Load(u,"Vendas",from,to).Table.Rows.Count==1,"BI inclui apenas venda confirmada");
        FinanceRepository.Reverse(u,FinanceRepository.Snapshot(u).Payments.Single(x=>x.TitleId==receivable.Id).Id,"Teste");
        SalesRepository.Cancel(u,sale,"Teste");
        Check(Balance(p)==12&&FinanceRepository.Snapshot(u).Titles.Single(x=>x.Id==receivable.Id).Cancelled,"Estorno de venda reverte estoque e titulo");
        Check(AnalyticsRepository.Load(u,"Vendas",from,to).Table.Rows.Count==0,"BI exclui venda cancelada");
        var models=Gm670ExportService.LoadModels(); Check(models.Count==136,"Biblioteca GM670");
        var model=models.First(); var image=Gm670ExportService.LoadPreview(model); Check(image.PixelWidth==1216&&image.PixelHeight==308,"Dimensoes PNG originais");
        var original=Gm670ExportService.Original(model); var n=Gm670ProjectNumberService.Reserve(models); var generated=Gm670ExportService.Generated(image,n);
        string zip=Path.Combine(Root,"labels.zip"); Gm670ExportService.SaveZipBatch([original,generated],zip);
        using(var z=ZipFile.OpenRead(zip)) { Check(z.Entries.Count==4,"ZIP de duas etiquetas"); foreach(var a in new[]{original,generated}) { using var s=z.GetEntry(a.SprName)!.Open(); using var m=new MemoryStream();s.CopyTo(m); Check(m.ToArray().SequenceEqual(a.Spr),"SPR preservado: "+a.SprName); var node=JsonNode.Parse(a.Spr)!; Check(node["ImgItemInfo"]![0]!["ImagePixPath"]!.GetValue<string>().EndsWith("/"+a.ImageName)&&z.GetEntry("Image/"+a.ImageName)!=null,"Vinculo SPR/PNG: "+a.SprName); } }
        LabelHistoryService.Record(u.Name,"ZIP lote",2,original.SprName+", "+generated.SprName,zip);
        Check(LabelHistoryService.LoadPage("",0).Projects==2,"Historico de etiquetas");
        var later=Gm670ProjectNumberService.Reserve(models); Check(long.Parse(later)>long.Parse(n),"Sequencia crescente");
        foreach(string section in AnalyticsRepository.Sections) Check(AnalyticsRepository.Load(u,section,from,to).Title==section,"Relatorio: "+section);
        Integrity();
        string backup=Path.Combine(Root,"snapshot.sygbackup"), key="Backup-"+Guid.NewGuid().ToString("N");
        BackupService.ManualProtected(backup,key); Check(BackupService.VerifyProtected(backup,key).EnvironmentId==DeploymentMode.EnvironmentId,"Backup protegido verificavel");
        Reject(()=>BackupService.VerifyProtected(backup,"incorrect-password"),"senha","Senha incorreta do backup rejeitada");
        var newer=Gm670ProjectNumberService.Reserve(models); StockRepository.Move(u,p,12,"ENTRADA",1,"TESTE","Teste pos-backup");
        BackupService.ScheduleProtected(backup,key); SecurityService.End("Teste restauracao"); Check(BackupService.ApplyPending(),"Restauracao aplicada em base descartavel");
        DatabaseService.Initialize(); SecurityService.Initialize(); u=SecurityService.Authenticate(email,password)??throw new Exception("Login apos restauracao falhou");
        Check(Balance(p)==12,"Restauracao recupera saldo anterior"); Check(long.Parse(Gm670ProjectNumberService.Reserve(models))>long.Parse(newer),"Restauracao preserva numeracao posterior");
        string operatorPass="Operator-"+Guid.NewGuid().ToString("N"); SecurityService.SaveUser(null,"Operador sintetico","operator@example.invalid","OPERADOR",true,operatorPass);
        SecurityService.End("Teste perfil"); var restricted=SecurityService.Authenticate("operator@example.invalid",operatorPass)??throw new Exception("Login operador falhou");
        Check(SecurityService.MustChange(),"Troca obrigatoria de senha temporaria"); SecurityService.ChangeOwn(operatorPass,operatorPass+"-new");
        Check(SecurityService.Allowed("Dashboard")&&!SecurityService.Allowed("Finance")&&!SecurityService.Allowed("Settings"),"Perfil restrito");
        Reject(()=>FinanceRepository.Snapshot(restricted),"não permite","Financeiro bloqueado no repositorio");
        SecurityService.End("Fim dos testes"); Integrity();
    }
}
#endif
