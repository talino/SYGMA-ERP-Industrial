using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using Microsoft.Win32;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
namespace SYGMA.Desktop.Views;

public partial class ProductionView:UserControl
{
    private readonly UserSession _user;
    private List<ProductionOrder> _orders=new();
    private bool _ready;
    public event Action<string>? LabelRequested;
    public ProductionView(UserSession user){_user=user;InitializeComponent();_ready=true;Reload();}
    private void Execute(Action action){try{action();}catch(Exception e){MessageBox.Show(e.Message,"Produção",MessageBoxButton.OK,MessageBoxImage.Warning);}}
    private void Reload()=>Execute(()=>{_orders=ProductionRepository.Orders();OpenText.Text=_orders.Count(x=>x.Status=="ABERTA").ToString();ProgressText.Text=_orders.Count(x=>x.Status=="EM_PRODUCAO").ToString();FinishedText.Text=_orders.Count(x=>x.Status=="FINALIZADA").ToString();GoodText.Text=_orders.Where(x=>x.Status=="FINALIZADA").Sum(x=>(long)x.Good).ToString("N0",SalesUi.Pt);Filter();});
    private void Filter_Changed(object s,RoutedEventArgs e){if(_ready)Filter();}
    private void Filter(){string search=SearchBox.Text.Trim();string status=(StatusBox.SelectedItem as ComboBoxItem)?.Content?.ToString()??"Todos";var rows=_orders.Where(o=>(status=="Todos"||o.Status==status)&&new[]{o.Number,o.Product,o.Barcode,o.Batch}.Any(s=>s.Contains(search,StringComparison.OrdinalIgnoreCase))).ToList();OrdersGrid.ItemsSource=rows;ResultText.Text=$"{rows.Count} de {_orders.Count} ordens • Estoque recebe somente lentes aprovadas na qualidade. Matéria-prima: registro informativo.";}
    private ProductionOrder Selected()=>OrdersGrid.SelectedItem as ProductionOrder??throw new InvalidOperationException("Selecione uma ordem de produção.");
    private void Open(ProductionOrder? order,bool readOnly){var w=new ProductionEditorWindow(_user,order,readOnly){Owner=Window.GetWindow(this)};if(w.ShowDialog()==true)Reload();}
    private void New_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Production",SYGMA.Desktop.Data.SecurityService.Write)) New_Click_Core(sender,e); }
    private void New_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>Open(null,false));
    private void View_Click(object s,RoutedEventArgs e)=>Execute(()=>Open(Selected(),true));
    private void Edit_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Production",SYGMA.Desktop.Data.SecurityService.Write)) Edit_Click_Core(sender,e); }
    private void Edit_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>{var o=Selected();if(o.Status!="ABERTA")throw new InvalidOperationException("Somente ordens abertas podem ser editadas.");Open(o,false);});
    private void Advance_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Production",SYGMA.Desktop.Data.SecurityService.Write)) Advance_Click_Core(sender,e); }
    private void Advance_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>{var o=Selected();string next=(o.Status,o.Stage) switch{("ABERTA","PLANEJAMENTO")=>"Separação de matéria-prima",("EM_PRODUCAO","SEPARACAO")=>"Fabricação (registre os materiais separados)",("EM_PRODUCAO","FABRICACAO")=>"Controle de qualidade",_=>throw new InvalidOperationException("Não há próxima etapa. Em qualidade, utilize Finalizar.")};var n=ProductionEditorWindow.Note(Window.GetWindow(this),next,"Registro obrigatório da etapa");if(n!=null){ProductionRepository.Advance(_user,o.Id,n);Reload();}});
    private void Finish_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Production",SYGMA.Desktop.Data.SecurityService.Approve)) Finish_Click_Core(sender,e); }
    private void Finish_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>{var o=Selected();if(o.Status!="EM_PRODUCAO"||o.Stage!="QUALIDADE")throw new InvalidOperationException("Avance a ordem até a etapa QUALIDADE.");var w=new ProductionQualityWindow(_user,o){Owner=Window.GetWindow(this)};if(w.ShowDialog()==true)Reload();});
    private void Label_Click(object s,RoutedEventArgs e)=>Execute(()=>{var o=Selected();if(o.Status!="FINALIZADA"||o.Good<=0)throw new InvalidOperationException("Gere etiquetas de ordens finalizadas com lentes aprovadas.");if(!ProductionRepository.Products().Any(p=>p.Id==o.ProductId&&p.Active))throw new InvalidOperationException("Produto inativo. Reative antes de gerar a etiqueta.");LabelRequested?.Invoke(o.Barcode);});
    private void Cancel_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Production",SYGMA.Desktop.Data.SecurityService.Write)) Cancel_Click_Core(sender,e); }
    private void Cancel_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>{var o=Selected();if(o.Status=="CANCELADA")throw new InvalidOperationException("Ordem já cancelada.");var reason=ProductionEditorWindow.Note(Window.GetWindow(this),$"Cancelar / estornar {o.Number}","Motivo obrigatório (ADMIN). Se finalizada, a entrada elegível será estornada.");if(reason!=null){ProductionRepository.Cancel(_user,o.Id,reason);Reload();}});
    private void Refresh_Click(object s,RoutedEventArgs e)=>Reload();
    private void Csv_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Production",SYGMA.Desktop.Data.SecurityService.Export)) Csv_Click_Core(sender,e); }
    private void Csv_Click_Core(object s,RoutedEventArgs e)=>Execute(()=>{var d=new SaveFileDialog{Filter="CSV (*.csv)|*.csv",FileName="producao.csv"};if(d.ShowDialog()!=true)return;string Cell(string v){if(v.Length>0&&"=+-@\t\r\n".Contains(v[0]))v="'"+v;return "\""+v.Replace("\"","\"\"")+"\"";}var rows=(OrdersGrid.ItemsSource as IEnumerable<ProductionOrder>)??_orders;File.WriteAllLines(d.FileName,new[]{"Ordem;Produto;Código;Lote;Planejado;Aprovado;Rejeitado;Não produzido;Etapa;Situação;Previsão;Criação;Operador"}.Concat(rows.Select(o=>string.Join(";",Cell(o.Number),Cell(o.Product),Cell(o.Barcode),Cell(o.Batch),o.Planned,o.Good,o.Rejected,o.Status=="FINALIZADA"?o.NotProduced.ToString():"",Cell(o.Stage),Cell(o.Status),Cell(BrazilianDate.Display(o.Expected)),Cell(BrazilianDate.Display(o.Created)),Cell(o.Operator)))),new UTF8Encoding(true));});
}
