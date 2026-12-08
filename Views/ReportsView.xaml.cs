using Microsoft.Win32;
using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using System.Data;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace SYGMA.Desktop.Views;
public partial class ReportsView : UserControl
{
    private static readonly CultureInfo Pt=CultureInfo.GetCultureInfo("pt-BR");
    private readonly UserSession _user;
    private ReportResult? _report;
    private bool _ready;
    private string _period="";
    public ReportsView(UserSession user){_user=user;InitializeComponent();SectionBox.ItemsSource=AnalyticsRepository.Sections;SectionBox.SelectedIndex=0;SetDates(false);_ready=true;Reload();}
    private static Brush B(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex)!;
    private static string Brl(decimal n)=>n.ToString("C2",Pt);
    private void SetDates(bool year){var today=DateTime.Today;var start=new DateTime(today.Year,today.Month,1);FromBox.Text=(year?start.AddMonths(-11):start).ToString(BrazilianDate.Format,Pt);ToBox.Text=today.ToString(BrazilianDate.Format,Pt);}
    private void Apply_Click(object s,RoutedEventArgs e)=>Reload();
    private void Month_Click(object s,RoutedEventArgs e){SetDates(false);Reload();}
    private void Year_Click(object s,RoutedEventArgs e){SetDates(true);Reload();}
    private void Section_Changed(object s,SelectionChangedEventArgs e){if(_ready)Reload();}
    private void Reload(){
        _report=null;MetricPanel.Children.Clear();ReportGrid.ItemsSource=null;ReportGrid.Columns.Clear();ChartPanel.Children.Clear();ChartTab.Visibility=Visibility.Collapsed;ReportTabs.SelectedItem=DataTab;NoteText.Text="";StatusText.Text="";
        try{
            var from=DateTime.ParseExact(BrazilianDate.ToIso(FromBox.Text),"yyyy-MM-dd",CultureInfo.InvariantCulture);var to=DateTime.ParseExact(BrazilianDate.ToIso(ToBox.Text),"yyyy-MM-dd",CultureInfo.InvariantCulture);
            var report=AnalyticsRepository.Load(_user,(string)SectionBox.SelectedItem,from,to);_period=$"{from:dd/MM/yyyy} a {to:dd/MM/yyyy}";
            foreach(var m in report.Metrics){var card=new Border{Style=(Style)FindResource("CardStyle"),Padding=new Thickness(12)};var panel=new StackPanel();panel.Children.Add(new TextBlock{Text=m.Title,Foreground=B("#8FA5BC"),TextWrapping=TextWrapping.Wrap});panel.Children.Add(new TextBlock{Text=m.Value,FontSize=20,FontWeight=FontWeights.Bold,Foreground=B("#21C9BA"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,0)});card.Child=panel;MetricPanel.Children.Add(card);}
            for(int i=0;i<report.Columns.Length;i++){var column=report.Columns[i];var binding=new Binding("C"+i){ConverterCulture=Pt,Mode=BindingMode.OneWay,TargetNullValue="—"};switch(column.Format){case "date":binding.Converter=new BrazilianDateConverter();break;case "money":binding.StringFormat="C2";break;case "number":binding.StringFormat="N3";break;case "count":binding.StringFormat="N0";break;case "percent":binding.StringFormat="N2";break;}ReportGrid.Columns.Add(new DataGridTextColumn{Header=column.Title,Binding=binding,SortMemberPath="C"+i,Width=new DataGridLength(1,DataGridLengthUnitType.Star),MinWidth=95});}
            ReportGrid.ItemsSource=report.Table.DefaultView;NoteText.Text=report.Note;StatusText.Text=$"{report.Table.Rows.Count} registros • "+(report.Title=="Estoque atual"?"Posição atual":"Período: "+_period)+" • Dados locais";if(report.Table.Rows.Count==0)StatusText.Text+=" • Nenhum registro para os critérios.";
            if(report.Series.Count>0){ChartTab.Visibility=Visibility.Visible;DrawChart(report.Series);ReportTabs.SelectedItem=ChartTab;}
            _report=report;
        }catch(Exception ex){StatusText.Text="Não foi possível carregar o relatório.";MessageBox.Show(ex.Message,"SYGMA Analytics",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    private void DrawChart(List<ReportSeries> series){
        ChartPanel.Children.Add(new TextBlock{Text="Vendas confirmadas × compras recebidas por mês",FontSize=18,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,5)});
        ChartPanel.Children.Add(new TextBlock{Text="Verde: vendas  |  Azul: compras  •  Escala comum em reais",Foreground=B("#8FA5BC"),Margin=new Thickness(0,0,0,12)});
        decimal max=Math.Max(0,series.Max(s=>Math.Max(s.Sales,s.Purchases)));foreach(var s in series){var panel=new StackPanel{Margin=new Thickness(0,0,0,10)};panel.Children.Add(new TextBlock{Text=s.Month,FontWeight=FontWeights.SemiBold});panel.Children.Add(Bar("Vendas",s.Sales,max,"#21C9BA"));panel.Children.Add(Bar("Compras",s.Purchases,max,"#5487B5"));ChartPanel.Children.Add(panel);}
    }
    private static Grid Bar(string label,decimal value,decimal max,string color){var row=new Grid{Margin=new Thickness(0,3,0,0)};row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(75)});row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(145)});row.Children.Add(new TextBlock{Text=label,Foreground=B("#8FA5BC")});var bar=new Grid{Height=12,VerticalAlignment=VerticalAlignment.Center,Background=B("#20344C")};double ratio=max>0?Math.Clamp((double)(value/max),0,1):0;bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(ratio,GridUnitType.Star)});bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1-ratio,GridUnitType.Star)});bar.Children.Add(new Border{Background=B(color),CornerRadius=new CornerRadius(2)});Grid.SetColumn(bar,1);row.Children.Add(bar);var text=new TextBlock{Text=Brl(value),Margin=new Thickness(10,0,0,0),TextAlignment=TextAlignment.Right};Grid.SetColumn(text,2);row.Children.Add(text);return row;}
    private static string Cell(string value,bool text=true){if(text&&value.TrimStart().Length>0&&"=+-@\t\r\n".Contains(value.TrimStart()[0]))value="'"+value;return "\""+value.Replace("\"","\"\"")+"\"";}
    private static string CsvValue(object value,ReportColumn col){if(value==DBNull.Value)return "";if(value is decimal d)return d.ToString(col.Format=="count"?"F0":col.Format=="number"?"F3":"F2",Pt);string s=Convert.ToString(value,Pt)??"";return Cell(col.Format=="date"?BrazilianDate.Display(s):s);}
    private void Csv_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Reports",SYGMA.Desktop.Data.SecurityService.Export)) Csv_Click_Core(sender,e); }
    private void Csv_Click_Core(object s,RoutedEventArgs e){try{if(_report==null)throw new InvalidOperationException("Carregue um relatório válido antes de exportar.");var report=_report;var dlg=new SaveFileDialog{Filter="CSV (*.csv)|*.csv",FileName="SYGMA_relatorio_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".csv"};if(dlg.ShowDialog()!=true)return;var lines=new List<string>{string.Join(";",report.Columns.Select(c=>Cell(c.Title)))};foreach(DataRowView row in report.Table.DefaultView)lines.Add(string.Join(";",report.Columns.Select((c,i)=>CsvValue(row[i],c))));File.WriteAllLines(dlg.FileName,lines,new UTF8Encoding(true));MessageBox.Show("Relatório exportado: "+dlg.FileName,"SYGMA Analytics");}catch(Exception ex){MessageBox.Show(ex.Message,"SYGMA Analytics",MessageBoxButton.OK,MessageBoxImage.Warning);}}
}
