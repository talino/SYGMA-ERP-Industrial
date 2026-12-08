using SYGMA.Desktop.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace SYGMA.Desktop.Views;

public sealed class PasswordChangeWindow : Window
{
    public PasswordChangeWindow(Window? owner,bool required=false)
    {
        if(owner!=null)Owner=owner;SalesUi.Setup(this,"Alterar minha senha",560,430);
        var p=SalesUi.Panel();Content=SalesUi.Scroll(p);
        p.Children.Add(SalesUi.Text(required?"Troca obrigatória antes de acessar o SYGMA. Use 12 a 128 caracteres.":"Informe a senha atual e uma nova senha com 12 a 128 caracteres."));
        PasswordBox Field(string title){var b=new PasswordBox{MinHeight=36,Margin=new Thickness(0,0,0,8)};SalesUi.Field(p,title,b);return b;}
        var old=Field("Senha atual");var next=Field("Nova senha");var repeat=Field("Confirmar nova senha");
        p.Children.Add(SalesUi.Button("Salvar nova senha",()=>{if(next.Password!=repeat.Password)throw new InvalidOperationException("As senhas não coincidem.");SecurityService.ChangeOwn(old.Password,next.Password);old.Clear();next.Clear();repeat.Clear();DialogResult=true;},true));
    }
}
public sealed class SecurityView : UserControl
{
    private readonly DataGrid _users=SalesUi.Grid(280),_permissions=SalesUi.Grid(400),_audit=SalesUi.Grid(400);
    private readonly ComboBox _profile=new(){MinHeight=32,MinWidth=200};
    private List<PermissionRow> _rows=[];
    public SecurityView(){SecurityService.Require("Settings");var root=SalesUi.Panel();Content=SalesUi.Scroll(root);var heading=SalesUi.Text("Central de administração — RC24");heading.FontSize=25;heading.FontWeight=FontWeights.Bold;root.Children.Add(heading);root.Children.Add(SalesUi.Text("Usuários, perfis, permissões e auditoria local. Estornos existentes continuam exclusivos do ADMIN."));root.Children.Add(SalesUi.Text("SQLite em execução: "+SecurityService.SqliteVersion()));var tabs=new TabControl{Background=SalesUi.B("#0D1A2C"),Foreground=SalesUi.B("#DCE7F2"),BorderBrush=SalesUi.B("#20344C")};root.Children.Add(tabs);
        var up=SalesUi.Panel();up.Background=SalesUi.B("#0D1A2C");tabs.Items.Add(new TabItem{Header="Usuários",Content=up});var buttons=new WrapPanel();up.Children.Add(buttons);
        buttons.Children.Add(SalesUi.Button("+ Novo usuário",()=>Edit(null),true));buttons.Children.Add(SalesUi.Button("Editar / redefinir senha",()=>Edit(Selected())));buttons.Children.Add(SalesUi.Button("Desbloquear",()=>{var u=Selected();SecurityService.Unlock(u.Id);MessageBox.Show("Bloqueio removido.");Reload();}));buttons.Children.Add(SalesUi.Button("Atualizar",Reload));
        SalesUi.Col(_users,"ID","Id",50);SalesUi.Col(_users,"Nome","Name",200);SalesUi.Col(_users,"E-mail","Email",220);SalesUi.Col(_users,"Perfil","Role",120);SalesUi.Col(_users,"Ativo","Active",75);up.Children.Add(_users);
        var pp=SalesUi.Panel();pp.Background=SalesUi.B("#0D1A2C");tabs.Items.Add(new TabItem{Header="Perfis e permissões",Content=pp});var bar=new WrapPanel();pp.Children.Add(bar);bar.Children.Add(_profile);bar.Children.Add(SalesUi.Button("+ Novo perfil",NewProfile));bar.Children.Add(SalesUi.Button("Salvar permissões",SavePermissions,true));pp.Children.Add(SalesUi.Text("Marque Visualizar para permitir acesso ao módulo. Operar permite criar/editar e executar operações normais; Aprovar permite aprovação e confirmação comercial; Exportar permite salvar arquivos. ADMIN não pode ser restringido. Relatórios dão acesso a dados gerenciais consolidados."));
        _permissions.IsReadOnly=false;_permissions.Columns.Add(new DataGridTextColumn{Header="Módulo",Binding=new Binding("Title"),IsReadOnly=true,Width=new DataGridLength(250)});foreach(var item in new[]{("Visualizar","Read"),("Operar","Write"),("Aprovar","Approve"),("Exportar","Export")})_permissions.Columns.Add(new DataGridCheckBoxColumn{Header=item.Item1,Binding=new Binding(item.Item2){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged},Width=new DataGridLength(100)});pp.Children.Add(_permissions);_profile.SelectionChanged+=(_,_)=>LoadPermissions();
        var ap=SalesUi.Panel();ap.Background=SalesUi.B("#0D1A2C");tabs.Items.Add(new TabItem{Header="Auditoria",Content=ap});ap.Children.Add(SalesUi.Text("Últimos 500 eventos de autenticação e administração (horário local do Windows; UTC preservado no banco)."));ap.Children.Add(SalesUi.Button("Atualizar auditoria",()=>_audit.ItemsSource=SecurityService.Events()));ap.Children.Add(SalesUi.Button("Abrir logs técnicos",()=>{SecurityService.Require("Settings");var path=SYGMA.Desktop.Services.TechnicalLog.Folder;System.IO.Directory.CreateDirectory(path);System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo{FileName=path,UseShellExecute=true});}));SalesUi.Col(_audit,"Data/hora","Date",220);SalesUi.Col(_audit,"Usuário","Actor",150);SalesUi.Col(_audit,"Evento","Action",180);SalesUi.Col(_audit,"Detalhes","Details",320);ap.Children.Add(_audit);
        tabs.Items.Add(new TabItem{Header="Backup e restauração",Content=new BackupView()});
        tabs.Items.Add(new TabItem{Header="Integridade do estoque",Content=new IntegrityView()});
        Reload();LoadProfiles();
    }
    private SecurityUser Selected()=>_users.SelectedItem as SecurityUser??throw new InvalidOperationException("Selecione um usuário.");
    private void Reload(){_users.ItemsSource=SecurityService.Users();_audit.ItemsSource=SecurityService.Events();}
    private void LoadProfiles(){var old=_profile.SelectedItem as string;var roles=SecurityService.Profiles();_profile.ItemsSource=roles;_profile.SelectedItem=roles.Contains(old??"")?old:roles.FirstOrDefault();}
    private void LoadPermissions(){if(_profile.SelectedItem is not string role)return;_rows=SecurityService.Permissions(role);_permissions.ItemsSource=_rows;_permissions.IsReadOnly=role=="ADMIN";}
    private void SavePermissions(){if(_profile.SelectedItem is not string role)return;_permissions.CommitEdit(DataGridEditingUnit.Cell,true);_permissions.CommitEdit(DataGridEditingUnit.Row,true);SecurityService.SavePermissions(role,_rows);Reload();MessageBox.Show("Permissões salvas. As novas verificações serão aplicadas nas operações e no próximo login.");}
    private void NewProfile(){var w=new Window{Owner=Window.GetWindow(this)};SalesUi.Setup(w,"Novo perfil",490,230);var p=SalesUi.Panel();w.Content=p;var name=SalesUi.Box();SalesUi.Field(p,"Nome do perfil",name);p.Children.Add(SalesUi.Button("Criar perfil",()=>{SecurityService.NewProfile(name.Text);w.DialogResult=true;},true));if(w.ShowDialog()==true){LoadProfiles();Reload();}}
    private void Edit(SecurityUser? u){var w=new Window{Owner=Window.GetWindow(this)};SalesUi.Setup(w,u==null?"Novo usuário":"Editar usuário",570,580);var p=SalesUi.Panel();w.Content=SalesUi.Scroll(p);var name=SalesUi.Box(u?.Name??"");var email=SalesUi.Box(u?.Email??"");var role=new ComboBox{ItemsSource=SecurityService.Profiles(),MinHeight=32};role.SelectedItem=u?.Role??"OPERADOR";var active=new CheckBox{Content="Usuário ativo",Foreground=Brushes.White,IsChecked=u?.Active??true,Margin=new Thickness(0,10,0,10)};var pwd=new PasswordBox{MinHeight=34};var repeat=new PasswordBox{MinHeight=34};SalesUi.Field(p,"Nome",name);SalesUi.Field(p,"E-mail",email);SalesUi.Field(p,"Perfil",role);p.Children.Add(active);SalesUi.Field(p,u==null?"Senha temporária (mínimo 12 caracteres)":"Nova senha temporária (deixe vazio para manter)",pwd);SalesUi.Field(p,"Confirmar senha temporária",repeat);p.Children.Add(SalesUi.Text("O usuário deverá trocar a senha temporária no próximo login. Sua própria conta ADMIN não pode ser desativada nem redefinida aqui."));p.Children.Add(SalesUi.Button("Salvar usuário",()=>{if(pwd.Password!=repeat.Password)throw new InvalidOperationException("As senhas não coincidem.");SecurityService.SaveUser(u?.Id,name.Text,email.Text,role.SelectedItem as string??"",active.IsChecked==true,pwd.Password);pwd.Clear();repeat.Clear();w.DialogResult=true;},true));if(w.ShowDialog()==true)Reload();}
}
