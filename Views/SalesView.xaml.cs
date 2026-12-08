using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using Microsoft.Win32;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
namespace SYGMA.Desktop.Views;
public partial class SalesView:UserControl
{
 private readonly UserSession _user;private List<SaleOrder> _orders=new();private bool _ready;private static readonly CultureInfo Pt=CultureInfo.GetCultureInfo("pt-BR");
 public SalesView(UserSession user){_user=user;InitializeComponent();_ready=true;Reload();}
 private void Execute(Action a){try{a();}catch(Exception e){MessageBox.Show(e.Message,"Vendas",MessageBoxButton.OK,MessageBoxImage.Warning);}}
 private void Reload()=>Execute(()=>{_orders=SalesRepository.Orders();CountText.Text=_orders.Count.ToString();PendingText.Text=_orders.Count(x=>x.Status=="APROVADO").ToString();ReceivedText.Text=_orders.Count(x=>x.Status=="FATURADO").ToString();TotalText.Text=_orders.Where(x=>x.Status=="FATURADO").Sum(x=>x.Total).ToString("C2",Pt);Filter();});
 private void Filter_Changed(object s,RoutedEventArgs e){if(_ready)Filter();}
 private void Filter(){string s=SearchBox.Text.Trim();string status=(StatusBox.SelectedItem as ComboBoxItem)?.Content?.ToString()??"Todos";var rows=_orders.Where(x=>(status=="Todos"||x.Status==status)&&(x.Number.Contains(s,StringComparison.OrdinalIgnoreCase)||x.Customer.Contains(s,StringComparison.OrdinalIgnoreCase))).ToList();OrdersGrid.ItemsSource=rows;ResultText.Text=$"{rows.Count} de {_orders.Count} pedidos • Confirmação interna, sem emissão fiscal";}
 private SaleOrder Selected()=>OrdersGrid.SelectedItem as SaleOrder??throw new InvalidOperationException("Selecione um pedido.");
 private void Open(SaleOrder? o,bool readOnly){var w=new SaleEditorWindow(_user,o,readOnly){Owner=Window.GetWindow(this)};if(w.ShowDialog()==true)Reload();}
 private void New_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Sales",SYGMA.Desktop.Data.SecurityService.Write)) New_Click_Core(sender,e); }
    private void New_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>Open(null,false));
 private void View_Click(object s,RoutedEventArgs e)=>Execute(()=>Open(Selected(),true));
 private void Edit_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Sales",SYGMA.Desktop.Data.SecurityService.Write)) Edit_Click_Core(sender,e); }
    private void Edit_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>{var o=Selected();if(o.Status!="ABERTO")throw new InvalidOperationException("Somente pedidos abertos podem ser editados.");Open(o,false);});
 private void Approve_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Sales",SYGMA.Desktop.Data.SecurityService.Approve)) Approve_Click_Core(sender,e); }
    private void Approve_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>{var o=Selected();if(MessageBox.Show($"Aprovar {o.Number}? Não reserva estoque.","Vendas",MessageBoxButton.YesNo)==MessageBoxResult.Yes){SalesRepository.Approve(_user,o.Id);Reload();}});
 private void Confirm_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Sales",SYGMA.Desktop.Data.SecurityService.Approve)) Confirm_Click_Core(sender,e); }
    private void Confirm_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>{var o=Selected();if(MessageBox.Show($"Confirmar venda {o.Number} e efetuar a baixa de estoque? Gera conta a receber se valor positivo. Não emite NF-e.","Vendas",MessageBoxButton.YesNo)==MessageBoxResult.Yes){SalesRepository.Confirm(_user,o.Id);Reload();}});
 private void Cancel_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Sales",SYGMA.Desktop.Data.SecurityService.Write)) Cancel_Click_Core(sender,e); }
    private void Cancel_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>{var o=Selected();var reason=SalesUi.Reason(Window.GetWindow(this),$"Cancelar / estornar {o.Number}");if(reason!=null){SalesRepository.Cancel(_user,o.Id,reason);Reload();}});
 private void Refresh_Click(object s,RoutedEventArgs e)=>Reload();
 private void Csv_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Sales",SYGMA.Desktop.Data.SecurityService.Export)) Csv_Click_Core(sender,e); }
    private void Csv_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>{var d=new SaveFileDialog{Filter="CSV (*.csv)|*.csv",FileName="vendas.csv"};if(d.ShowDialog()!=true)return;string Cell(string v){if(v.Length>0&&"=+-@\t\r\n".Contains(v[0]))v="'"+v;return "\""+v.Replace("\"","\"\"")+"\"";}var rows=(OrdersGrid.ItemsSource as IEnumerable<SaleOrder>)??_orders;File.WriteAllLines(d.FileName,new[]{"Pedido;Cliente;Data;Previsão;Situação;Pagamento;Valor"}.Concat(rows.Select(x=>string.Join(";",Cell(x.Number),Cell(x.Customer),Cell(BrazilianDate.Display(x.Date)),Cell(BrazilianDate.Display(x.Expected)),Cell(x.Status),Cell(x.Payment),x.Total.ToString("F2",Pt)))),new UTF8Encoding(true));});
}
