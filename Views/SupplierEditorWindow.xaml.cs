using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using System.Windows;

namespace SYGMA.Desktop.Views;
public partial class SupplierEditorWindow : Window
{
    private readonly long _id;
    public SupplierEditorWindow(Supplier supplier, bool readOnly)
    {
        InitializeComponent();
        _id = supplier.Id;
        TitleText.Text = readOnly ? "Consultar fornecedor" : _id == 0 ? "Novo fornecedor" : "Editar fornecedor #" + _id;
        PersonTypeBox.SelectedIndex = supplier.PersonType == "FISICA" ? 0 : supplier.PersonType == "JURIDICA" ? 1 : 2;
        ActiveBox.IsChecked = supplier.Active;
        NameBox.Text = supplier.Name;
        TradeNameBox.Text = supplier.TradeName;
        DocumentBox.Text = supplier.Document;
        StateRegistrationBox.Text = supplier.StateRegistration;
        EmailBox.Text = supplier.Email;
        PhoneBox.Text = supplier.Phone;
        MobilePhoneBox.Text = supplier.MobilePhone;
        ZipCodeBox.Text = supplier.ZipCode;
        StreetBox.Text = supplier.Street;
        NumberBox.Text = supplier.Number;
        ComplementBox.Text = supplier.Complement;
        DistrictBox.Text = supplier.District;
        CityBox.Text = supplier.City;
        StateBox.Text = supplier.State;
        CategoryBox.Text = supplier.Category;
        PaymentTermsBox.Text = supplier.PaymentTerms;
        NotesBox.Text = supplier.Notes;
        try {
            PurchasesGrid.ItemsSource = SupplierRepository.GetPurchases(_id);
            ProductsGrid.ItemsSource = SupplierRepository.GetProducts(_id);
        } catch (Exception ex) { MessageBox.Show(ex.Message, "Histórico de compras", MessageBoxButton.OK, MessageBoxImage.Warning); }
        if (readOnly)
        {
            SaveButton.Visibility = Visibility.Collapsed;
            PersonTypeBox.IsEnabled = false;
            ActiveBox.IsEnabled = false;
            NameBox.IsReadOnly = true;
            TradeNameBox.IsReadOnly = true;
            DocumentBox.IsReadOnly = true;
            StateRegistrationBox.IsReadOnly = true;
            EmailBox.IsReadOnly = true;
            PhoneBox.IsReadOnly = true;
            MobilePhoneBox.IsReadOnly = true;
            ZipCodeBox.IsReadOnly = true;
            StreetBox.IsReadOnly = true;
            NumberBox.IsReadOnly = true;
            ComplementBox.IsReadOnly = true;
            DistrictBox.IsReadOnly = true;
            CityBox.IsReadOnly = true;
            StateBox.IsReadOnly = true;
            CategoryBox.IsReadOnly = true;
            PaymentTermsBox.IsReadOnly = true;
            NotesBox.IsReadOnly = true;
        }
    }
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var value = new Supplier
        {
            Id = _id,
            PersonType = PersonTypeBox.SelectedIndex == 0 ? "FISICA" : PersonTypeBox.SelectedIndex == 1 ? "JURIDICA" : "",
            Active = ActiveBox.IsChecked == true,
            Name = NameBox.Text.Trim(),
            TradeName = TradeNameBox.Text.Trim(),
            Document = DocumentBox.Text.Trim(),
            StateRegistration = StateRegistrationBox.Text.Trim(),
            Email = EmailBox.Text.Trim(),
            Phone = PhoneBox.Text.Trim(),
            MobilePhone = MobilePhoneBox.Text.Trim(),
            ZipCode = ZipCodeBox.Text.Trim(),
            Street = StreetBox.Text.Trim(),
            Number = NumberBox.Text.Trim(),
            Complement = ComplementBox.Text.Trim(),
            District = DistrictBox.Text.Trim(),
            City = CityBox.Text.Trim(),
            State = StateBox.Text.Trim(),
            Category = CategoryBox.Text.Trim(),
            PaymentTerms = PaymentTermsBox.Text.Trim(),
            Notes = NotesBox.Text.Trim(),
        };
        try { SupplierRepository.Save(value); DialogResult = true; }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Não foi possível salvar", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
}
