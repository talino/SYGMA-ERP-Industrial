using Microsoft.Data.Sqlite;
using SYGMA.Desktop.Models;
using System.Security.Cryptography;
using System.Globalization;

namespace SYGMA.Desktop.Data;

public sealed record SecurityUser(int Id,string Name,string Email,string Role,bool Active);
public sealed record SecurityEvent(string Date,string Actor,string Action,string Details);
public sealed class PermissionRow
{
    public string Module {get;set;}="";
    public string Title {get;set;}="";
    public bool Read {get;set;}
    public bool Write {get;set;}
    public bool Approve {get;set;}
    public bool Export {get;set;}
}
public static class SecurityService
{
    public const int Read=1, Write=2, Approve=4, Export=8;
    public static UserSession? Current {get;private set;}
    public static readonly (string Key,string Title)[] Modules=[("Dashboard","Dashboard"),("Products","Produtos e lentes"),("Stock","Estoque e movimentações"),("Customers","Clientes"),("Suppliers","Fornecedores"),("Purchases","Compras"),("Sales","Vendas"),("Production","Produção"),("Labels","Etiquetas"),("Finance","Financeiro"),("Reports","Relatórios (todos os dados gerenciais)")];
    private static SqliteConnection Open(){var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=DatabaseService.CurrentDatabasePath,ForeignKeys=true}.ToString());c.Open();return c;}
    private static SqliteCommand Q(SqliteConnection c,SqliteTransaction? t,string sql,params (string,object?)[] args){var q=c.CreateCommand();q.Transaction=t;q.CommandText=sql;foreach(var a in args)q.Parameters.AddWithValue(a.Item1,a.Item2??DBNull.Value);return q;}
    private static void Run(SqliteConnection c,SqliteTransaction? t,string sql,params (string,object?)[] args){using var q=Q(c,t,sql,args);q.ExecuteNonQuery();}
    private static object? Scalar(SqliteConnection c,SqliteTransaction? t,string sql,params (string,object?)[] args){using var q=Q(c,t,sql,args);return q.ExecuteScalar();}
    private static void Need(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    private static string Now()=>DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
    private static void Audit(SqliteConnection c,SqliteTransaction? t,int? actor,string action,string detail){Run(c,t,"INSERT INTO SecurityAudit(UserId,Action,Details,CreatedAt) VALUES($u,$a,$d,$t)",("$u",actor),("$a",action),("$d",detail),("$t",Now()));}
    internal static void BackupAudit(string action,string detail){Require("Settings");using var c=Open();Audit(c,null,Current!.Id,action,detail);}
    internal static void RestoredAudit(){using var c=Open();Audit(c,null,null,"RESTAURACAO_APLICADA","Banco restaurado antes do login; pasta anterior preservada.");}
    public static void Initialize(){using var c=Open();using var t=c.BeginTransaction(deferred:false);Run(c,t,"""
CREATE TABLE IF NOT EXISTS SecurityProfiles(Name TEXT PRIMARY KEY COLLATE NOCASE);
CREATE TABLE IF NOT EXISTS SecurityPermissions(Profile TEXT NOT NULL REFERENCES SecurityProfiles(Name),Module TEXT NOT NULL,Flags INTEGER NOT NULL CHECK(Flags BETWEEN 0 AND 15),PRIMARY KEY(Profile,Module));
CREATE TABLE IF NOT EXISTS SecurityLogin(UserId INTEGER PRIMARY KEY REFERENCES Users(Id),Failures INTEGER NOT NULL DEFAULT 0,LockedUntil TEXT NOT NULL DEFAULT '',MustChange INTEGER NOT NULL DEFAULT 0);
CREATE TABLE IF NOT EXISTS SecurityAudit(Id INTEGER PRIMARY KEY AUTOINCREMENT,UserId INTEGER REFERENCES Users(Id),Action TEXT NOT NULL,Details TEXT NOT NULL,CreatedAt TEXT NOT NULL);
""");
        if(Convert.ToInt64(Scalar(c,t,"SELECT COUNT(*) FROM SecurityProfiles"))==0){
            foreach(var role in new[]{"ADMIN","COMERCIAL","ESTOQUE","PRODUCAO","FINANCEIRO","CONSULTA","OPERADOR"})Run(c,t,"INSERT INTO SecurityProfiles(Name) VALUES($r)",("$r",role));
            void Grant(string role,int flags,params string[] modules){foreach(var m in modules)Run(c,t,"INSERT INTO SecurityPermissions VALUES($r,$m,$f)",("$r",role),("$m",m),("$f",flags));}
            Grant("COMERCIAL",Read,"Dashboard","Products","Suppliers");Grant("COMERCIAL",15,"Customers","Purchases","Sales");
            Grant("ESTOQUE",Read,"Dashboard","Products","Suppliers");Grant("ESTOQUE",15,"Stock","Purchases","Labels");
            Grant("PRODUCAO",Read,"Dashboard","Products","Stock");Grant("PRODUCAO",15,"Production","Labels");
            Grant("FINANCEIRO",Read,"Dashboard","Customers","Suppliers");Grant("FINANCEIRO",15,"Finance","Reports");
            Grant("CONSULTA",Read,"Dashboard","Products","Stock");Grant("OPERADOR",Read,"Dashboard");
        }
        t.Commit();
    }
    private static string Hash(string password,string salt,int iterations)=>Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(password,Convert.FromBase64String(salt),iterations,HashAlgorithmName.SHA256,32));
    private static bool Verify(string password,string salt,string stored){try{bool v2=stored.StartsWith("v2:",StringComparison.Ordinal);return CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(v2?stored[3..]:stored),Convert.FromBase64String(Hash(password,salt,v2?600000:100000)));}catch(FormatException){return false;}}
    private static void PasswordPolicy(string password){Need(password.Length>=12&&password.Length<=128,"Use uma senha com 12 a 128 caracteres.");Need(!password.Equals("admin123",StringComparison.OrdinalIgnoreCase)&&!string.IsNullOrWhiteSpace(password),"Escolha outra senha.");}
    private static void StorePassword(SqliteConnection c,SqliteTransaction t,int id,string password,bool mustChange){string salt=Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));Run(c,t,"UPDATE Users SET PasswordHash=$h,PasswordSalt=$s WHERE Id=$id",("$h","v2:"+Hash(password,salt,600000)),("$s",salt),("$id",id));Run(c,t,"INSERT INTO SecurityLogin(UserId,Failures,LockedUntil,MustChange) VALUES($id,0,'',$m) ON CONFLICT(UserId) DO UPDATE SET Failures=0,LockedUntil='',MustChange=excluded.MustChange",("$id",id),("$m",mustChange?1:0));}
    public static UserSession? Authenticate(string email,string password){Current=null;using var c=Open();using var t=c.BeginTransaction(deferred:false);int id;string name,addr,role,hash,salt;bool active;using(var q=Q(c,t,"SELECT Id,Name,Email,Role,PasswordHash,PasswordSalt,Active FROM Users WHERE lower(Email)=lower($e) ORDER BY Id LIMIT 1",("$e",email.Trim())))using(var r=q.ExecuteReader()){if(!r.Read()){r.Close();Audit(c,t,null,"LOGIN_FALHA","Conta desconhecida");t.Commit();return null;}id=r.GetInt32(0);name=r.GetString(1);addr=r.GetString(2);role=r.GetString(3);hash=r.GetString(4);salt=r.GetString(5);active=r.GetInt64(6)==1;}
        Run(c,t,"INSERT OR IGNORE INTO SecurityLogin(UserId) VALUES($id)",("$id",id));string locked=Convert.ToString(Scalar(c,t,"SELECT LockedUntil FROM SecurityLogin WHERE UserId=$id",("$id",id)))??"";
        if(!active||string.CompareOrdinal(locked,Now())>0){Audit(c,t,id,"LOGIN_NEGADO","Conta inativa ou bloqueada temporariamente");t.Commit();return null;}
        if(!Verify(password,salt,hash)){int failures=locked.Length>0?1:Convert.ToInt32(Scalar(c,t,"SELECT Failures FROM SecurityLogin WHERE UserId=$id",("$id",id)))+1;Run(c,t,"UPDATE SecurityLogin SET Failures=$f,LockedUntil=$l WHERE UserId=$id",("$f",failures),("$l",failures>=5?DateTime.UtcNow.AddMinutes(5).ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture):""),("$id",id));Audit(c,t,id,"LOGIN_FALHA",failures>=5?"Bloqueio por 5 minutos":"Credencial inválida");t.Commit();return null;}
        bool must=Convert.ToInt64(Scalar(c,t,"SELECT MustChange FROM SecurityLogin WHERE UserId=$id",("$id",id)))==1||password=="admin123";
        if(!hash.StartsWith("v2:",StringComparison.Ordinal))StorePassword(c,t,id,password,must);else Run(c,t,"UPDATE SecurityLogin SET Failures=0,LockedUntil='',MustChange=$m WHERE UserId=$id",("$id",id),("$m",must?1:0));
        Audit(c,t,id,"LOGIN","Credencial aceita");t.Commit();Current=new UserSession{Id=id,Name=name,Email=addr,Role=role};return Current;
    }
    private static bool MustChange(SqliteConnection c,SqliteTransaction? t)=>Current==null||Convert.ToInt64(Scalar(c,t,"SELECT COALESCE((SELECT MustChange FROM SecurityLogin WHERE UserId=$id),1)",("$id",Current.Id)))==1;
    public static bool MustChange(){if(Current==null)return false;using var c=Open();return MustChange(c,null);}
    public static void ChangeOwn(string old,string password){PasswordPolicy(password);var u=Current??throw new InvalidOperationException("Sessão encerrada.");using var c=Open();using var t=c.BeginTransaction(deferred:false);string hash,salt;using(var q=Q(c,t,"SELECT PasswordHash,PasswordSalt FROM Users WHERE Id=$id AND Active=1",("$id",u.Id)))using(var r=q.ExecuteReader()){Need(r.Read(),"Usuário inativo.");hash=r.GetString(0);salt=r.GetString(1);}Need(Verify(old,salt,hash),"Senha atual incorreta.");Need(!Verify(password,salt,hash),"A nova senha deve ser diferente.");StorePassword(c,t,u.Id,password,false);Audit(c,t,u.Id,"SENHA_ALTERADA","Alteração pelo titular");t.Commit();}
    private static string Role(SqliteConnection c,SqliteTransaction? t){if(Current==null)return "";return Convert.ToString(Scalar(c,t,"SELECT Role FROM Users WHERE Id=$id AND Active=1",("$id",Current.Id)))??"";}
    public static bool Allowed(string module,int flag=Read){using var c=Open();string role=Role(c,null);if(role.Length==0||MustChange(c,null))return false;if(module=="StockHistory")module="Stock";if(role.Equals("ADMIN",StringComparison.OrdinalIgnoreCase))return true;if(module=="Settings")return false;int flags=Convert.ToInt32(Scalar(c,null,"SELECT COALESCE((SELECT Flags FROM SecurityPermissions WHERE Profile=$r AND Module=$m),0)",("$r",role),("$m",module)));return (flags&(flag|Read))==(flag|Read);}
    public static void Require(string module,int flag=Read){Need(Allowed(module,flag),"Seu perfil não permite esta operação.");}
    public static bool Permit(string module,int flag){try{if(Allowed(module,flag))return true;System.Windows.MessageBox.Show("Seu perfil não permite esta operação.","Permissões");}catch(Exception ex){System.Windows.MessageBox.Show("Não foi possível validar a permissão: "+ex.Message,"Permissões");}return false;}
    public static void End(string reason){var u=Current;Current=null;if(u==null)return;using var c=Open();Audit(c,null,u.Id,"LOGOUT",reason);}
    private static void Admin(SqliteConnection c,SqliteTransaction? t){Need(Role(c,t).Equals("ADMIN",StringComparison.OrdinalIgnoreCase),"Acesso administrativo obrigatório.");Need(!MustChange(c,t),"Altere a senha primeiro.");}
    public static List<string> Profiles(){using var c=Open();Admin(c,null);using var q=Q(c,null,"SELECT Name FROM SecurityProfiles ORDER BY Name");using var r=q.ExecuteReader();var a=new List<string>();while(r.Read())a.Add(r.GetString(0));return a;}
    public static List<SecurityUser> Users(){using var c=Open();Admin(c,null);using var q=Q(c,null,"SELECT Id,Name,Email,Role,Active FROM Users ORDER BY Name");using var r=q.ExecuteReader();var a=new List<SecurityUser>();while(r.Read())a.Add(new(r.GetInt32(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetInt64(4)==1));return a;}
    public static void SaveUser(int? id,string name,string email,string role,bool active,string password){name=name.Trim();email=email.Trim().ToLowerInvariant();Need(name.Length>0&&email.Contains('@')&&!email.Any(char.IsWhiteSpace),"Informe nome e e-mail válido.");if(id==null||password.Length>0)PasswordPolicy(password);using var c=Open();using var t=c.BeginTransaction(deferred:false);Admin(c,t);Need(Convert.ToInt64(Scalar(c,t,"SELECT COUNT(*) FROM SecurityProfiles WHERE Name=$r",("$r",role)))==1,"Perfil inválido.");Need(Convert.ToInt64(Scalar(c,t,"SELECT COUNT(*) FROM Users WHERE lower(Email)=$e AND Id<>$id",("$e",email),("$id",id??0)))==0,"E-mail já cadastrado.");if(id==Current!.Id){Need(active&&role=="ADMIN","Não é permitido desativar ou rebaixar sua própria conta.");Need(password.Length==0,"Use Alterar minha senha para a própria conta.");}if(id!=null){Need(Convert.ToInt64(Scalar(c,t,"SELECT COUNT(*) FROM Users WHERE Id=$id",("$id",id)))==1,"Usuário inexistente.");Run(c,t,"UPDATE Users SET Name=$n,Email=$e,Role=$r,Active=$a WHERE Id=$id",("$n",name),("$e",email),("$r",role),("$a",active?1:0),("$id",id));}else{Run(c,t,"INSERT INTO Users(Name,Email,Role,Active,PasswordHash,PasswordSalt) VALUES($n,$e,$r,$a,'','')",("$n",name),("$e",email),("$r",role),("$a",active?1:0));id=Convert.ToInt32(Scalar(c,t,"SELECT last_insert_rowid()"));}if(password.Length>0)StorePassword(c,t,id.Value,password,true);Audit(c,t,Current.Id,"USUARIO_SALVO",$"ID {id}; perfil {role}; ativo {active}; senha redefinida: {password.Length>0}");t.Commit();}
    public static void Unlock(int id){using var c=Open();using var t=c.BeginTransaction(deferred:false);Admin(c,t);Run(c,t,"UPDATE SecurityLogin SET Failures=0,LockedUntil='' WHERE UserId=$id",("$id",id));Audit(c,t,Current!.Id,"DESBLOQUEIO",$"ID {id}");t.Commit();}
    public static List<PermissionRow> Permissions(string role){using var c=Open();Admin(c,null);return Modules.Select(m=>{int flags=role=="ADMIN"?15:Convert.ToInt32(Scalar(c,null,"SELECT COALESCE((SELECT Flags FROM SecurityPermissions WHERE Profile=$r AND Module=$m),0)",("$r",role),("$m",m.Key)));return new PermissionRow{Module=m.Key,Title=m.Title,Read=(flags&Read)!=0,Write=(flags&Write)!=0,Approve=(flags&Approve)!=0,Export=(flags&Export)!=0};}).ToList();}
    public static void NewProfile(string role){role=role.Trim().ToUpperInvariant();Need(role.Length is >=2 and <=40&&!role.Any(char.IsControl),"Nome de perfil inválido.");using var c=Open();using var t=c.BeginTransaction(deferred:false);Admin(c,t);Run(c,t,"INSERT INTO SecurityProfiles(Name) VALUES($r)",("$r",role));Audit(c,t,Current!.Id,"PERFIL_CRIADO",role);t.Commit();}
    public static void SavePermissions(string role,List<PermissionRow> rows){Need(!role.Equals("ADMIN",StringComparison.OrdinalIgnoreCase),"O perfil ADMIN é protegido.");using var c=Open();using var t=c.BeginTransaction(deferred:false);Admin(c,t);foreach(var r in rows){Need(Modules.Any(m=>m.Key==r.Module),"Módulo inválido.");int flags=r.Read?Read|(r.Write?Write:0)|(r.Approve?Approve:0)|(r.Export?Export:0):0;Run(c,t,"INSERT INTO SecurityPermissions(Profile,Module,Flags) VALUES($r,$m,$f) ON CONFLICT(Profile,Module) DO UPDATE SET Flags=excluded.Flags",("$r",role),("$m",r.Module),("$f",flags));}Audit(c,t,Current!.Id,"PERMISSOES_ALTERADAS",role);t.Commit();}
    public static string SqliteVersion(){using var c=Open();Admin(c,null);return Convert.ToString(Scalar(c,null,"SELECT sqlite_version()"))??"desconhecida";}
    private static string AuditLocal(string value)=>DateTimeOffset.TryParseExact(value,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var date) ? date.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss zzz",CultureInfo.InvariantCulture) : BrazilianDate.Display(value)+" UTC";
    public static List<SecurityEvent> Events(){using var c=Open();Admin(c,null);using var q=Q(c,null,"SELECT a.CreatedAt,COALESCE(u.Name,'—'),a.Action,a.Details FROM SecurityAudit a LEFT JOIN Users u ON u.Id=a.UserId ORDER BY a.Id DESC LIMIT 500");using var r=q.ExecuteReader();var a=new List<SecurityEvent>();while(r.Read())a.Add(new(AuditLocal(r.GetString(0)),r.GetString(1),r.GetString(2),r.GetString(3)));return a;}
}
