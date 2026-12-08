using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SYGMA.Desktop.Views;
public partial class CustomersView : UserControl
{
    private List<Customer> _customers = new();
    private bool _ready;
    public CustomersView() { InitializeComponent(); _ready = true; Reload(); }
    private void Reload()
    {
        try
        {
            _customers = CustomerRepository.GetAll();
            TotalText.Text = _customers.Count.ToString();
            ActiveText.Text = _customers.Count(c => c.Active).ToString();
            InactiveText.Text = _customers.Count(c => !c.Active).ToString();
            CreditText.Text = _customers.Sum(c => c.CreditLimit).ToString("C2", CultureInfo.GetCultureInfo("pt-BR"));
            ApplyFilter();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Não foi possível carregar clientes", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void Filter_Changed(object sender, RoutedEventArgs e) { if (_ready) ApplyFilter(); }
    private void ApplyFilter()
    {
        string search = SearchBox.Text.Trim();
        string doc = CustomerRepository.NormalizeDocument(search);
        var list = _customers.Where(c => (TypeBox.SelectedIndex <= 0 || c.PersonType == (TypeBox.SelectedIndex == 1 ? "FISICA" : "JURIDICA"))
            && (StatusBox.SelectedIndex <= 0 || c.Active == (StatusBox.SelectedIndex == 1))
            && (search.Length == 0 || new[] { c.Name, c.TradeName, c.Document, c.Email, c.Phone, c.MobilePhone, c.City }.Any(s => s.Contains(search, StringComparison.CurrentCultureIgnoreCase))
            || (doc.Length > 0 && CustomerRepository.NormalizeDocument(c.Document).Contains(doc, StringComparison.OrdinalIgnoreCase)))).ToList();
        CustomerGrid.ItemsSource = list;
        ResultText.Text = $"{list.Count} de {_customers.Count} clientes" + (list.Count == 0 ? " — nenhum resultado" : "");
    }
    private Customer? Selected => CustomerGrid.SelectedItem as Customer;
    private void New_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Customers",SYGMA.Desktop.Data.SecurityService.Write)) New_Click_Core(sender,e); }
    private void New_Click_Core(object sender, RoutedEventArgs e) => OpenEditor(new Customer(), false);
    private void View_Click(object sender, RoutedEventArgs e) { if (Selected is Customer c) OpenEditor(c, true); else AskSelection(); }
    private void Edit_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Customers",SYGMA.Desktop.Data.SecurityService.Write)) Edit_Click_Core(sender,e); }
    private void Edit_Click_Core(object sender, RoutedEventArgs e) { if (Selected is Customer c) OpenEditor(c, false); else AskSelection(); }
    private void Refresh_Click(object sender, RoutedEventArgs e) => Reload();
    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e)
    { if(!SecurityService.Permit("Customers",SecurityService.Write))return; 
        if (e.OriginalSource is DependencyObject obj && ItemsControl.ContainerFromElement(CustomerGrid, obj) is DataGridRow && Selected is Customer c) OpenEditor(c, false);
    }
    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    { if (_ready) ToggleButton.Content = Selected is Customer c ? (c.Active ? "Inativar" : "Ativar") : "Ativar / inativar"; }
    private static void AskSelection() => MessageBox.Show("Selecione um cliente na lista.", "Clientes");
    private void OpenEditor(Customer customer, bool readOnly)
    {
        var window = new CustomerEditorWindow(customer, readOnly) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true) Reload();
    }
    private void Toggle_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Customers",SYGMA.Desktop.Data.SecurityService.Write)) Toggle_Click_Core(sender,e); }
    private void Toggle_Click_Core(object sender, RoutedEventArgs e)
    {
        if (Selected is not Customer c) { AskSelection(); return; }
        if (MessageBox.Show($"{(c.Active ? "Inativar" : "Ativar")} o cliente selecionado? O cadastro será preservado.", "Confirmar alteração", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { CustomerRepository.SetActive(c.Id, !c.Active); Reload(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Não foi possível alterar o cliente", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
}
