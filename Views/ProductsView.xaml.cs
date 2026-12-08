using Microsoft.Win32;
using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
namespace SYGMA.Desktop.Views;
public partial class ProductsView : UserControl
{
    private List<Product> _all=new();private bool _ready;
    public event Action<string>? LabelRequested;
    public ProductsView(){InitializeComponent();Reload();}
    private void Reload(){try{_ready=false;_all=ProductRepository.GetAll();TotalText.Text=_all.Count.ToString();ActiveText.Text=_all.Count(p=>p.Active).ToString();BrandsText.Text=_all.Where(p=>p.Manufacturer.Length>0).Select(p=>p.Manufacturer).Distinct().Count().ToString();LowText.Text=_all.Count(p=>p.Active&&p.Stock<=p.Minimum).ToString();
        Populate(BrandBox,_all.Select(p=>p.Manufacturer));Populate(LineBox,_all.Select(p=>p.Line));Populate(TreatmentBox,_all.Select(p=>p.Treatment));Populate(BaseBox,_all.Select(p=>p.Base));Populate(AddBox,_all.Select(p=>p.Addition));Populate(StatusBox,new[]{"Ativo","Inativo"});_ready=true;ApplyFilter();}catch(Exception ex){_ready=true;Warn(ex.Message);}}
    private static void Populate(ComboBox box,IEnumerable<string> source){string? old=box.SelectedItem as string;box.ItemsSource=new[]{"Todos"}.Concat(source.Where(s=>s.Length>0&&s!="Todos").Distinct().OrderBy(s=>s)).ToList();box.SelectedItem=old;if(box.SelectedIndex<0)box.SelectedIndex=0;}
    private static bool Match(ComboBox box,string value)=>box.SelectedIndex<=0||Equals(box.SelectedItem,value);
    private void Filter_Changed(object sender,RoutedEventArgs e){if(_ready)ApplyFilter();}
    private void ApplyFilter(){string search=SearchBox.Text.Trim();var list=_all.Where(p=>Match(BrandBox,p.Manufacturer)&&Match(LineBox,p.Line)&&Match(TreatmentBox,p.Treatment)&&Match(BaseBox,p.Base)&&Match(AddBox,p.Addition)&&Match(StatusBox,p.Status)&&new[]{p.Name,p.Barcode,p.InternalCode,p.Supplier,p.Manufacturer,p.Line,p.Treatment,p.Base,p.Addition,p.Side}.Any(s=>s.Contains(search,StringComparison.CurrentCultureIgnoreCase))).ToList();ProductGrid.ItemsSource=list;ResultText.Text=$"{list.Count} de {_all.Count} produtos • Saldo: Inventory • Margem bruta sobre venda";}
    private Product? Selected=>ProductGrid.SelectedItem as Product;
    private static void Warn(string text)=>MessageBox.Show(text,"Produtos e lentes",MessageBoxButton.OK,MessageBoxImage.Information);
    private void Edit(Product p,bool readOnly=false){try{var w=new ProductEditorWindow(p,readOnly){Owner=Window.GetWindow(this)};if(w.ShowDialog()==true)Reload();}catch(Exception ex){Warn(ex.Message);}}
    private void New_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Products",SYGMA.Desktop.Data.SecurityService.Write)) New_Click_Core(sender,e); }
    private void New_Click_Core(object sender,RoutedEventArgs e)=>Edit(new Product());
    private void View_Click(object sender,RoutedEventArgs e){if(Selected is Product p)Edit(p,true);else Warn("Selecione um produto.");}
    private void Edit_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Products",SYGMA.Desktop.Data.SecurityService.Write)) Edit_Click_Core(sender,e); }
    private void Edit_Click_Core(object sender,RoutedEventArgs e){if(Selected is Product p)Edit(p);else Warn("Selecione um produto.");}
    private void Duplicate_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Products",SYGMA.Desktop.Data.SecurityService.Write)) Duplicate_Click_Core(sender,e); }
    private void Duplicate_Click_Core(object sender,RoutedEventArgs e){if(Selected is not Product p){Warn("Selecione um produto.");return;}var copy=p.Copy();copy.Id=0;copy.RuleId=0;copy.Barcode="";copy.InternalCode="";copy.Stock=0;copy.Active=true;Edit(copy);}
    private void Label_Click(object sender,RoutedEventArgs e){if(Selected is Product p&&p.Active&&p.Category=="LENTE")LabelRequested?.Invoke(p.Barcode);else Warn("Selecione uma lente ativa.");}
    private void Toggle_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Products",SYGMA.Desktop.Data.SecurityService.Write)) Toggle_Click_Core(sender,e); }
    private void Toggle_Click_Core(object sender,RoutedEventArgs e){if(Selected is not Product p){Warn("Selecione um produto.");return;}if(MessageBox.Show($"{(p.Active?"Inativar":"Ativar")} o produto? O saldo e o histórico serão preservados.","Confirmar",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;try{ProductRepository.SetActive(p.Id,!p.Active);Reload();}catch(Exception ex){Warn(ex.Message);}}
    private void Grid_SelectionChanged(object sender,SelectionChangedEventArgs e){if(ToggleButton!=null)ToggleButton.Content=Selected is Product p?(p.Active?"Inativar":"Ativar"):"Ativar / inativar";}
    private void Refresh_Click(object sender,RoutedEventArgs e)=>Reload();
    private void Rule_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Products",SYGMA.Desktop.Data.SecurityService.Write)) Rule_Click_Core(sender,e); }
    private void Rule_Click_Core(object sender,RoutedEventArgs e){var w=new OpticalRuleWindow(Selected){Owner=Window.GetWindow(this)};if(w.ShowDialog()==true)Warn("Combinação disponível no cadastro de novo produto, se ainda não vinculada.");}
    private void Csv_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Products",SYGMA.Desktop.Data.SecurityService.Export)) Csv_Click_Core(sender,e); }
    private void Csv_Click_Core(object sender,RoutedEventArgs e){var d=new SaveFileDialog{Filter="CSV (*.csv)|*.csv",DefaultExt=".csv",AddExtension=true,FileName="sygma-produtos.csv"};if(d.ShowDialog()!=true)return;try{string Q(string s){if(s.Length>0&&"=+-@\t\r".Contains(s[0]))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}var br=CultureInfo.GetCultureInfo("pt-BR");using var writer=new StreamWriter(d.FileName,false,new UTF8Encoding(true));writer.WriteLine("ID;Produto;Codigo;Fabricante;Linha;Tratamento;Base;Adicao;Lado;Saldo;Custo;Venda;Fornecedor;Situacao");foreach(Product p in ProductGrid.Items)writer.WriteLine(string.Join(";",new[]{p.Id.ToString(),p.Name,p.Barcode,p.Manufacturer,p.Line,p.Treatment,p.Base,p.Addition,p.Side,p.Stock.ToString(br),p.Cost.ToString(br),p.Sale.ToString(br),p.Supplier,p.Status}.Select(Q)));Warn("CSV exportado (resultados filtrados).");}catch(Exception ex){Warn(ex.Message);}}
}
