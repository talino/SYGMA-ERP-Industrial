using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
namespace SYGMA.Desktop.Views;
public partial class StockOperationWindow : Window
{
    private static readonly CultureInfo Br=CultureInfo.GetCultureInfo("pt-BR");
    private readonly UserSession _user; private readonly StockRecord? _product; private readonly StockEvent? _event; private readonly string _operation;
    public StockOperationWindow(UserSession user,StockRecord product,string operation)
    {
        _user=user;_product=product;_operation=operation;InitializeComponent();
        TitleText.Text=operation switch{"ENTRADA"=>"Entrada de estoque","SAIDA"=>"Saída de estoque","AJUSTE"=>"Ajuste de saldo",_=>"Inventário físico"};
        ProductText.Text=$"{product.Product}\n{product.Barcode}";BalanceText.Text=$"Saldo atual: {product.Balance:N3} {product.Unit}";
        QuantityLabel.Text=operation is "AJUSTE" or "INVENTARIO"?"Novo saldo total contado":"Quantidade a movimentar";
        QuantityBox.Focus();UpdatePreview();
    }
    public StockOperationWindow(UserSession user,StockEvent movement)
    {
        _user=user;_event=movement;_operation="ESTORNO";InitializeComponent();TitleText.Text=$"Estornar movimentação #{movement.Id}";ProductText.Text=movement.Product;BalanceText.Text=$"Saldo registrado: {movement.After:N3} → {movement.Before:N3}";
        QuantityPanel.Visibility=Visibility.Collapsed;PreviewText.Text="Somente a última movimentação manual não estornada pode ser revertida. O histórico será preservado.";NotesBox.Focus();
    }
    private bool Parse(out decimal quantity)=>decimal.TryParse(QuantityBox.Text.Trim(),NumberStyles.AllowDecimalPoint,Br,out quantity);
    private void Quantity_Changed(object sender,TextChangedEventArgs e){if(PreviewText!=null&&QuantityBox!=null)UpdatePreview();}
    private void UpdatePreview(){if(_product==null)return;if(!Parse(out decimal q)||q<0||q>999999999m){PreviewText.Text="Informe uma quantidade válida (vírgula decimal).";return;}decimal next=_operation switch{"ENTRADA"=>_product.Balance+q,"SAIDA"=>_product.Balance-q,_=>q};PreviewText.Text=next<0?"Saldo insuficiente.":$"Saldo previsto: {next:N3} {_product.Unit}"+(_product.Maximum>0&&next>_product.Maximum?" • acima do máximo (alerta)":"");}
    private void Save_Click(object sender,RoutedEventArgs e)
    {
        try{if(string.IsNullOrWhiteSpace(NotesBox.Text))throw new InvalidOperationException("Informe uma justificativa.");
            if(_event!=null)StockRepository.Reverse(_user,_event.Id,NotesBox.Text);
            else if(_product!=null){if(!Parse(out decimal q))throw new InvalidOperationException("Informe quantidade válida, usando vírgula para decimais.");StockRepository.Move(_user,_product.Id,_product.Balance,_operation,q,BatchBox.Text,NotesBox.Text);}
            DialogResult=true;
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"Movimentação não realizada",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
}
