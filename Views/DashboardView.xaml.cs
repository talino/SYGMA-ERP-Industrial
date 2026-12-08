using SYGMA.Desktop.Data;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace SYGMA.Desktop.Views;

public partial class DashboardView : UserControl
{
    public DashboardView()
    {
        InitializeComponent();
        LoadData();
    }

    public void LoadData()
    {
        var summary = DatabaseService.GetDashboardSummary();
        RegisteredProductsText.Text = summary.RegisteredProducts.ToString(CultureInfo.CurrentCulture);
        ItemsInStockText.Text = summary.ItemsInStock.ToString("0.##", CultureInfo.CurrentCulture);
        LowStockText.Text = summary.LowStockProducts.ToString(CultureInfo.CurrentCulture);
        OpenOrdersText.Text = summary.OpenProductionOrders.ToString(CultureInfo.CurrentCulture);

        var movements = DatabaseService.GetRecentStockMovements();
        RecentMovementsGrid.ItemsSource = movements;
        RecentMovementsGrid.Visibility = movements.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        NoMovementsText.Visibility = movements.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
