using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using SYGMA.Desktop.Data;

namespace SYGMA.Desktop.Views;

internal sealed class FirstRunWindow : Window
{
    private readonly TextBox name = new() { Text="Administrador" };
    private readonly TextBox email = new() { Text="admin@sygma.local" };
    private readonly PasswordBox password = new();
    private readonly PasswordBox confirm = new();
    public FirstRunWindow()
    {
        Title=DeploymentMode.IsHomologation ? "SYGMA — Configuração inicial de HOMOLOGAÇÃO" : "SYGMA — Configuração inicial de produção";
        Width=560; SizeToContent=SizeToContent.Height; MaxHeight=SystemParameters.WorkArea.Height;
        WindowStartupLocation=WindowStartupLocation.CenterScreen; ResizeMode=ResizeMode.NoResize;
        Background=new SolidColorBrush(Color.FromRgb(7,17,31)); Foreground=Brushes.White;
        var p=new StackPanel { Margin=new Thickness(24) };
        Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        p.Children.Add(new TextBlock{Text="Criar primeiro administrador",FontSize=23,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,12)});
        p.Children.Add(new TextBlock{Text=DeploymentMode.IsHomologation ? "Base exclusiva de HOMOLOGAÇÃO, separada de teste e produção. Use apenas dados e credenciais fictícios. O catálogo inicial contém 352 lentes, com estoque e preços zerados." : "Nova base de produção, separada do ambiente de testes. O catálogo inicial contém 352 lentes, com estoque e preços zerados. Nenhum cadastro comercial será importado.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,16)});
        void Field(string title,Control control){p.Children.Add(new TextBlock{Text=title,Margin=new Thickness(0,6,0,4)});control.Height=34;control.Margin=new Thickness(0,0,0,6);control.Foreground=SalesUi.B("#E5F0F8");control.Background=SalesUi.B("#13263A");p.Children.Add(control);}
        Field("Nome",name);Field("E-mail",email);Field("Senha (12 a 128 caracteres)",password);Field("Confirmar senha",confirm);
        var button=new Button{Content="Criar base e administrador",Height=42,Margin=new Thickness(0,14,0,0),Background=new SolidColorBrush(Color.FromRgb(33,201,186)),Foreground=Brushes.Black};
        button.Click+=(_,_)=>Create();p.Children.Add(button);
    }
    private void Create()
    {
        string? temporary=null;
        try
        {
            string n=name.Text.Trim(), e=email.Text.Trim().ToLowerInvariant(), p=password.Password;
            if(n.Length==0 || e.Length==0 || !e.Contains('@') || e.Any(char.IsWhiteSpace)) throw new ArgumentException("Informe nome e e-mail válido.");
            if(p.Length<12 || p.Length>128 || string.IsNullOrWhiteSpace(p) || p!=confirm.Password) throw new ArgumentException("Informe uma senha de 12 a 128 caracteres e confirme corretamente.");
            string target=DatabaseService.CurrentDatabasePath, dir=Path.GetDirectoryName(target)!;
            if(File.Exists(target)) throw new IOException("Já existe um banco neste ambiente. Nenhum arquivo foi alterado.");
            if(Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any()) throw new IOException("A pasta deste ambiente já contém arquivos. Recupere o banco original antes de criar outro.");
            if(Directory.Exists(BackupServiceFolder()) && Directory.EnumerateFiles(BackupServiceFolder()).Any(x=>x.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)||x.EndsWith(".sygbackup",StringComparison.OrdinalIgnoreCase))) throw new IOException("Há backups deste ambiente existentes. Recupere o banco antes de criar outro.");
            Directory.CreateDirectory(dir);
            temporary=Path.Combine(dir,".inicial_"+Guid.NewGuid().ToString("N")+".db");
            File.Copy(Path.Combine(AppContext.BaseDirectory,"InstallAssets","catalogo_inicial.db"),temporary,false);
            using(var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=temporary,ForeignKeys=true,Pooling=false}.ToString()))
            {
                c.Open(); using var t=c.BeginTransaction(); using var q=c.CreateCommand();q.Transaction=t;
                byte[] salt=RandomNumberGenerator.GetBytes(16);
                string hash="v2:"+Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(p,salt,600000,HashAlgorithmName.SHA256,32));
                q.CommandText="INSERT INTO Users(Name,Email,PasswordHash,PasswordSalt,Role,Active) VALUES($n,$e,$h,$s,'ADMIN',1)";
                q.Parameters.AddWithValue("$n",n);q.Parameters.AddWithValue("$e",e);q.Parameters.AddWithValue("$h",hash);q.Parameters.AddWithValue("$s",Convert.ToBase64String(salt));q.ExecuteNonQuery();t.Commit();
            }
            File.Move(temporary,target,false);temporary=null;
            password.Clear();confirm.Clear();MessageBox.Show("Base de "+DeploymentMode.EnvironmentId+" criada. Entre com o e-mail e a senha que acabou de definir.","SYGMA");DialogResult=true;
        }
        catch(Exception ex){MessageBox.Show(ex.Message,"Configuração inicial",MessageBoxButton.OK,MessageBoxImage.Warning);}
        finally{if(temporary!=null){try{File.Delete(temporary);}catch{}}}
    }
    private static string BackupServiceFolder()=>SYGMA.Desktop.Services.BackupService.Folder;
}
