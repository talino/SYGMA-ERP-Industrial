using Microsoft.Win32;
using SYGMA.Desktop.Data;
using SYGMA.Desktop.Services;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace SYGMA.Desktop.Views;

public sealed record BackupRow(string Name,string Date,string Size,string FullPath);
public sealed class BackupView : UserControl
{
    private readonly DataGrid _grid=SalesUi.Grid(240);
    private readonly TextBlock _status=SalesUi.Text("");
    public BackupView()
    {
        SecurityService.Require("Settings");
        Background=SalesUi.B("#0D1A2C");var p=SalesUi.Panel();p.Background=SalesUi.B("#0D1A2C");var scroll=SalesUi.Scroll(p);scroll.Background=SalesUi.B("#0D1A2C");Content=scroll;
        var h=SalesUi.Text("Central de backup e restauração");h.FontSize=22;h.FontWeight=FontWeights.Bold;p.Children.Add(h);
        p.Children.Add(SalesUi.Text("Backup automático: uma cópia por dia na primeira abertura do sistema. Não há exclusão automática. Faça também cópias externas protegidas."));
        p.Children.Add(SalesUi.Text("Inclui banco principal (usuários, compras, vendas, estoque, financeiro e produção), histórico de etiquetas, numeração GM670 e modelos JSON da pasta padrão. Não inclui código-fonte, arquivos exportados ou modelos salvos fora da pasta padrão."));
        p.Children.Add(SalesUi.Text("Ambiente atual: "+DeploymentMode.EnvironmentId+". Backups antigos podem ser verificados, mas a restauração automática exige origem identificada."));
        p.Children.Add(SalesUi.Text("Destino padrão: "+BackupService.Folder));
        var bar=new WrapPanel();p.Children.Add(bar);
        bar.Children.Add(Button("+ Criar backup",Create,true));bar.Children.Add(Button("Backup protegido",CreateProtected));bar.Children.Add(Button("Verificar backup",Verify));bar.Children.Add(Button("Restaurar backup",Restore));bar.Children.Add(Button("Abrir pasta",()=>OpenFolder(BackupService.Folder)));bar.Children.Add(Button("Pasta de modelos",()=>OpenFolder(BackupService.ModelsFolder)));bar.Children.Add(Button("Atualizar",Reload));
        SalesUi.Col(_grid,"Arquivo","Name",280);SalesUi.Col(_grid,"Alterado em","Date",150);SalesUi.Col(_grid,"Tamanho","Size",100);p.Children.Add(_grid);p.Children.Add(_status);
        p.Children.Add(SalesUi.Text("Os ZIPs comuns (inclusive automáticos) não são criptografados. Use Backup protegido (.sygbackup) para cópias externas. Guarde a senha separadamente; não existe recuperação da senha. Verificação de integridade não comprova autenticidade; restaure somente arquivos próprios e confiáveis."));
        try{Reload();}catch(Exception ex){_status.Text="Não foi possível listar os backups: "+ex.Message;}
    }
    private static Button Button(string name,Action action,bool primary=false){var b=new Button{Content=name,Padding=new Thickness(12,7,12,7),Margin=new Thickness(0,5,7,5),Background=SalesUi.B(primary?"#21C9BA":"#19334A"),Foreground=SalesUi.B(primary?"#07111F":"#FFFFFF"),BorderBrush=SalesUi.B("#35516A")};b.Click+=(_,_)=>{try{SecurityService.Require("Settings");action();}catch(Exception ex){TechnicalLog.Record("BACKUP_UI",ex);MessageBox.Show(ex.Message,"Backup SYGMA",MessageBoxButton.OK,MessageBoxImage.Warning);}};return b;}
    private void Reload(){SecurityService.Require("Settings");Directory.CreateDirectory(BackupService.Folder);var list=Directory.GetFiles(BackupService.Folder).Where(f=>Path.GetExtension(f).Equals(".zip",StringComparison.OrdinalIgnoreCase)||Path.GetExtension(f).Equals(".sygbackup",StringComparison.OrdinalIgnoreCase)).Select(f=>new FileInfo(f)).OrderByDescending(f=>f.LastWriteTime).Select(f=>new BackupRow(f.Name,f.LastWriteTime.ToString("dd/MM/yyyy HH:mm:ss"),(f.Length/1024.0).ToString("N1",SalesUi.Pt)+" KB",f.FullName)).ToList();_grid.ItemsSource=list;_status.Text=$"{list.Count} cópias na pasta padrão.";}
    private static void OpenFolder(string path){Directory.CreateDirectory(path);Process.Start(new ProcessStartInfo{FileName=path,UseShellExecute=true});}
    private void Create(){var d=new SaveFileDialog{InitialDirectory=BackupService.Folder,Filter="Backup SYGMA (*.zip)|*.zip",DefaultExt=".zip",AddExtension=true,FileName="SYGMA_Backup_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".zip"};if(d.ShowDialog()!=true)return;var path=BackupService.Manual(d.FileName);Reload();_status.Text="Backup criado e verificado: "+path;MessageBox.Show(_status.Text,"Backup SYGMA");}
    private string? Choose(){var d=new OpenFileDialog{InitialDirectory=BackupService.Folder,Filter="Backups SYGMA (*.zip;*.sygbackup)|*.zip;*.sygbackup",CheckFileExists=true};if(_grid.SelectedItem is BackupRow row)d.FileName=row.FullPath;return d.ShowDialog()==true?d.FileName:null;}
    private static bool IsProtected(string path)=>Path.GetExtension(path).Equals(".sygbackup",StringComparison.OrdinalIgnoreCase);
    private static string? AskPassword(bool create)
    {
        var w=new Window{Title=create?"Senha do backup protegido":"Desbloquear backup",Width=480,Height=create?300:230,WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=Application.Current.MainWindow,Background=SalesUi.B("#07111F"),Foreground=SalesUi.B("#FFFFFF"),ResizeMode=ResizeMode.NoResize};
        var panel=SalesUi.Panel();w.Content=panel;panel.Children.Add(SalesUi.Text(create?"Senha exclusiva do backup (12 a 128 caracteres). Guarde-a em local seguro.":"Informe a senha utilizada na criação deste backup."));
        var first=new PasswordBox{MaxLength=128,MinHeight=40,Margin=new Thickness(0,8,0,8)};panel.Children.Add(first);var second=new PasswordBox{MaxLength=128,MinHeight=40,Margin=new Thickness(0,8,0,8)};if(create){panel.Children.Add(SalesUi.Text("Confirmar senha"));panel.Children.Add(second);}
        var ok=new Button{Content="Continuar",MinHeight=36,IsDefault=true};panel.Children.Add(ok);ok.Click+=(_,_)=>{if(first.Password.Length==0||(create&&(first.Password.Length<12||first.Password!=second.Password))){MessageBox.Show(w,"Confira a senha e a confirmação.");return;}w.DialogResult=true;};
        string? result=w.ShowDialog()==true?first.Password:null;first.Clear();second.Clear();return result;
    }
    private void CreateProtected()
    {
        var d=new SaveFileDialog{InitialDirectory=BackupService.Folder,Filter="Backup protegido SYGMA (*.sygbackup)|*.sygbackup",DefaultExt=".sygbackup",AddExtension=true,FileName="SYGMA_Protegido_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".sygbackup"};if(d.ShowDialog()!=true)return;
        var password=AskPassword(true);if(password==null)return;var path=BackupService.ManualProtected(d.FileName,password);Reload();_status.Text="Backup protegido criado: "+path;MessageBox.Show(_status.Text,"Backup SYGMA");
    }
    private void Verify(){var path=Choose();if(path==null)return;var password=IsProtected(path)?AskPassword(false):null;if(IsProtected(path)&&password==null)return;var m=IsProtected(path)?BackupService.VerifyProtected(path,password!):BackupService.Verify(path);_status.Text=$"Backup íntegro: {m.Files.Count} arquivos; origem: {m.EnvironmentId??"não identificada (legado)"}; criado em {DateTime.Parse(m.CreatedUtc).ToLocalTime():dd/MM/yyyy HH:mm:ss}.";MessageBox.Show(_status.Text,"Backup SYGMA");}
    private void Restore(){var path=Choose();if(path==null)return;var password=IsProtected(path)?AskPassword(false):null;if(IsProtected(path)&&password==null)return;var m=IsProtected(path)?BackupService.VerifyProtected(path,password!):BackupService.Verify(path);if(m.Version!=2||m.EnvironmentId!=DeploymentMode.EnvironmentId)throw new InvalidOperationException("Restauração bloqueada: origem não identificada ou de outro ambiente.");if(MessageBox.Show($"Restaurar {Path.GetFileName(path)} ({m.Files.Count} arquivos)?\n\nTodas as alterações após a data do backup poderão desaparecer, inclusive senhas e permissões. A sessão será encerrada e o backup será aplicado na próxima abertura. Será criada uma cópia de segurança dos dados atuais. Feche todas as outras versões do SYGMA antes de confirmar.","Confirmar restauração",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;if(IsProtected(path))BackupService.ScheduleProtected(path,password!);else BackupService.ScheduleRestore(path);MessageBox.Show("Restauração preparada. Abra novamente esta versão do SYGMA para aplicá-la. Não abra versões anteriores.","Backup SYGMA");Application.Current.Shutdown();}
}
