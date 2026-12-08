using Microsoft.Win32;
using SYGMA.Desktop.Services;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SYGMA.Desktop.Views;

public partial class VisualLabelEditorWindow : Window
{
    private readonly OpticalLabel _label;
    private VisualLabelTemplate _template = VisualLabelTemplate.Default();
    private bool _ready, _dragging;
    private Point _start;
    private double _startX,_startY;
    private VisualLabelElement? _dragItem;
    private BitmapSource? _rendered;
    public BitmapSource? Result { get; private set; }
    public VisualLabelTemplate? ResultTemplate { get; private set; }
    public VisualLabelEditorWindow(OpticalLabel label,VisualLabelTemplate? previous=null)
    {
        _label=label;
        if(previous is not null) _template=new(){Elements=previous.Elements.Select(x=>x.Copy()).ToList()};
        InitializeComponent();
        FontBox.ItemsSource=Fonts.SystemFontFamilies.Select(f=>f.Source).OrderBy(s=>s).ToArray();
        TokenBox.ItemsSource=new[]{"{Marca}","{Linha}","{Tratamento}","{Indice}","{Diametro}","{Medida}","{Base}","{ADD}","{Lado}","{Codigo}"};
        TokenBox.SelectedIndex=0;
        _ready=true; Reload(_template.Elements.FirstOrDefault(x=>x.Kind=="Texto"));
    }
    private VisualLabelElement? Selected => ElementsBox.SelectedItem as VisualLabelElement;
    private void Reload(VisualLabelElement? selection=null)
    {
        ElementsBox.ItemsSource=null; ElementsBox.ItemsSource=_template.Elements;
        ElementsBox.SelectedItem=selection; ShowProperties(); Render();
    }
    private void Render()
    {
        _rendered=null; UseButton.IsEnabled=false;
        try { _rendered=_template.Render(_label); DesignImage.Source=_rendered; UseButton.IsEnabled=_template.Elements.Any(e=>e.Kind=="Código de barras"); MessageText.Text="Prévia atualizada. Confira o conteúdo e leia o código de barras após imprimir."; }
        catch(Exception ex) { DesignImage.Source=null; MessageText.Text=ex.Message; }
        UpdateOutline();
    }
    private void UpdateOutline()
    {
        if(Selected is not VisualLabelElement e) { SelectionRect.Visibility=Visibility.Collapsed; return; }
        SelectionRect.Visibility=Visibility.Visible; Canvas.SetLeft(SelectionRect,e.X); Canvas.SetTop(SelectionRect,e.Y); SelectionRect.Width=e.Width; SelectionRect.Height=e.Height;
    }
    private static string F(double x)=>x.ToString("0.##",CultureInfo.CurrentCulture);
    private void ShowProperties()
    {
        var e=Selected; PropertiesPanel.IsEnabled=e is not null;
        if(e is null) { UpdateOutline(); return; }
        ValueBox.Text=e.Value; FontBox.Text=e.Font; SizeBox.Text=F(e.Size); BoldBox.IsChecked=e.Bold;
        XBox.Text=F(e.X); YBox.Text=F(e.Y); WidthBox.Text=F(e.Width); HeightBox.Text=F(e.Height);
        UpdateOutline();
    }
    private void Selection_Changed(object sender,SelectionChangedEventArgs e) { if(_ready) ShowProperties(); }
    private static double N(TextBox b)
    {
        if(double.TryParse(b.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out double n) || double.TryParse(b.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out n)) return n;
        throw new ArgumentException("Informe números válidos nas propriedades.");
    }
    private void Apply_Click(object sender,RoutedEventArgs args)
    {
        if(Selected is not VisualLabelElement current) return;
        try {
            var e=current.Copy(); e.Value=ValueBox.Text; e.Font=FontBox.Text; e.Size=N(SizeBox); e.Bold=BoldBox.IsChecked==true;
            e.X=N(XBox); e.Y=N(YBox); e.Width=N(WidthBox); e.Height=N(HeightBox);
            VisualLabelTemplate.ValidateElement(e);
            _template.Elements[_template.Elements.IndexOf(current)]=e; Reload(e);
        } catch(Exception ex) { MessageBox.Show(ex.Message,"Propriedades"); }
    }
    private void Token_Click(object sender,RoutedEventArgs e) { if(TokenBox.SelectedItem is string token) ValueBox.Text=ValueBox.Text.Insert(ValueBox.CaretIndex,token); }
    private void Add(VisualLabelElement e)
    {
        if(_template.Elements.Count>=80) { MessageBox.Show("Limite de 80 elementos."); return; }
        _template.Elements.Add(e); Reload(e);
    }
    private void Text_Click(object s,RoutedEventArgs e)=>Add(new(){Value="Novo texto",X=30,Y=30,Width=300,Height=65});
    private void Barcode_Click(object s,RoutedEventArgs e)=>Add(new(){Kind="Código de barras",Value="{Codigo}",X=25,Y=170,Width=535,Height=115,Size=26});
    private void Frame_Click(object s,RoutedEventArgs e)=>Add(new(){Kind="Moldura",Value="Moldura",Width=250,Height=70,Size=3});
    private void Rectangle_Click(object s,RoutedEventArgs e)=>Add(new(){Kind="Retângulo",Value="Forma",Width=100,Height=45});
    private void Image_Click(object s,RoutedEventArgs e)
    {
        var d=new OpenFileDialog{Filter="Imagens PNG/JPEG|*.png;*.jpg;*.jpeg"}; if(d.ShowDialog()!=true)return;
        try {
            if(new FileInfo(d.FileName).Length>8_000_000) throw new ArgumentException("Imagem de até 8 MB.");
            var b=new BitmapImage(); b.BeginInit(); b.UriSource=new Uri(d.FileName); b.DecodePixelWidth=600; b.CacheOption=BitmapCacheOption.OnLoad; b.EndInit();
            var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(b)); using var ms=new MemoryStream(); encoder.Save(ms);
            var element=new VisualLabelElement{Kind="Imagem",Value=Path.GetFileName(d.FileName),X=20,Y=20,Width=300,Height=90,ImageData=Convert.ToBase64String(ms.ToArray())};
            VisualLabelTemplate.ValidateElement(element); Add(element);
        }catch(Exception ex){MessageBox.Show(ex.Message,"Imagem");}
    }
    private void Duplicate_Click(object s,RoutedEventArgs e) { if(Selected is VisualLabelElement v) Add(v.Copy()); }
    private void Delete_Click(object s,RoutedEventArgs e) { if(Selected is VisualLabelElement v){ _template.Elements.Remove(v); Reload(); } }
    private void Back_Click(object s,RoutedEventArgs e) { if(Selected is VisualLabelElement v){ _template.Elements.Remove(v); _template.Elements.Insert(0,v); Reload(v); } }
    private void Front_Click(object s,RoutedEventArgs e) { if(Selected is VisualLabelElement v){ _template.Elements.Remove(v); _template.Elements.Add(v); Reload(v); } }
    private void Reset_Click(object s,RoutedEventArgs e) { if(MessageBox.Show("Restaurar o modelo inicial? Alterações não salvas serão perdidas.","Editor",MessageBoxButton.YesNo)==MessageBoxResult.Yes){_template=VisualLabelTemplate.Default(); Reload();} }
    private void Save_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Labels",SYGMA.Desktop.Data.SecurityService.Export)) Save_Click_Core(sender,e); }
    private void Save_Click_Core(object s,RoutedEventArgs e)
    {
        System.IO.Directory.CreateDirectory(BackupService.ModelsFolder);
        var d=new SaveFileDialog{InitialDirectory=BackupService.ModelsFolder,Filter="Modelo SYGMA (*.json)|*.json",DefaultExt=".json",FileName="modelo-etiqueta.json",AddExtension=true};
        if(d.ShowDialog()!=true)return;
        try{_template.Save(d.FileName); MessageText.Text="Modelo salvo. Abra o JSON para reutilizá-lo com outro produto.";}catch(Exception ex){MessageBox.Show(ex.Message,"Modelo");}
    }
    private void Open_Click(object s,RoutedEventArgs e)
    {
        System.IO.Directory.CreateDirectory(BackupService.ModelsFolder);
        var d=new OpenFileDialog{InitialDirectory=BackupService.ModelsFolder,Filter="Modelo SYGMA (*.json)|*.json"}; if(d.ShowDialog()!=true)return;
        try{var t=VisualLabelTemplate.Load(d.FileName); if(MessageBox.Show("Substituir o modelo atual?", "Editor",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return; _template=t; Reload();}catch(Exception ex){MessageBox.Show(ex.Message,"Modelo");}
    }
    private void Canvas_Down(object sender,MouseButtonEventArgs e)
    {
        var p=e.GetPosition(DesignCanvas);
        var v=_template.Elements.AsEnumerable().Reverse().FirstOrDefault(x=>x.Kind!="Moldura" && new Rect(x.X,x.Y,x.Width,x.Height).Contains(p)) ?? _template.Elements.AsEnumerable().Reverse().FirstOrDefault(x=>x.Kind=="Moldura" && new Rect(x.X,x.Y,x.Width,x.Height).Contains(p));
        if(v is null)return; ElementsBox.SelectedItem=v; _start=p; _startX=v.X; _startY=v.Y; _dragItem=v; _dragging=DesignCanvas.CaptureMouse();
    }
    private void Canvas_Move(object sender,MouseEventArgs e)
    {
        if(!_dragging || _dragItem is not VisualLabelElement v || e.LeftButton!=MouseButtonState.Pressed)return;
        var p=e.GetPosition(DesignCanvas); double x=Math.Clamp(Math.Round(_startX+p.X-_start.X),0,1216-v.Width); double y=Math.Clamp(Math.Round(_startY+p.Y-_start.Y),0,308-v.Height);
        var test=v.Copy(); test.X=x; test.Y=y;
        try{VisualLabelTemplate.ValidateElement(test);}catch(ArgumentException){return;}
        v.X=x; v.Y=y; XBox.Text=F(x); YBox.Text=F(y); UpdateOutline();
    }
    private void FinishDrag(){ if(!_dragging)return; _dragging=false; _dragItem=null; if(DesignCanvas.IsMouseCaptured)DesignCanvas.ReleaseMouseCapture(); Render(); }
    private void Canvas_Up(object sender,MouseButtonEventArgs e)=>FinishDrag();
    private void Canvas_LostCapture(object sender,MouseEventArgs e)=>FinishDrag();
    private void Use_Click(object sender,RoutedEventArgs e)
    {
        if(_rendered is null)return;
        try{
            var bars=_template.Elements.Where(x=>x.Kind=="Código de barras").ToArray();
            if(bars.Length!=1 || VisualLabelTemplate.Resolve(bars[0].Value,_label)!=_label.Barcode) throw new ArgumentException("Mantenha um código de barras correspondente ao produto selecionado ({Codigo}).");
            var b=bars[0]; var r=new Rect(b.X,b.Y,b.Width,b.Height);
            foreach(var other in _template.Elements.Where(x=>x!=b && x.Kind!="Moldura")) if(r.IntersectsWith(new Rect(other.X,other.Y,other.Width,other.Height))) throw new ArgumentException("O código de barras não pode sobrepor outros elementos.");
            Result=_rendered; ResultTemplate=_template; DialogResult=true;
        }catch(Exception ex){MessageBox.Show(ex.Message,"Validação da etiqueta");}
    }
}
