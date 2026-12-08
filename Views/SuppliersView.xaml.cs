using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SYGMA.Desktop.Views;
public partial class SuppliersView : UserControl
{
    private List<Supplier> _suppliers = new();
    private bool _ready;
    public SuppliersView() { InitializeComponent(); _ready = true; Reload(); }
    private void Reload()
    {
        try
        {
            _suppliers = SupplierRepository.GetAll();
            TotalText.Text = _suppliers.Count.ToString();
            ActiveText.Text = _suppliers.Count(c => c.Active).ToString();
            InactiveText.Text = _suppliers.Count(c => !c.Active).ToString();
            PurchaseText.Text = _suppliers.Sum(c => c.PurchaseCount).ToString();
            ApplyFilter();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Não foi possível carregar fornecedores", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void Filter_Changed(object sender, RoutedEventArgs e) { if (_ready) ApplyFilter(); }
    private void ApplyFilter()
    {
        string search = SearchBox.Text.Trim();
        string doc = SupplierRepository.NormalizeDocument(search);
        var list = _suppliers.Where(c => (TypeBox.SelectedIndex <= 0 || c.PersonType == (TypeBox.SelectedIndex == 1 ? "FISICA" : TypeBox.SelectedIndex == 2 ? "JURIDICA" : ""))
            && (StatusBox.SelectedIndex <= 0 || c.Active == (StatusBox.SelectedIndex == 1))
            && (search.Length == 0 || new[] { c.Name, c.TradeName, c.Document, c.Email, c.Phone, c.MobilePhone, c.City, c.Category }.Any(s => s.Contains(search, StringComparison.CurrentCultureIgnoreCase))
            || (doc.Length > 0 && SupplierRepository.NormalizeDocument(c.Document).Contains(doc, StringComparison.OrdinalIgnoreCase)))).ToList();
        SupplierGrid.ItemsSource = list;
        ResultText.Text = $"{list.Count} de {_suppliers.Count} fornecedores" + (list.Count == 0 ? " — nenhum resultado" : "");
    }
    private Supplier? Selected => SupplierGrid.SelectedItem as Supplier;
    private void New_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Suppliers",SYGMA.Desktop.Data.SecurityService.Write)) New_Click_Core(sender,e); }
    private void New_Click_Core(object sender, RoutedEventArgs e) => OpenEditor(new Supplier(), false);
    private void View_Click(object sender, RoutedEventArgs e) { if (Selected is Supplier c) OpenEditor(c, true); else AskSelection(); }
    private void Edit_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Suppliers",SYGMA.Desktop.Data.SecurityService.Write)) Edit_Click_Core(sender,e); }
    private void Edit_Click_Core(object sender, RoutedEventArgs e) { if (Selected is Supplier c) OpenEditor(c, false); else AskSelection(); }
    private void Refresh_Click(object sender, RoutedEventArgs e) => Reload();
    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e)
    { if(!SecurityService.Permit("Suppliers",SecurityService.Write))return; 
        if (e.OriginalSource is DependencyObject obj && ItemsControl.ContainerFromElement(SupplierGrid, obj) is DataGridRow && Selected is Supplier c) OpenEditor(c, false);
    }
    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    { if (_ready) ToggleButton.Content = Selected is Supplier c ? (c.Active ? "Inativar" : "Ativar") : "Ativar / inativar"; }
    private static void AskSelection() => MessageBox.Show("Selecione um fornecedor na lista.", "Fornecedores");
    private void OpenEditor(Supplier customer, bool readOnly)
    {
        var window = new SupplierEditorWindow(customer, readOnly) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true) Reload();
    }
    private void Toggle_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Suppliers",SYGMA.Desktop.Data.SecurityService.Write)) Toggle_Click_Core(sender,e); }
    private void Toggle_Click_Core(object sender, RoutedEventArgs e)
    {
        if (Selected is not Supplier c) { AskSelection(); return; }
        if (MessageBox.Show($"{(c.Active ? "Inativar" : "Ativar")} o fornecedor selecionado? O cadastro será preservado.", "Confirmar alteração", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { SupplierRepository.SetActive(c.Id, !c.Active); Reload(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Não foi possível alterar o fornecedor", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
}
