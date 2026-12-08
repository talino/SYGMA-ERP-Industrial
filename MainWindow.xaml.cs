using SYGMA.Desktop.Models;
using SYGMA.Desktop.Data;
using System.Windows.Input;
using System.Windows.Threading;
using SYGMA.Desktop.Views;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SYGMA.Desktop;

public partial class MainWindow : Window
{
    private readonly UserSession _userSession;
    private LabelsView? _labelsView;
    private readonly DispatcherTimer _idleTimer=new(){Interval=TimeSpan.FromSeconds(15)};
    private DateTime _lastActivity=DateTime.UtcNow;
    private string _exitReason="Janela encerrada";
    private void TrackInput(object sender,PreProcessInputEventArgs e) { if(e.StagingItem.Input is MouseEventArgs or KeyEventArgs or TouchEventArgs) _lastActivity=DateTime.UtcNow; }
    private void ChangePassword_Click(object s,RoutedEventArgs e)=>new PasswordChangeWindow(this).ShowDialog();
    private void Logout_Click(object s,RoutedEventArgs e){if(MessageBox.Show("Encerrar sessão? Operações não salvas serão descartadas.","SYGMA",MessageBoxButton.YesNo)==MessageBoxResult.Yes){_exitReason="Saída solicitada";Application.Current.Shutdown();}}
    protected override void OnClosed(EventArgs e){_idleTimer.Stop();InputManager.Current.PreProcessInput-=TrackInput;try{SecurityService.End(_exitReason);}catch(Exception ex){MessageBox.Show("Não foi possível registrar a saída: "+ex.Message);}base.OnClosed(e);}


    public MainWindow(UserSession userSession)
    {
        InitializeComponent();
        Title=DeploymentMode.Title;
        _userSession = userSession;

        UserNameText.Text = _userSession.Name;
        UserRoleText.Text = _userSession.Role;
        UserInitialText.Text = string.IsNullOrWhiteSpace(_userSession.Name)
            ? "U"
            : _userSession.Name[..1].ToUpperInvariant();

        foreach(var b in MenuPanel.Children.OfType<Button>()) if(b.Tag is string tag) b.Visibility=SecurityService.Allowed(tag)?Visibility.Visible:Visibility.Collapsed;
        if(SecurityService.Allowed("Dashboard")) ShowDashboard(); else {PageTitleText.Text="Bem-vindo";PageSubtitleText.Text="Selecione um módulo autorizado";}
        InputManager.Current.PreProcessInput+=TrackInput;
        _idleTimer.Tick+=(_,_)=>{if(DateTime.UtcNow-_lastActivity>=TimeSpan.FromMinutes(15)){_exitReason="Inatividade de 15 minutos";Application.Current.Shutdown();}};_idleTimer.Start();
    }

    private void MenuButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button)
        {
            return;
        }

        if(button.Tag is not string tag || !SecurityService.Permit(tag,SecurityService.Read))return;
        SetActiveMenu(tag);
        switch (tag)
        {
            case "Dashboard":
                ShowDashboard();
                break;

            case "Products":
                PageTitleText.Text = "Produtos e Lentes";
                PageSubtitleText.Text = "Catálogo mestre e regras comerciais";
                var products = new ProductsView();
                products.LabelRequested += ShowProductLabel;
                MainContent.Content = products;
                break;

            case "Stock":
            case "StockHistory":
                bool history = button.Tag?.ToString() == "StockHistory";
                PageTitleText.Text = history ? "Movimentações" : "Entrada e Saída";
                PageSubtitleText.Text = "Controle de estoque e rastreabilidade";
                MainContent.Content = new StockView(_userSession, history);
                break;

            case "Customers":
                PageTitleText.Text = "Clientes";
                PageSubtitleText.Text = "Cadastro e gestão comercial";
                MainContent.Content = new CustomersView();
                break;

            case "Suppliers":
                PageTitleText.Text = "Fornecedores";
                PageSubtitleText.Text = "Cadastro e gestão de compras";
                MainContent.Content = new SuppliersView();
                break;

            case "Purchases":
                PageTitleText.Text = "Compras";
                PageSubtitleText.Text = "Pedidos e recebimentos de mercadorias";
                MainContent.Content = new PurchasesView(_userSession);
                break;

            case "Sales":
                PageTitleText.Text = "Vendas";
                PageSubtitleText.Text = "Pedidos de venda e controle comercial";
                MainContent.Content = new SalesView(_userSession);
                break;

            case "Finance":
                PageTitleText.Text = "Financeiro";
                PageSubtitleText.Text = "Contas a pagar, a receber e fluxo realizado";
                MainContent.Content = new FinanceView(_userSession);
                break;

            case "Reports":
                PageTitleText.Text = "Relatórios";
                PageSubtitleText.Text = "SYGMA Analytics • Inteligência de negócios";
                MainContent.Content = new ReportsView(_userSession);
                break;

            case "Production":
                PageTitleText.Text = "Produção";
                PageSubtitleText.Text = "Ordens, qualidade e rastreabilidade industrial";
                var production = new ProductionView(_userSession);
                production.LabelRequested += ShowProductLabel;
                MainContent.Content = production;
                break;

            case "Labels":
                PageTitleText.Text = "Etiquetas";
                PageSubtitleText.Text = "Criação e pré-visualização de etiquetas ópticas";
                MainContent.Content = _labelsView ??= new LabelsView(_userSession);
                _labelsView.ReloadCatalog();
                break;

            case "Settings":
                PageTitleText.Text="Configurações";
                PageSubtitleText.Text="Segurança e administração";
                MainContent.Content=new SecurityView();
                break;
            default:
                MessageBox.Show(
                    "Este módulo será liberado nas próximas etapas do SYGMA.",
                    "Módulo em desenvolvimento",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                break;
        }
    }

    private void ShowProductLabel(string barcode)
    {
        if(!SecurityService.Permit("Labels",SecurityService.Read))return;
        SetActiveMenu("Labels");
        PageTitleText.Text = "Etiquetas";
        PageSubtitleText.Text = "Criação e pré-visualização de etiquetas ópticas";
        MainContent.Content = _labelsView ??= new LabelsView(_userSession);
        _labelsView.SelectCatalogProduct(barcode);
    }

    // Keep the selected navigation item visible after hover and cross-module navigation.
    private void SetActiveMenu(string tag)
    {
        foreach (var b in MenuPanel.Children.OfType<Button>())
        {
            bool active = b.Tag is string item && item == tag;
            b.Background = active ? new SolidColorBrush(Color.FromRgb(27, 76, 80)) : Brushes.Transparent;
            b.Foreground = active ? new SolidColorBrush(Color.FromRgb(104, 231, 217)) : new SolidColorBrush(Color.FromRgb(169, 187, 206));
            b.BorderBrush = active ? new SolidColorBrush(Color.FromRgb(33, 201, 186)) : Brushes.Transparent;
            b.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }

    private void ShowDashboard()
    {
        SetActiveMenu("Dashboard");
        PageTitleText.Text = "Dashboard";
        PageSubtitleText.Text = "Visão geral da operação";
        MainContent.Content = new DashboardView();
    }
}
