using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
namespace SYGMA.Desktop.Views;
internal static class PurchaseUi
{
 internal static readonly CultureInfo Pt=CultureInfo.GetCultureInfo("pt-BR");
 internal static Brush B(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex)!;
 internal static void Setup(Window w,string title,double width,double height){w.Title=title;w.Width=width;w.Height=height;w.MinWidth=500;w.MinHeight=300;w.MaxHeight=SystemParameters.WorkArea.Height;w.MaxWidth=SystemParameters.WorkArea.Width;w.Background=B("#07111F");w.Foreground=Brushes.White;w.WindowStartupLocation=WindowStartupLocation.CenterOwner;w.Language=System.Windows.Markup.XmlLanguage.GetLanguage("pt-BR");}
 internal static StackPanel Panel()=>new(){Margin=new Thickness(18)};
 internal static TextBlock Text(string s)=>new(){Text=s,Foreground=B("#DCE7F2"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,4)};
 internal static TextBox Box(string s="")=>new(){Text=s,Background=B("#13263A"),Foreground=Brushes.White,CaretBrush=Brushes.White,BorderBrush=B("#35516A"),Padding=new Thickness(8),MinHeight=32,Margin=new Thickness(0,0,0,5)};
 internal static Button Button(string title,Action action,bool primary=false){var b=new Button{Content=title,Padding=new Thickness(12,7,12,7),Margin=new Thickness(0,5,7,5),Background=B(primary?"#21C9BA":"#19334A"),Foreground=B(primary?"#07111F":"#FFFFFF"),BorderBrush=B("#35516A")};b.Click+=(_,_)=>{try{action();}catch(Exception e){MessageBox.Show(e.Message,"Compras",MessageBoxButton.OK,MessageBoxImage.Warning);}};return b;}
 internal static DataGrid Grid(double height)=>new(){Height=height,AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,CanUserDeleteRows=false,HeadersVisibility=DataGridHeadersVisibility.Column,Margin=new Thickness(0,5,0,5)};
 internal static void Col(DataGrid g,string header,string prop,double width,string? format=null){var binding=new Binding(prop);if(prop is "Date" or "Expected" or "Created" or "Due" or "OrderDate")binding.Converter=new BrazilianDateConverter();if(format!=null)binding.StringFormat=format;g.Columns.Add(new DataGridTextColumn{Header=header,Binding=binding,Width=new DataGridLength(width)});}
 internal static void Field(Panel p,string name,UIElement input){p.Children.Add(Text(name));p.Children.Add(input);}
 internal static decimal Num(string text){if(!decimal.TryParse(text,NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,Pt,out var value))throw new InvalidOperationException("Informe um número válido (use vírgula para decimais, sem separador de milhares).");return value;}
 internal static string? Reason(Window? owner,string title){var w=new Window{Owner=owner};Setup(w,title,540,260);var p=Panel();w.Content=p;var b=Box();Field(p,"Motivo obrigatório",b);p.Children.Add(Button("Confirmar",()=>{if(string.IsNullOrWhiteSpace(b.Text))throw new InvalidOperationException("Informe o motivo.");w.DialogResult=true;},true));return w.ShowDialog()==true?b.Text.Trim():null;}
 internal static ScrollViewer Scroll(Panel p)=>new(){Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
}
public sealed class PurchaseEditorWindow:Window
{
 private readonly List<PurchaseLine> _lines=new(); private readonly DataGrid _grid; private readonly TextBlock _total; private readonly ComboBox _supplier,_product; private readonly TextBox _qty,_cost,_expected,_notes; private readonly UserSession _user; private readonly PurchaseOrder? _order;
 public PurchaseEditorWindow(UserSession user,PurchaseOrder? order,bool readOnly)
 {
  _user=user;_order=order;PurchaseUi.Setup(this,order==null?"Novo pedido de compra":$"Pedido {order.Number}",930,760);var p=PurchaseUi.Panel();Content=PurchaseUi.Scroll(p);
  var heading=PurchaseUi.Text(order==null?"Novo pedido de compra":$"{order.Number} • {order.Status}");heading.FontSize=23;heading.FontWeight=FontWeights.Bold;p.Children.Add(heading);
  var suppliers=PurchaseRepository.Suppliers();if(order!=null&&!suppliers.Any(x=>x.Id==order.SupplierId))suppliers.Add(new(order.SupplierId,order.Supplier+" (inativo)"));_supplier=new ComboBox{ItemsSource=suppliers,DisplayMemberPath="Name",SelectedValuePath="Id",IsEnabled=!readOnly,MinHeight=32};if(order!=null)_supplier.SelectedValue=order.SupplierId;else _supplier.SelectedIndex=0;PurchaseUi.Field(p,"Fornecedor",_supplier);
  _expected=PurchaseUi.Box(BrazilianDate.Display(order?.Expected));_expected.IsReadOnly=readOnly;PurchaseUi.Field(p,"Previsão de entrega (DD/MM/AAAA, opcional)",_expected);_notes=PurchaseUi.Box(order?.Notes??"");_notes.IsReadOnly=readOnly;PurchaseUi.Field(p,"Observações",_notes);
  if(order!=null)_lines.AddRange(PurchaseRepository.Lines(order.Id));
  _product=new ComboBox{ItemsSource=PurchaseRepository.Products(),DisplayMemberPath="Display",IsTextSearchEnabled=true,MinHeight=32};_qty=PurchaseUi.Box("1");_cost=PurchaseUi.Box("0,00");
  if(!readOnly){PurchaseUi.Field(p,"Produto (digite o início do código para localizar)",_product);var form=new WrapPanel();var a=new StackPanel{Width=160,Margin=new Thickness(0,0,10,0)};PurchaseUi.Field(a,"Quantidade",_qty);var b=new StackPanel{Width=160,Margin=new Thickness(0,0,10,0)};PurchaseUi.Field(b,"Custo unitário líquido (R$)",_cost);form.Children.Add(a);form.Children.Add(b);form.Children.Add(PurchaseUi.Button("Adicionar item",Add,true));p.Children.Add(form);}
  _grid=PurchaseUi.Grid(205);PurchaseUi.Col(_grid,"Produto","Product",340);PurchaseUi.Col(_grid,"Qtd.","Quantity",85,"N3");PurchaseUi.Col(_grid,"Recebido","Received",90,"N3");PurchaseUi.Col(_grid,"Custo un.","Cost",100,"C2");PurchaseUi.Col(_grid,"Subtotal","Total",110,"C2");p.Children.Add(_grid);_total=PurchaseUi.Text("");p.Children.Add(_total);var buttons=new WrapPanel();if(!readOnly){buttons.Children.Add(PurchaseUi.Button("Remover item",()=>{if(_grid.SelectedItem is PurchaseLine l){_lines.Remove(l);Refresh();}}));buttons.Children.Add(PurchaseUi.Button("Salvar pedido",Save,true));}buttons.Children.Add(PurchaseUi.Button("Fechar",Close));p.Children.Add(buttons);Refresh();
 }
 private void Refresh(){_grid.ItemsSource=null;_grid.ItemsSource=_lines;_total.Text=$"{_lines.Count} itens • Total: {_lines.Sum(x=>x.Total).ToString("C2",PurchaseUi.Pt)}";}
 private void Add(){if(_product.SelectedItem is not PurchaseChoice p)throw new InvalidOperationException("Selecione um produto.");decimal q=PurchaseUi.Num(_qty.Text),c=PurchaseUi.Num(_cost.Text);if(q<=0||q>999999999m||decimal.Round(q,3)!=q||(p.Unit.Equals("UN",StringComparison.OrdinalIgnoreCase)&&decimal.Truncate(q)!=q)||c<0||c>999999999m||decimal.Round(c,2)!=c)throw new InvalidOperationException("Quantidade ou custo inválido.");if(_lines.Any(x=>x.ProductId==p.Id))throw new InvalidOperationException("Produto já incluído. Remova o item para alterar quantidade ou custo.");_lines.Add(new(0,p.Id,p.Name,p.Unit,q,0,c));Refresh();}
 private void Save(){if(_supplier.SelectedItem is not PurchaseChoice s)throw new InvalidOperationException("Selecione um fornecedor.");PurchaseRepository.Save(_user,_order?.Id,s.Id,BrazilianDate.ToIso(_expected.Text,true),_notes.Text.Trim(),_lines.Select(x=>new PurchaseDraft(x.ProductId,x.Quantity,x.Cost)).ToList());DialogResult=true;}
}
public sealed class PurchaseReceiveWindow:Window
{
 private readonly List<(PurchaseLine Line,TextBox Qty,TextBox Lot)> _rows=new();
 public PurchaseReceiveWindow(UserSession user,PurchaseOrder order)
 {
  PurchaseUi.Setup(this,$"Receber {order.Number}",900,740);var p=PurchaseUi.Panel();Content=PurchaseUi.Scroll(p);p.Children.Add(PurchaseUi.Text($"Fornecedor: {order.Supplier} • Informe as quantidades efetivamente recebidas. Zero ignora o item."));var invoice=PurchaseUi.Box();var series=PurchaseUi.Box();var date=PurchaseUi.Box(BrazilianDate.Today());PurchaseUi.Field(p,"Número da nota fiscal",invoice);PurchaseUi.Field(p,"Série (opcional)",series);PurchaseUi.Field(p,"Data do recebimento (DD/MM/AAAA)",date);
  foreach(var l in PurchaseRepository.Lines(order.Id).Where(x=>x.Pending>0)){var card=new StackPanel{Margin=new Thickness(0,5,0,5)};card.Children.Add(PurchaseUi.Text($"{l.Product} • Pendente: {l.Pending.ToString("N3",PurchaseUi.Pt)} {l.Unit}"));var wrap=new WrapPanel();var q=PurchaseUi.Box("0");var lot=PurchaseUi.Box();var a=new StackPanel{Width=150,Margin=new Thickness(0,0,10,0)};PurchaseUi.Field(a,"Receber agora",q);var b=new StackPanel{Width=240};PurchaseUi.Field(b,"Lote (opcional)",lot);wrap.Children.Add(a);wrap.Children.Add(b);card.Children.Add(wrap);p.Children.Add(card);_rows.Add((l,q,lot));}
  p.Children.Add(PurchaseUi.Button("Preencher todos os saldos pendentes",()=>{foreach(var r in _rows)r.Qty.Text=r.Line.Pending.ToString("0.###",PurchaseUi.Pt);}));p.Children.Add(PurchaseUi.Button("Confirmar recebimento e atualizar estoque",()=>{var all=_rows.Select(x=>new ReceiptDraft(x.Line.Id,PurchaseUi.Num(x.Qty.Text),x.Lot.Text)).ToList();if(all.Any(x=>x.Quantity<0))throw new InvalidOperationException("Quantidade negativa não permitida.");if(MessageBox.Show("Confirmar entrada das quantidades informadas no estoque?","Recebimento",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;PurchaseRepository.Receive(user,order.Id,invoice.Text,series.Text,BrazilianDate.ToIso(date.Text),all.Where(x=>x.Quantity>0).ToList());DialogResult=true;},true));p.Children.Add(PurchaseUi.Button("Fechar",Close));
 }
}
public sealed class PurchaseReceiptsWindow:Window
{
 public PurchaseReceiptsWindow(UserSession user,PurchaseOrder order){PurchaseUi.Setup(this,$"Recebimentos — {order.Number}",920,500);var p=PurchaseUi.Panel();Content=PurchaseUi.Scroll(p);p.Children.Add(PurchaseUi.Text("Estorno permitido apenas para recebimentos desta etapa, sem movimentações posteriores dos produtos. A nota cancelada permanece no histórico."));var g=PurchaseUi.Grid(260);PurchaseUi.Col(g,"ID","Id",55);PurchaseUi.Col(g,"NF","Invoice",110);PurchaseUi.Col(g,"Série","Series",70);PurchaseUi.Col(g,"Data","Date",145);PurchaseUi.Col(g,"Situação","Status",110);PurchaseUi.Col(g,"Qtd.","Quantity",95,"N3");PurchaseUi.Col(g,"Total","Total",110,"C2");p.Children.Add(g);void Reload()=>g.ItemsSource=PurchaseRepository.Receipts(order.Id);Reload();p.Children.Add(PurchaseUi.Button("Estornar recebimento selecionado (ADMIN)",()=>{if(g.SelectedItem is not PurchaseReceipt r)throw new InvalidOperationException("Selecione um recebimento.");var reason=PurchaseUi.Reason(this,$"Estornar NF {r.Invoice}");if(reason==null)return;PurchaseRepository.Reverse(user,order.Id,r.Id,reason);Reload();}));p.Children.Add(PurchaseUi.Button("Fechar",Close));}
}
