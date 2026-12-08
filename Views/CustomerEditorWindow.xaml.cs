using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using System.Globalization;
using System.Windows;

namespace SYGMA.Desktop.Views;
public partial class CustomerEditorWindow : Window
{
    private readonly long _id;
    private readonly CultureInfo _culture = CultureInfo.GetCultureInfo("pt-BR");
    public CustomerEditorWindow(Customer customer, bool readOnly)
    {
        InitializeComponent();
        _id = customer.Id;
        TitleText.Text = readOnly ? "Consultar cliente" : _id == 0 ? "Novo cliente" : "Editar cliente #" + _id;
        PersonTypeBox.SelectedIndex = customer.PersonType == "FISICA" ? 0 : 1;
        ActiveBox.IsChecked = customer.Active;
        CreditLimitBox.Text = customer.CreditLimit.ToString("0.00", _culture);
        NameBox.Text = customer.Name;
        TradeNameBox.Text = customer.TradeName;
        DocumentBox.Text = customer.Document;
        StateRegistrationBox.Text = customer.StateRegistration;
        EmailBox.Text = customer.Email;
        PhoneBox.Text = customer.Phone;
        MobilePhoneBox.Text = customer.MobilePhone;
        ZipCodeBox.Text = customer.ZipCode;
        StreetBox.Text = customer.Street;
        NumberBox.Text = customer.Number;
        ComplementBox.Text = customer.Complement;
        DistrictBox.Text = customer.District;
        CityBox.Text = customer.City;
        StateBox.Text = customer.State;
        PriceTableBox.Text = customer.PriceTable;
        AgreementBox.Text = customer.Agreement;
        NotesBox.Text = customer.Notes;
        if (readOnly)
        {
            SaveButton.Visibility = Visibility.Collapsed;
            PersonTypeBox.IsEnabled = false;
            ActiveBox.IsEnabled = false;
            CreditLimitBox.IsReadOnly = true;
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
            PriceTableBox.IsReadOnly = true;
            AgreementBox.IsReadOnly = true;
            NotesBox.IsReadOnly = true;
        }
    }
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!double.TryParse(CreditLimitBox.Text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, _culture, out double credit))
        { MessageBox.Show("Informe um limite válido, por exemplo 1000,50.", "Cliente"); return; }
        var value = new Customer
        {
            Id = _id,
            PersonType = PersonTypeBox.SelectedIndex == 0 ? "FISICA" : "JURIDICA",
            Active = ActiveBox.IsChecked == true,
            CreditLimit = credit,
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
            PriceTable = string.IsNullOrWhiteSpace(PriceTableBox.Text) ? "PADRAO" : PriceTableBox.Text.Trim(),
            Agreement = AgreementBox.Text.Trim(),
            Notes = NotesBox.Text.Trim(),
        };
        try { CustomerRepository.Save(value); DialogResult = true; }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Não foi possível salvar", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
}
