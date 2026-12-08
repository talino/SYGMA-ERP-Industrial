using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
namespace SYGMA.Desktop.Views;
public partial class ProductEditorWindow : Window
{
    private readonly Product _p;
    private readonly bool _readOnly;
    private bool _ready;
    private static readonly CultureInfo Br=CultureInfo.GetCultureInfo("pt-BR");
    public ProductEditorWindow(Product p,bool readOnly){
        _p=p.Copy();_readOnly=readOnly;InitializeComponent();
        TitleText.Text=readOnly?"Visualizar produto":p.Id==0?"Novo produto":"Editar produto";
        LoadRules(p.RuleId);SupplierBox.ItemsSource=ProductRepository.Suppliers().Where(s=>s.Active||s.Id==p.SupplierId).ToList();SupplierBox.SelectedItem=SupplierBox.Items.Cast<ProductSupplier>().FirstOrDefault(s=>s.Id==p.SupplierId);
        NameBox.Text=p.Name;BarcodeBox.Text=p.Barcode;CodeBox.Text=p.InternalCode;UnitBox.Text=p.Unit;MaterialBox.Text=p.Material;IndexBox.Text=p.Index;DiameterBox.Text=p.Diameter;ThicknessBox.Text=p.Thickness;LocationBox.Text=p.Location;ActiveBox.IsChecked=p.Active;
        CostBox.Text=p.Cost.ToString("0.00",Br);SaleBox.Text=p.Sale.ToString("0.00",Br);MinBox.Text=p.Minimum.ToString("0.##",Br);MaxBox.Text=p.Maximum.ToString("0.##",Br);StockBox.Text=p.Stock.ToString("0.##",Br);
        HistoryBox.ItemsSource=p.Id==0?new List<string>():ProductRepository.History(p.Id);
        foreach(var b in new[]{NameBox,BarcodeBox,CodeBox,UnitBox,MaterialBox,IndexBox,DiameterBox,ThicknessBox,LocationBox,CostBox,SaleBox,MinBox,MaxBox}) b.IsReadOnly=readOnly;
        BarcodeBox.IsReadOnly=readOnly||p.Id!=0;RuleBox.IsEnabled=!readOnly&&p.Id==0;RuleButton.IsEnabled=RuleBox.IsEnabled;SupplierBox.IsEnabled=!readOnly;ActiveBox.IsEnabled=!readOnly;SaveButton.Visibility=readOnly?Visibility.Collapsed:Visibility.Visible;_ready=true;
    }
    private void LoadRules(long id){var used=ProductRepository.GetAll().Select(p=>p.RuleId).ToHashSet();RuleBox.ItemsSource=ProductRepository.Rules().Where(r=>(r.Id==id&&(_p.Id!=0||!used.Contains(r.Id)))||(r.Active&&!used.Contains(r.Id))).ToList();RuleBox.SelectedItem=RuleBox.Items.Cast<OpticalRule>().FirstOrDefault(r=>r.Id==id);}
    private void Rule_Changed(object sender,SelectionChangedEventArgs e){if(!_ready||_p.Id!=0||RuleBox.SelectedItem is not OpticalRule r)return;NameBox.Text=$"{r.Manufacturer} {r.Line} {r.Treatment} Base {r.Base} ADD {r.Addition} {r.Side}".Trim();}
    private void NewRule_Click(object sender,RoutedEventArgs e){var w=new OpticalRuleWindow(_p){Owner=this};if(w.ShowDialog()==true){LoadRules(w.RuleId);if(RuleBox.SelectedItem is null)MessageBox.Show("Esta combinação já possui produto. Escolha outra.","Produto");}}
    private static decimal Number(TextBox box){if(!decimal.TryParse(box.Text.Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var n))throw new ArgumentException("Informe valores numéricos sem separador de milhares.");return n;}
    private void Save_Click(object sender,RoutedEventArgs e){if(_readOnly)return;try{
        if(_p.Id==0)_p.RuleId=(RuleBox.SelectedItem as OpticalRule)?.Id??0;
        _p.Name=NameBox.Text;_p.Barcode=BarcodeBox.Text;_p.InternalCode=CodeBox.Text.Trim();_p.Unit=UnitBox.Text;_p.Material=MaterialBox.Text.Trim();_p.Index=IndexBox.Text.Trim();_p.Diameter=DiameterBox.Text.Trim();_p.Thickness=ThicknessBox.Text.Trim();_p.Location=LocationBox.Text.Trim();_p.Active=ActiveBox.IsChecked==true;
        _p.Cost=Number(CostBox);_p.Sale=Number(SaleBox);_p.Minimum=Number(MinBox);_p.Maximum=Number(MaxBox);_p.SupplierId=(SupplierBox.SelectedItem as ProductSupplier)?.Id??0;
        ProductRepository.Save(_p);DialogResult=true;
    }catch(Exception ex){MessageBox.Show(ex.Message,"Produto",MessageBoxButton.OK,MessageBoxImage.Warning);}}
}
