using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
namespace SYGMA.Desktop.Views;

internal static class ProductionUi
{
    internal static Button Button(string title,Action action,bool primary=false){var b=new Button{Content=title,Padding=new Thickness(12,7,12,7),Margin=new Thickness(0,5,7,5),Background=SalesUi.B(primary?"#21C9BA":"#19334A"),Foreground=SalesUi.B(primary?"#07111F":"#FFFFFF"),BorderBrush=SalesUi.B("#35516A")};b.Click+=(_,_)=>{try{action();}catch(Exception e){MessageBox.Show(e.Message,"Produção",MessageBoxButton.OK,MessageBoxImage.Warning);}};return b;}
    internal static int Integer(string s){if(!int.TryParse(s.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out int n)||n<0)throw new InvalidOperationException("Informe uma quantidade inteira não negativa.");return n;}
}
public sealed class ProductionEditorWindow:Window
{
    public ProductionEditorWindow(UserSession user,ProductionOrder? order,bool readOnly)
    {
        SalesUi.Setup(this,order==null?"Nova ordem de produção":$"Ordem {order.Number}",920,780);var p=SalesUi.Panel();Content=SalesUi.Scroll(p);
        var title=SalesUi.Text(order==null?"Planejamento da produção":$"{order.Number} • {order.Status} / {order.Stage}");title.FontSize=23;title.FontWeight=FontWeights.Bold;p.Children.Add(title);
        var products=ProductionRepository.Products().Where(x=>x.Active||x.Id==order?.ProductId).ToList();var product=new ComboBox{ItemsSource=products,DisplayMemberPath="Display",SelectedValuePath="Id",IsTextSearchEnabled=true,MinHeight=32,IsEnabled=!readOnly};if(order!=null)product.SelectedValue=order.ProductId;else product.SelectedIndex=-1;SalesUi.Field(p,"Lente do catálogo (base, ADD, tratamento e lado vêm do produto)",product);
        var balance=SalesUi.Text("");void Info(){balance.Text=product.SelectedItem is ProductionProduct x?$"Saldo atual: {x.Balance.ToString("N0",SalesUi.Pt)} UN • Código: {x.Barcode}":"Selecione uma lente ativa.";}product.SelectionChanged+=(_,_)=>Info();Info();p.Children.Add(balance);
        var qty=SalesUi.Box((order?.Planned??1).ToString(CultureInfo.InvariantCulture));var lot=SalesUi.Box(order?.Batch??"");var expected=SalesUi.Box(BrazilianDate.Display(order?.Expected));var notes=SalesUi.Box(order?.Notes??"");foreach(var b in new[]{qty,lot,expected,notes})b.IsReadOnly=readOnly;
        SalesUi.Field(p,"Quantidade planejada (UN)",qty);SalesUi.Field(p,"Lote de produção (obrigatório)",lot);SalesUi.Field(p,"Previsão de conclusão (DD/MM/AAAA, opcional)",expected);SalesUi.Field(p,"Observações",notes);
        p.Children.Add(SalesUi.Text("O lote identifica a ordem e a movimentação. Não há saldo por lote nem consumo automático de matéria-prima."));
        if(order!=null){p.Children.Add(SalesUi.Text($"Criada: {BrazilianDate.Display(order.Created)} • Operador: {order.Operator}"));p.Children.Add(SalesUi.Text($"Aprovadas: {order.Good} • Rejeitadas: {order.Rejected}"+(order.Stage=="FINALIZADA"?$" • Não produzidas: {order.NotProduced}":"")));if(order.MaterialNotes.Length>0)p.Children.Add(SalesUi.Text("Materiais registrados: "+order.MaterialNotes));if(order.QualityNotes.Length>0)p.Children.Add(SalesUi.Text("Parecer de qualidade: "+order.QualityNotes));
            p.Children.Add(SalesUi.Text("Histórico da ordem (UTC)"));var grid=SalesUi.Grid(190);SalesUi.Col(grid,"Data e hora","Date",155);SalesUi.Col(grid,"Operador","Operator",135);SalesUi.Col(grid,"Etapa","Stage",120);SalesUi.Col(grid,"Registro","Notes",340);grid.ItemsSource=ProductionRepository.Events(order.Id);p.Children.Add(grid);}
        var buttons=new WrapPanel();if(!readOnly)buttons.Children.Add(ProductionUi.Button("Salvar ordem",()=>{if(product.SelectedItem is not ProductionProduct x)throw new InvalidOperationException("Selecione uma lente.");ProductionRepository.Save(user,order?.Id,x.Id,ProductionUi.Integer(qty.Text),lot.Text,BrazilianDate.ToIso(expected.Text,true),notes.Text);DialogResult=true;},true));buttons.Children.Add(ProductionUi.Button("Fechar",Close));p.Children.Add(buttons);
    }
    internal static string? Note(Window? owner,string title,string prompt)
    {var w=new Window{Owner=owner};SalesUi.Setup(w,title,650,320);var p=SalesUi.Panel();w.Content=SalesUi.Scroll(p);var b=SalesUi.Box();b.AcceptsReturn=true;b.TextWrapping=TextWrapping.Wrap;b.MinHeight=75;SalesUi.Field(p,prompt,b);p.Children.Add(ProductionUi.Button("Confirmar",()=>{if(string.IsNullOrWhiteSpace(b.Text))throw new InvalidOperationException("Informe o registro.");w.DialogResult=true;},true));return w.ShowDialog()==true?b.Text.Trim():null;}
}
public sealed class ProductionQualityWindow:Window
{
    public ProductionQualityWindow(UserSession user,ProductionOrder order)
    {
        SalesUi.Setup(this,$"Qualidade • {order.Number}",670,560);var p=SalesUi.Panel();Content=SalesUi.Scroll(p);p.Children.Add(SalesUi.Text($"{order.Product}\nLote: {order.Batch} • Planejado: {order.Planned} UN"));var good=SalesUi.Box(order.Planned.ToString(CultureInfo.InvariantCulture));var rejected=SalesUi.Box("0");var notes=SalesUi.Box();notes.AcceptsReturn=true;notes.TextWrapping=TextWrapping.Wrap;notes.MinHeight=70;SalesUi.Field(p,"Lentes aprovadas",good);SalesUi.Field(p,"Lentes rejeitadas / perdas",rejected);SalesUi.Field(p,"Parecer de qualidade e justificativa de diferenças (obrigatório)",notes);var summary=SalesUi.Text("");p.Children.Add(summary);
        void Preview(){try{int g=ProductionUi.Integer(good.Text),r=ProductionUi.Integer(rejected.Text);long remaining=(long)order.Planned-g-r;summary.Text=remaining<0?"Quantidades excedem o planejado.":$"Entrada no estoque: {g} UN • Não produzidas: {remaining} UN";}catch{summary.Text="Confira as quantidades.";}}good.TextChanged+=(_,_)=>Preview();rejected.TextChanged+=(_,_)=>Preview();Preview();p.Children.Add(SalesUi.Text("A finalização é única. Somente lentes aprovadas entram no estoque; rejeitadas não geram entrada."));p.Children.Add(ProductionUi.Button("Finalizar ordem e atualizar estoque",()=>{int g=ProductionUi.Integer(good.Text),r=ProductionUi.Integer(rejected.Text);if(MessageBox.Show($"Confirmar a finalização e entrada de {g} UN no estoque?","Produção",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;ProductionRepository.Finish(user,order.Id,g,r,notes.Text);DialogResult=true;},true));p.Children.Add(ProductionUi.Button("Fechar",Close));
    }
}
