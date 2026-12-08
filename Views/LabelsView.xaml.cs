using Microsoft.Win32;
using SYGMA.Desktop.Data;
using SYGMA.Desktop.Models;
using SYGMA.Desktop.Services;
using System.IO;
using System.Diagnostics;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace SYGMA.Desktop.Views;

public partial class LabelsView : UserControl
{
    private IReadOnlyList<LabelProduct> _products = [];
    private bool _ready, _updating;
    private BitmapSource? _bitmap;
    private Gm670Package? _generatedPackage;
    private Gm670Model? _original;
    private VisualLabelTemplate? _visualTemplate;
    private IReadOnlyList<Gm670Model> _models = [];
    private readonly ObservableCollection<QueueItem> _queue = new();
    public sealed record QueueItem(Gm670Package Package, string Display);
    private readonly string _userName;
    private int _historyPage;
    private const int HistoryPageSize=50;
    public LabelsView(UserSession userSession)
    {
        _userName = userSession.Name;
        InitializeComponent();
        try { _products = LabelCatalog.Load(); }
        catch(Exception ex) { MessageBox.Show($"Não foi possível carregar o catálogo: {ex.Message}", "Etiquetas"); }
        try { _models=Gm670ExportService.LoadModels(); }
        catch(Exception ex) { MessageBox.Show($"Biblioteca GM670: {ex.Message}", "Etiquetas"); }
        _ready=true;
        QueueBox.ItemsSource=_queue;
        FilterOriginals(); UpdateQueue();
        Filter();
        Refresh();
        LoadHistory();
    }
    // Atualiza o catálogo sem descartar a fila de exportação.
    public void ReloadCatalog()
    {
        try { var products=LabelCatalog.Load(); if (!_products.SequenceEqual(products)) { _products=products; Filter(); } }
        catch(Exception ex) { MessageBox.Show(ex.Message,"Catálogo de etiquetas"); }
    }
    public void SelectCatalogProduct(string barcode)
    {
        ReloadCatalog();
        SearchBox.Text=barcode;
        Filter();
        var product=_products.FirstOrDefault(p=>p.Barcode==barcode);
        if(product is null){MessageBox.Show("Lente não encontrada no catálogo ativo.","Etiquetas");return;}
        EditorPanel.IsExpanded=true;
        ProductBox.SelectedItem=product;
    }
    private void Search_Changed(object sender, TextChangedEventArgs e) { if(_ready) Filter(); }
    private void Filter()
    {
        string term=SearchBox.Text.Trim();
        var found=_products.Where(p=>p.Display.Contains(term,StringComparison.OrdinalIgnoreCase)).ToList();
        ProductBox.ItemsSource=found;
        CountText.Text=$"{found.Count} produtos ativos encontrados";
    }
    private void Product_Changed(object sender, SelectionChangedEventArgs e)
    {
        if(!_ready || ProductBox.SelectedItem is not LabelProduct p) return;
        _updating=true;
        try
        {
            BrandBox.Text=string.IsNullOrWhiteSpace(p.Manufacturer)?"SYGMA":p.Manufacturer;
            LineBox.Text=p.Line; TreatmentBox.Text=p.Treatment; IndexBox.Text=p.Index;
            DiameterBox.Text=p.Diameter; ThicknessBox.Text=p.Thickness; BaseBox.Text=p.Base;
            AdditionBox.Text=p.Addition; SideBox.Text=p.Side; BarcodeBox.Text=p.Barcode;
        }
        finally { _updating=false; }
        Refresh();
    }
    private void Manual_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Labels",SYGMA.Desktop.Data.SecurityService.Write)) Manual_Click_Core(sender,e); }
    private void Manual_Click_Core(object sender,RoutedEventArgs e)
    {
        _updating=true;
        ProductBox.SelectedIndex=-1;
        BrandBox.Text="SYGMA";
        foreach(var box in new[]{LineBox,TreatmentBox,IndexBox,DiameterBox,ThicknessBox,BaseBox,AdditionBox,SideBox,BarcodeBox}) box.Clear();
        _updating=false; Refresh(); LineBox.Focus();
    }
    private void Field_Changed(object sender,TextChangedEventArgs e) { if(_ready && !_updating) Refresh(); }
    private void Refresh()
    {
        _original=null; OriginalBox.SelectedIndex=-1;
        _generatedPackage=null;
        _bitmap=null; Preview.Source=null; SetExportEnabled(false);
        try
        {
            string side=SideBox.Text.Trim().ToUpperInvariant();
            if(side is not ("" or "D" or "E")) throw new ArgumentException("Lado: informe D, E ou deixe vazio.");
            var label=new OpticalLabel(BrandBox.Text.Trim(),LineBox.Text.Trim(),TreatmentBox.Text.Trim(),IndexBox.Text.Trim(),
                DiameterBox.Text.Trim(),ThicknessBox.Text.Trim(),BaseBox.Text.Trim(),AdditionBox.Text.Trim(),side,BarcodeBox.Text.Trim());
            _bitmap=OpticalLabelRenderer.Render(label);
            Preview.Source=_bitmap; SetExportEnabled(true);
            StatusText.Text="Prévia válida • Code 128 B • modelo gerado. Valide a data, o layout e o código com leitor antes do uso em produção.";
        }
        catch(ArgumentException ex) { StatusText.Text=ex.Message; }
    }
    private void Export_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Labels",SYGMA.Desktop.Data.SecurityService.Export)) Export_Click_Core(sender,e); }
    private void Export_Click_Core(object sender,RoutedEventArgs e)
    {
        if(_bitmap is null) return;
        var dialog=new SaveFileDialog { Filter="Imagem PNG (*.png)|*.png", DefaultExt=".png", AddExtension=true, FileName="etiqueta-sygma.png" };
        if(dialog.ShowDialog()!=true) return;
        try
        {
            if (_original is not null) File.Copy(_original.ImagePath, dialog.FileName, true);
            else { PngBitmapEncoder encoder=new(); encoder.Frames.Add(BitmapFrame.Create(_bitmap));
            using FileStream stream=File.Create(dialog.FileName); encoder.Save(stream); }
            StatusText.Text="PNG exportado com sucesso. Nenhum dado do catálogo foi alterado.";
            RecordExport("PNG individual", 1, _original?.Display ?? $"{LineBox.Text} {TreatmentBox.Text} {BaseBox.Text} {AdditionBox.Text} {SideBox.Text} — {BarcodeBox.Text}", dialog.FileName);
        }
        catch(Exception ex) { MessageBox.Show(ex.Message,"Falha ao exportar",MessageBoxButton.OK,MessageBoxImage.Error); }
    }

