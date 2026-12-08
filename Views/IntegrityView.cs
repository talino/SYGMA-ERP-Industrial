using SYGMA.Desktop.Data;
using System.Windows;
using System.Windows.Controls;
namespace SYGMA.Desktop.Views;
public sealed class IntegrityView : UserControl
{
    private readonly DataGrid grid=SalesUi.Grid(260);
    private readonly TextBlock status=SalesUi.Text("Clique em Conferir saldos para consultar o banco atual.");
    private List<StockDifference>? rows;
    public IntegrityView(){SecurityService.Require("Settings");var p=SalesUi.Panel();Content=p;p.Children.Add(SalesUi.Text("Reconciliação do saldo legado"));p.Children.Add(SalesUi.Text("Inventory é a fonte oficial. A correção sincroniza somente Products.Quantity; não movimenta estoque nem altera o histórico de movimentações. Confira os saldos físicos e faça backup antes de confirmar."));var bar=new WrapPanel();p.Children.Add(bar);bar.Children.Add(SalesUi.Button("Conferir saldos",Reload));bar.Children.Add(SalesUi.Button("Sincronizar divergências",Apply,true));SalesUi.Col(grid,"ID","Id",60);SalesUi.Col(grid,"Produto","Product",300);SalesUi.Col(grid,"Saldo legado","Legacy",120);SalesUi.Col(grid,"Saldo oficial","Official",120);p.Children.Add(grid);p.Children.Add(status);}
    private void Reload(){rows=IntegrityMaintenance.Preview();grid.ItemsSource=rows;status.Text=$"{rows.Count} divergência(s) entre os campos de saldo.";}
    private void Apply(){if(rows==null||rows.Count==0){MessageBox.Show("Confira os saldos primeiro. Nenhuma alteração a realizar.");return;}if(MessageBox.Show($"Sincronizar {rows.Count} saldo(s) legado(s) com Inventory? Confirme somente após conferir os saldos e fazer backup.","Conferência de estoque",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;int count=IntegrityMaintenance.Reconcile(rows);Reload();MessageBox.Show($"{count} saldo(s) sincronizado(s). Saldo oficial preservado; evento registrado na auditoria.");}
}
