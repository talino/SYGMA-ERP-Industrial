using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using Microsoft.Win32;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
namespace SYGMA.Desktop.Views;
public partial class PurchasesView:UserControl
{
 private readonly UserSession _user; private List<PurchaseOrder> _orders=new(); private bool _ready; private static readonly CultureInfo Pt=CultureInfo.GetCultureInfo("pt-BR");
 public PurchasesView(UserSession user){_user=user;InitializeComponent();_ready=true;Reload();}
 private void Error(Exception e)=>MessageBox.Show(e.Message,"Compras",MessageBoxButton.OK,MessageBoxImage.Warning);
 private void Reload(){try{_orders=PurchaseRepository.Orders();CountText.Text=_orders.Count.ToString();PendingText.Text=_orders.Count(x=>x.Status is "APROVADO" or "PARCIAL").ToString();ReceivedText.Text=_orders.Count(x=>x.Status=="RECEBIDO").ToString();TotalText.Text=_orders.Where(x=>x.Status!="CANCELADO").Sum(x=>x.Total).ToString("C2",Pt);Filter();}catch(Exception e){Error(e);}}
 private void Filter_Changed(object sender,RoutedEventArgs e){if(_ready)Filter();}
 private void Filter(){string s=SearchBox.Text.Trim();string status=(StatusBox.SelectedItem as ComboBoxItem)?.Content?.ToString()??"Todos";var rows=_orders.Where(x=>(status=="Todos"||x.Status==status)&&(x.Number.Contains(s,StringComparison.OrdinalIgnoreCase)||x.Supplier.Contains(s,StringComparison.OrdinalIgnoreCase))).ToList();OrdersGrid.ItemsSource=rows;ResultText.Text=$"{rows.Count} de {_orders.Count} pedidos";}
 private PurchaseOrder Selected()=>OrdersGrid.SelectedItem as PurchaseOrder??throw new InvalidOperationException("Selecione um pedido.");
 private void Execute(Action action){try{action();}catch(Exception e){Error(e);}}
 private void Open(PurchaseOrder? order,bool readOnly){var w=new PurchaseEditorWindow(_user,order,readOnly){Owner=Window.GetWindow(this)};if(w.ShowDialog()==true)Reload();}
 private void New_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Purchases",SYGMA.Desktop.Data.SecurityService.Write)) New_Click_Core(sender,e); }
    private void New_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>Open(null,false));
 private void View_Click(object s,RoutedEventArgs e)=>Execute(()=>Open(Selected(),true));
 private void Edit_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Purchases",SYGMA.Desktop.Data.SecurityService.Write)) Edit_Click_Core(sender,e); }
    private void Edit_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>{var o=Selected();if(o.Status!="ABERTO")throw new InvalidOperationException("Somente pedidos abertos podem ser editados.");Open(o,false);});
 private void Approve_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Purchases",SYGMA.Desktop.Data.SecurityService.Approve)) Approve_Click_Core(sender,e); }
    private void Approve_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>{var o=Selected();if(MessageBox.Show($"Aprovar {o.Number}?", "Compras",MessageBoxButton.YesNo)==MessageBoxResult.Yes){PurchaseRepository.Approve(_user,o.Id);Reload();}});
 private void Receive_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Purchases",SYGMA.Desktop.Data.SecurityService.Approve)) Receive_Click_Core(sender,e); }
    private void Receive_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>{var o=Selected();if(o.Status is not ("APROVADO" or "PARCIAL"))throw new InvalidOperationException("Aprove o pedido antes de receber.");var w=new PurchaseReceiveWindow(_user,o){Owner=Window.GetWindow(this)};if(w.ShowDialog()==true)Reload();});
 private void Receipts_Click(object s,RoutedEventArgs e)=>Execute(()=>{var w=new PurchaseReceiptsWindow(_user,Selected()){Owner=Window.GetWindow(this)};w.ShowDialog();Reload();});
 private void Cancel_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Purchases",SYGMA.Desktop.Data.SecurityService.Write)) Cancel_Click_Core(sender,e); }
    private void Cancel_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>{var o=Selected();string? reason=PurchaseUi.Reason(Window.GetWindow(this),$"Cancelar {o.Number}");if(reason!=null){PurchaseRepository.Cancel(_user,o.Id,reason);Reload();}});
 private void Refresh_Click(object s,RoutedEventArgs e)=>Reload();
 private void Csv_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Purchases",SYGMA.Desktop.Data.SecurityService.Export)) Csv_Click_Core(sender,e); }
    private void Csv_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>{var d=new SaveFileDialog{Filter="CSV (*.csv)|*.csv",FileName="compras.csv"};if(d.ShowDialog()!=true)return;string Cell(string v){if(v.Length>0&&"=+-@\t\r\n".Contains(v[0]))v="'"+v;return "\""+v.Replace("\"","\"\"")+"\"";}var rows=(OrdersGrid.ItemsSource as IEnumerable<PurchaseOrder>)??_orders;File.WriteAllLines(d.FileName,new[]{"Pedido;Fornecedor;Data;Previsão;Situação;Valor"}.Concat(rows.Select(x=>string.Join(";",Cell(x.Number),Cell(x.Supplier),Cell(BrazilianDate.Display(x.Date)),Cell(BrazilianDate.Display(x.Expected)),Cell(x.Status),x.Total.ToString("F2",Pt)))),new UTF8Encoding(true));});
}