    private void SetExportEnabled(bool enabled)
    {
        ExportButton.IsEnabled=enabled; ZipButton.IsEnabled=enabled; UsbButton.IsEnabled=enabled; QueueAddButton.IsEnabled=enabled;
        UpdateProjectNumber();
    }
    private void Original_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || OriginalBox.SelectedItem is not Gm670Model model) return;
        try
        {
            _bitmap=Gm670ExportService.LoadPreview(model); _original=model; _generatedPackage=null;
            Preview.Source=_bitmap; SetExportEnabled(true);
            StatusText.Text=$"Modelo original {model.Id} — arquivos preservados sem alteração.";
        }
        catch(Exception ex) { _bitmap=null; _original=null; Preview.Source=null; SetExportEnabled(false); StatusText.Text=ex.Message; }
    }
    private void VisualEditor_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Labels",SYGMA.Desktop.Data.SecurityService.Write)) VisualEditor_Click_Core(sender,e); }
    private void VisualEditor_Click_Core(object sender,RoutedEventArgs e)
    {
        try
        {
            var side=SideBox.Text.Trim().ToUpperInvariant();
            if(side is not ("" or "D" or "E")) throw new ArgumentException("Lado: informe D, E ou deixe vazio.");
            var label=new OpticalLabel(BrandBox.Text.Trim(),LineBox.Text.Trim(),TreatmentBox.Text.Trim(),IndexBox.Text.Trim(),DiameterBox.Text.Trim(),ThicknessBox.Text.Trim(),BaseBox.Text.Trim(),AdditionBox.Text.Trim(),side,BarcodeBox.Text.Trim());
            if(string.IsNullOrWhiteSpace(label.Line)) { EditorPanel.IsExpanded=true; throw new ArgumentException("Selecione um produto ou preencha os campos e o código de barras antes de abrir o editor profissional."); }
            OpticalLabelRenderer.EncodeCode128B(label.Barcode);
            var editor=new VisualLabelEditorWindow(label,_visualTemplate) { Owner=Window.GetWindow(this) };
            if(editor.ShowDialog()!=true || editor.Result is null) return;
            _original=null; OriginalBox.SelectedIndex=-1; _generatedPackage=null; _visualTemplate=editor.ResultTemplate;
            _bitmap=editor.Result; Preview.Source=_bitmap; SetExportEnabled(true);
            StatusText.Text="Modelo personalizado aplicado. Exporte para PNG, ZIP ou pendrive, ou adicione à fila. Alterar os campos retorna à prévia padrão; reabra o editor para reaplicar o modelo.";
        }
        catch(Exception ex){MessageBox.Show(ex.Message,"Editor profissional");}
    }
    private void Editor_Click(object sender,RoutedEventArgs e) { EditorPanel.IsExpanded=true; Refresh(); }
    private void UpdateProjectNumber()
    {
        ProjectIdBox.Text = _original is not null ? _original.Id + " (original)" :
            _generatedPackage is not null ? Path.GetFileNameWithoutExtension(_generatedPackage.SprName) : "Automático ao exportar";
        NewProjectNumberButton.IsEnabled = _original is null && _bitmap is not null && _generatedPackage is not null;
    }
    private Gm670Package CurrentPackage()
    {
        if (_original is not null) return Gm670ExportService.Original(_original);
        if (_bitmap is null) throw new InvalidOperationException("Crie a etiqueta primeiro.");
        if (_generatedPackage is null)
        {
            string id = Gm670ProjectNumberService.Reserve(_models);
            _generatedPackage = Gm670ExportService.Generated(_bitmap, id);
        }
        UpdateProjectNumber();
        return _generatedPackage;
    }
    private void NewProjectNumber_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Labels",SYGMA.Desktop.Data.SecurityService.Export)) NewProjectNumber_Click_Core(sender,e); }
    private void NewProjectNumber_Click_Core(object sender,RoutedEventArgs e)
    {
        if (_original is not null || _bitmap is null || _generatedPackage is null) return;
        if (MessageBox.Show("Reservar outro número? A reserva anterior não será reutilizada. Os projetos já na fila serão mantidos.","Numeração GM670",MessageBoxButton.YesNo)!=MessageBoxResult.Yes) return;
        _generatedPackage=null;
        UpdateProjectNumber();
        try { var package=CurrentPackage(); StatusText.Text=$"Novo número reservado: {package.SprName}."; }
        catch(Exception ex) { MessageBox.Show(ex.Message,"Numeração GM670"); }
    }
    private void Zip_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Labels",SYGMA.Desktop.Data.SecurityService.Export)) Zip_Click_Core(sender,e); }
    private void Zip_Click_Core(object sender,RoutedEventArgs e)
    {
        try
        {
            var package=CurrentPackage();
            var dialog=new SaveFileDialog { Filter="Pacote GM670 (*.zip)|*.zip", DefaultExt=".zip", AddExtension=true,
                FileName="GM670_"+Path.GetFileNameWithoutExtension(package.SprName)+".zip", OverwritePrompt=false };
            if(dialog.ShowDialog()!=true) return;
            Gm670ExportService.SaveZip(package,dialog.FileName);
            StatusText.Text="Pacote criado. Extraia o SPR e a pasta Image na raiz do pendrive.";
            RecordExport("ZIP individual", 1, package.SprName, dialog.FileName);
        }
        catch(Exception ex) { MessageBox.Show(ex.Message,"Falha ao exportar",MessageBoxButton.OK,MessageBoxImage.Error); }
    }
    private void Usb_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Labels",SYGMA.Desktop.Data.SecurityService.Export)) Usb_Click_Core(sender,e); }
    private void Usb_Click_Core(object sender,RoutedEventArgs e) => ExportUsb(false);
    private void BatchUsb_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Labels",SYGMA.Desktop.Data.SecurityService.Export)) BatchUsb_Click_Core(sender,e); }
    private void BatchUsb_Click_Core(object sender,RoutedEventArgs e) => ExportUsb(true);
    private void ExportUsb(bool batch)
    {
        try
        {
            var packages=batch ? _queue.Select(q=>q.Package).ToArray() : new[]{CurrentPackage()};
            var dialog=new OpenFolderDialog { Title="Selecione a raiz do pendrive" };
            if(dialog.ShowDialog()!=true) return;
            string path=Path.GetFullPath(dialog.FolderName);
            if(!string.Equals(Path.TrimEndingDirectorySeparator(path),Path.TrimEndingDirectorySeparator(Path.GetPathRoot(path)!),StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Selecione a raiz do pendrive, por exemplo E:\\.");
            var drive=new DriveInfo(path);
            if(drive.DriveType!=DriveType.Removable || !string.Equals(drive.DriveFormat,"FAT32",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Selecione um pendrive removível FAT32. Não será feita nenhuma formatação.");
            if(MessageBox.Show($"Exportar para {path}? Nenhum arquivo existente será substituído.","GM670",MessageBoxButton.YesNo)!=MessageBoxResult.Yes) return;
            Gm670ExportService.SaveFolderBatch(packages,path);
            StatusText.Text=$"{packages.Length} projetos copiados. Ejete o pendrive com segurança.";
            RecordExport(batch ? "USB em lote" : "USB individual", packages.Length, string.Join(", ", packages.Select(p=>p.SprName)), path);
            if(batch) MessageBox.Show(StatusText.Text,"GM670");
        }
        catch(Exception ex) { MessageBox.Show(ex.Message,"Falha ao exportar",MessageBoxButton.OK,MessageBoxImage.Error); }
    }
    private void OriginalSearch_Changed(object sender, TextChangedEventArgs e) { if (_ready) FilterOriginals(); }
    private void FilterOriginals()
    {
        var words=OriginalSearchBox.Text.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var found=_models.Where(m=>words.All(w=>m.Display.Contains(w,StringComparison.OrdinalIgnoreCase))).ToList();
        var selected=_original;
        OriginalBox.ItemsSource=found;
        if(selected is not null && found.Contains(selected)) OriginalBox.SelectedItem=selected;
        else if(selected is not null) Refresh();
        OriginalCountText.Text=$"{found.Count} de {_models.Count} modelos originais";
    }
    private void UpdateQueue()
    {
        QueueCountText.Text=$"{_queue.Count} projetos na fila";
        BatchZipButton.IsEnabled=BatchUsbButton.IsEnabled=_queue.Count>0;
    }
    private bool AddPackage(Gm670Package package, string display)
    {
        if (_queue.Any(q=>string.Equals(q.Package.SprName,package.SprName,StringComparison.OrdinalIgnoreCase) || string.Equals(q.Package.ImageName,package.ImageName,StringComparison.OrdinalIgnoreCase))) return false;
        _queue.Add(new(package,display)); return true;
    }
    private void AddQueue_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Labels",SYGMA.Desktop.Data.SecurityService.Export)) AddQueue_Click_Core(sender,e); }
    private void AddQueue_Click_Core(object sender,RoutedEventArgs e)
    {
        try {
            var package=CurrentPackage();
            if (!AddPackage(package,_original?.Display ?? $"{package.SprName} — {LineBox.Text} {TreatmentBox.Text} {BaseBox.Text} {AdditionBox.Text} {SideBox.Text}"))
                throw new ArgumentException("Já existe um projeto com esse número na fila. Remova-o ou, para uma etiqueta nova, reserve outro número.");
            UpdateQueue(); StatusText.Text="Etiqueta adicionada à fila.";
        } catch(Exception ex) { MessageBox.Show(ex.Message,"Fila GM670"); }
    }
    private void AddFiltered_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Labels",SYGMA.Desktop.Data.SecurityService.Export)) AddFiltered_Click_Core(sender,e); }
    private void AddFiltered_Click_Core(object sender,RoutedEventArgs e)
    {
        var models=OriginalBox.Items.Cast<Gm670Model>().ToArray();
        if (models.Length==0 || MessageBox.Show($"Adicionar {models.Length} modelos filtrados à fila? Duplicados serão ignorados.","Fila GM670",MessageBoxButton.YesNo)!=MessageBoxResult.Yes) return;
        int added=0;
        try { foreach(var m in models) if(AddPackage(Gm670ExportService.Original(m),m.Display)) added++; }
        catch(Exception ex) { MessageBox.Show(ex.Message,"Fila GM670"); }
        finally { UpdateQueue(); StatusText.Text=$"{added} modelos adicionados; {_queue.Count} na fila."; }
    }
    private void RemoveQueue_Click(object sender,RoutedEventArgs e)
    {
        foreach(var item in QueueBox.SelectedItems.Cast<QueueItem>().ToArray()) _queue.Remove(item);
        UpdateQueue();
    }
    private void ClearQueue_Click(object sender,RoutedEventArgs e)
    {
        if(_queue.Count>0 && MessageBox.Show("Limpar a fila?","Fila GM670",MessageBoxButton.YesNo)==MessageBoxResult.Yes) _queue.Clear();
        UpdateQueue();
    }
    private void BatchZip_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Labels",SYGMA.Desktop.Data.SecurityService.Export)) BatchZip_Click_Core(sender,e); }
    private void BatchZip_Click_Core(object sender,RoutedEventArgs e)
    {
        try {
            var dialog=new SaveFileDialog { Filter="Pacote GM670 (*.zip)|*.zip", DefaultExt=".zip", AddExtension=true, FileName=$"GM670_Lote_{DateTime.Now:yyyyMMdd_HHmmss}.zip", OverwritePrompt=false };
            if(dialog.ShowDialog()!=true) return;
            Gm670ExportService.SaveZipBatch(_queue.Select(q=>q.Package).ToArray(),dialog.FileName);
            RecordExport("ZIP em lote", _queue.Count, string.Join(", ", _queue.Select(q=>q.Package.SprName)), dialog.FileName);
            MessageBox.Show($"{_queue.Count} projetos exportados. Extraia o ZIP na raiz do pendrive.","GM670");
        } catch(Exception ex) { MessageBox.Show(ex.Message,"Falha ao exportar",MessageBoxButton.OK,MessageBoxImage.Error); }
    }
    private void RecordExport(string operation, int count, string projects, string destination)
    {
        // The export has already succeeded; a history error must not be reported as an export failure.
        try { LabelHistoryService.Record(_userName, operation, count, projects, destination); }
        catch(Exception ex)
        {
            MessageBox.Show($"Os arquivos foram exportados, mas o histórico não foi gravado: {ex.Message}", "Histórico de etiquetas", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        LoadHistory();
    }
    private void LoadHistory(){_historyPage=0;FilterHistory();}
    private void FilterHistory()
    {
        try{
            var result=LabelHistoryService.LoadPage(HistorySearchBox.Text.Trim(),_historyPage,HistoryPageSize);_historyPage=result.Page;
            HistoryGrid.ItemsSource=result.Entries;HistoryPreviousButton.IsEnabled=_historyPage>0;HistoryNextButton.IsEnabled=(long)(_historyPage+1)*HistoryPageSize<result.Total;
            HistoryCountText.Text=$"Página {_historyPage+1} de {Math.Max(1,(result.Total+HistoryPageSize-1)/HistoryPageSize)} • {result.Total} exportações • {result.Projects} projetos nos resultados";
        }catch(Exception ex){TechnicalLog.Record("HISTORICO_ETIQUETAS",ex);HistoryGrid.ItemsSource=null;HistoryPreviousButton.IsEnabled=HistoryNextButton.IsEnabled=false;HistoryCountText.Text="Histórico indisponível: "+ex.Message;}
    }
    private void HistorySearch_Changed(object sender,TextChangedEventArgs e){if(_ready)LoadHistory();}
    private void HistoryRefresh_Click(object sender,RoutedEventArgs e)=>LoadHistory();
    private void HistoryPrevious_Click(object sender,RoutedEventArgs e){if(_historyPage>0)_historyPage--;FilterHistory();}
    private void HistoryNext_Click(object sender,RoutedEventArgs e){_historyPage++;FilterHistory();}
    private void HistorySelection_Changed(object sender,SelectionChangedEventArgs e)
    {
        if (HistoryDetailsText is null) return;
        if(HistoryGrid.SelectedItem is LabelHistoryEntry entry)
            HistoryDetailsText.Text=$"Projetos: {entry.Projects}\nDestino: {entry.Destination}";
        else HistoryDetailsText.Text="Selecione uma exportação para ver seus arquivos e destino.";
    }
    private void HistoryOpen_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Labels",SYGMA.Desktop.Data.SecurityService.Export)) HistoryOpen_Click_Core(sender,e); }
    private void HistoryOpen_Click_Core(object sender,RoutedEventArgs e)
    {
        if(HistoryGrid.SelectedItem is not LabelHistoryEntry entry) { MessageBox.Show("Selecione uma exportação.","Histórico"); return; }
        try
        {
            string? directory = entry.Operation.StartsWith("USB",StringComparison.Ordinal) ? entry.Destination : Path.GetDirectoryName(entry.Destination);
            if(string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) throw new IOException("O destino não está disponível. Reconecte o pendrive ou verifique se a pasta foi movida.");
            if(!entry.Operation.StartsWith("USB",StringComparison.Ordinal) && !File.Exists(entry.Destination))
                MessageBox.Show("O arquivo não está mais no local registrado. A pasta será aberta.","Histórico");
            var start = new ProcessStartInfo("explorer.exe") { UseShellExecute=false };
            start.ArgumentList.Add(directory);
            Process.Start(start);
        }
        catch(Exception ex) { MessageBox.Show(ex.Message,"Histórico"); }
    }
    private void HistoryCopy_Click(object sender,RoutedEventArgs e) { if(SYGMA.Desktop.Data.SecurityService.Permit("Labels",SYGMA.Desktop.Data.SecurityService.Export)) HistoryCopy_Click_Core(sender,e); }
    private void HistoryCopy_Click_Core(object sender,RoutedEventArgs e)
    {
        if(HistoryGrid.SelectedItem is not LabelHistoryEntry entry) { MessageBox.Show("Selecione uma exportação.","Histórico"); return; }
        try { Clipboard.SetText($"{entry.DateDisplay} | {entry.User} | {entry.Operation} | {entry.Count} projeto(s)\n{entry.Projects}\n{entry.Destination}"); }
        catch(Exception ex) { MessageBox.Show(ex.Message,"Histórico"); }
    }
}
