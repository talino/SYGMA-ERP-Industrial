using Microsoft.Win32;
using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace SYGMA.Desktop.Views;
public partial class StockView : UserControl
{
    private readonly UserSession _user; private bool _ready;
    private static readonly CultureInfo Br=CultureInfo.GetCultureInfo("pt-BR");
    private List<StockRecord> _stock=new();private List<StockEvent> _history=new();
    public StockView(UserSession user,bool history=false){_user=user;InitializeComponent();Tabs.SelectedIndex=history?1:0;Reload();}
    private void Warn(string message)=>MessageBox.Show(message,"Estoque",MessageBoxButton.OK,MessageBoxImage.Information);
    private void Reload(){try{_ready=false;_stock=StockRepository.GetStock();_history=StockRepository.GetHistory();TotalText.Text=_stock.Count.ToString();UnitsText.Text=_stock.Sum(p=>p.Balance).ToString("N3",Br);LowText.Text=_stock.Count(p=>p.Active&&p.Balance<=p.Minimum).ToString();ValueText.Text=_stock.Sum(p=>p.Value).ToString("C2",Br);_ready=true;Apply();}catch(Exception ex){_ready=false;Warn(ex.Message);}}
    private void Filter_Changed(object sender,RoutedEventArgs e){if(_ready)Apply();}
    private static bool Contains(string term,params string[] fields)=>fields.Any(f=>f.Contains(term,StringComparison.CurrentCultureIgnoreCase));
    private void Apply(){string search=SearchBox.Text.Trim();string status=(StatusBox.SelectedItem as ComboBoxItem)?.Content?.ToString()??"Todos";var filtered=_stock.Where(p=>(status=="Todos"||status==p.Status)&&Contains(search,p.Product,p.Barcode,p.Location)).ToList();StockGrid.ItemsSource=filtered;StockResult.Text=$"{filtered.Count} de {_stock.Count} produtos • Saldo oficial: Inventory • Valor a custo cadastrado (não é avaliação contábil).";string term=HistorySearch.Text.Trim();var events=_history.Where(m=>Contains(term,m.Id.ToString(),m.Product,m.Barcode,m.Operation,m.Batch,m.Notes,m.Operator,m.Created,BrazilianDate.Display(m.Created),m.Origin)).ToList();HistoryGrid.ItemsSource=events;HistoryResult.Text=$"{events.Count} de {_history.Count} movimentações • Históricos legados e manuais preservados.";}
    private void Search_KeyDown(object sender,KeyEventArgs e){if(e.Key!=Key.Enter||!_ready)return;var matches=_stock.Where(p=>p.Barcode.Equals(SearchBox.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToList();if(matches.Count==1){StatusBox.SelectedIndex=0;Apply();StockGrid.SelectedItem=matches[0];StockGrid.ScrollIntoView(matches[0]);}else Warn("Código de barras não encontrado ou ambíguo.");e.Handled=true;}
    private void Move_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Stock",SYGMA.Desktop.Data.SecurityService.Write)) Move_Click_Core(sender,e); }
    private void Move_Click_Core(object sender,RoutedEventArgs e){if(!_ready)return;if(StockGrid.SelectedItem is not StockRecord p){Warn("Selecione um produto.");return;}if(!p.Active){Warn("Produto inativo.");return;}try{var w=new StockOperationWindow(_user,p,((Button)sender).Tag.ToString()!){Owner=Window.GetWindow(this)};if(w.ShowDialog()==true){Reload();StockGrid.SelectedItem=_stock.FirstOrDefault(x=>x.Id==p.Id);}}catch(Exception ex){Warn(ex.Message);}}
    private void Reverse_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Stock",SYGMA.Desktop.Data.SecurityService.Write)) Reverse_Click_Core(sender,e); }
    private void Reverse_Click_Core(object sender,RoutedEventArgs e){if(!_ready)return;if(!_user.Role.Equals("ADMIN",StringComparison.OrdinalIgnoreCase)){Warn("Estorno exclusivo do administrador.");return;}if(HistoryGrid.SelectedItem is not StockEvent m||!m.CanReverse){Warn("Selecione uma movimentação manual nova, não estornada.");return;}try{var w=new StockOperationWindow(_user,m){Owner=Window.GetWindow(this)};if(w.ShowDialog()==true)Reload();}catch(Exception ex){Warn(ex.Message);}}
    private void Refresh_Click(object sender,RoutedEventArgs e)=>Reload();
    private void History_SelectionChanged(object sender,SelectionChangedEventArgs e){if(DetailText!=null)DetailText.Text=HistoryGrid.SelectedItem is StockEvent m?$"Lote: {m.Batch} | Justificativa: {m.Notes}":"Selecione uma movimentação para consultar a justificativa e o lote.";}
    private static string Q(string s){if(s.Length>0&&"=+-@\t\r".Contains(s[0]))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
    private static string N(decimal d)=>d.ToString(Br);
    private void Export(string name,string header,IEnumerable<string[]> rows){var d=new SaveFileDialog{Filter="CSV (*.csv)|*.csv",DefaultExt=".csv",AddExtension=true,FileName=name};if(d.ShowDialog()!=true)return;try{using var w=new StreamWriter(d.FileName,false,new UTF8Encoding(true));w.WriteLine(header);foreach(var r in rows)w.WriteLine(string.Join(";",r.Select(Q)));Warn("CSV exportado com os resultados filtrados.");}catch(Exception ex){Warn(ex.Message);}}
    private void StockCsv_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Stock",SYGMA.Desktop.Data.SecurityService.Export)) StockCsv_Click_Core(sender,e); }
    private void StockCsv_Click_Core(object sender,RoutedEventArgs e)=>Export("sygma-estoque.csv","ID;Produto;Codigo;Unidade;Saldo;Minimo;Maximo;Local;Custo;Valor;Situacao",StockGrid.Items.OfType<StockRecord>().Select(p=>new[]{p.Id.ToString(),p.Product,p.Barcode,p.Unit,N(p.Balance),N(p.Minimum),N(p.Maximum),p.Location,N(p.Cost),N(p.Value),p.Status}));
    private void HistoryCsv_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Stock",SYGMA.Desktop.Data.SecurityService.Export)) HistoryCsv_Click_Core(sender,e); }
    private void HistoryCsv_Click_Core(object sender,RoutedEventArgs e)=>Export("sygma-movimentacoes.csv","ID;Produto;Codigo;Operacao;Quantidade;SaldoAnterior;SaldoNovo;Lote;Justificativa;Data;Operador;Origem",HistoryGrid.Items.OfType<StockEvent>().Select(m=>new[]{m.Id.ToString(),m.Product,m.Barcode,m.Operation,N(m.Quantity),N(m.Before),N(m.After),m.Batch,m.Notes,BrazilianDate.Display(m.Created),m.Operator,m.Origin}));
}
