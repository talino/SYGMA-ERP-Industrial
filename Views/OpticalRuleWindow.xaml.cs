using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using System.Windows;
namespace SYGMA.Desktop.Views;
public partial class OpticalRuleWindow : Window
{
    public long RuleId {get;private set;}
    public OpticalRuleWindow(Product? p=null){InitializeComponent();if(p!=null){BrandBox.Text=p.Manufacturer;LineBox.Text=p.Line;TreatmentBox.Text=p.Treatment;BaseBox.Text=p.Base;AdditionBox.Text=p.Addition;SideBox.Text=p.Side;HasSideBox.IsChecked=p.Side.Length>0;}}
    private void Save_Click(object sender,RoutedEventArgs e){try{RuleId=ProductRepository.CreateRule(BrandBox.Text,LineBox.Text,TreatmentBox.Text,BaseBox.Text,AdditionBox.Text,SideBox.Text,HasSideBox.IsChecked==true);DialogResult=true;}catch(Exception ex){MessageBox.Show(ex.Message,"Combinação óptica",MessageBoxButton.OK,MessageBoxImage.Warning);}}
}
