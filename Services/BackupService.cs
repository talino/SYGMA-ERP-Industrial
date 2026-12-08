using Microsoft.Data.Sqlite;
using SYGMA.Desktop.Data;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SYGMA.Desktop.Services;

public sealed record BackupFile(string Name,long Bytes,string Sha256);
public sealed record BackupManifest(int Version,string CreatedUtc,List<BackupFile> Files,string? EnvironmentId=null);
public static class BackupService
{
    private static string Root => Path.GetDirectoryName(DatabaseService.CurrentDatabasePath)!;
    public static string Folder => Path.Combine(Path.GetDirectoryName(Root)!,DeploymentMode.BackupFolder);
    public static string ModelsFolder => Path.Combine(Root,"ModelosEtiquetas");
    private static string Pending => Root+"_Restore_Pending";
    private static string Previous => Root+"_Restore_Previous";
    private const string Main="sygma.db", History="etiquetas_historico.db", Manifest="manifest.json";
    private const long Limit=512L*1024*1024;
    private static readonly JsonSerializerOptions JsonOptions=new(){WriteIndented=true};
    private static string Stamp()=>DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
    private static void Need(bool value,string message){if(!value)throw new InvalidDataException(message);}
    private static SqliteConnection Open(string path,bool readOnly){var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=path,Mode=readOnly?SqliteOpenMode.ReadOnly:SqliteOpenMode.ReadWriteCreate,Pooling=false}.ToString());c.Open();return c;}
    private static object? Scalar(SqliteConnection c,string sql){using var q=c.CreateCommand();q.CommandText=sql;return q.ExecuteScalar();}
    private static bool Has(SqliteConnection c,string table){using var q=c.CreateCommand();q.CommandText="SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=$n";q.Parameters.AddWithValue("$n",table);return Convert.ToInt64(q.ExecuteScalar())==1;}
    private static void CheckDb(string path,bool main){using var c=Open(path,true);using(var q=c.CreateCommand()){q.CommandText="PRAGMA integrity_check";using var r=q.ExecuteReader();Need(r.Read()&&r.GetString(0)=="ok"&&!r.Read(),"Falha de integridade SQLite: "+Path.GetFileName(path));}using(var q=c.CreateCommand()){q.CommandText="PRAGMA foreign_key_check";using var r=q.ExecuteReader();Need(!r.Read(),"Falha de integridade referencial: "+Path.GetFileName(path));}if(main){foreach(var t in new[]{"AppMetadata","Users","Products","Inventory","SecurityProfiles","SecurityLogin","SecurityAudit"})Need(Has(c,t),"Tabela ausente: "+t);Need(int.TryParse(Convert.ToString(Scalar(c,"SELECT Value FROM AppMetadata WHERE Key='DatabaseVersion'")),out int v)&&v==8,"Versão de banco incompatível.");Need(Convert.ToInt64(Scalar(c,"SELECT COUNT(*) FROM Users WHERE Active=1 AND upper(Role)='ADMIN'"))>0,"Backup sem administrador ativo.");}else Need(Has(c,"LabelExports"),"Histórico de etiquetas incompatível.");}
    private static void Snapshot(string source,string target,bool main){using(var from=Open(source,true))using(var to=Open(target,false)){from.BackupDatabase(to);Need(string.Equals(Convert.ToString(Scalar(to,"PRAGMA journal_mode=DELETE")),"delete",StringComparison.OrdinalIgnoreCase),"Não foi possível consolidar a cópia SQLite.");}CheckDb(target,main);}
    private static bool AllowedName(string name)=>name==Main||name==History||(name.StartsWith("ModelosEtiquetas/",StringComparison.Ordinal)&&name[17..].Length>0&&name[17..].IndexOfAny(['/', '\\', ':'])<0&&name.EndsWith(".json",StringComparison.OrdinalIgnoreCase)&&name[17..]!=".json"&&name[17..].IndexOfAny(Path.GetInvalidFileNameChars())<0);
    private static string Hash(string path){using var s=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(s));}
    private static string Local(string dir,string name)=>Path.Combine(dir,name.Replace('/',Path.DirectorySeparatorChar));
    private static string Work()=>Path.Combine(Folder,".work_"+Guid.NewGuid().ToString("N"));
    private static void Cleanup(string path){try{if(Directory.Exists(path))Directory.Delete(path,true);}catch{}}
    private static bool Under(string path,string dir)=>Path.GetFullPath(path).StartsWith(Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    private static string CreateCore(string target)
    {
        Directory.CreateDirectory(Folder);target=Path.GetFullPath(target);Need(!Under(target,Root)&&!Under(target,Pending)&&!Under(target,Previous),"Salve o backup fora da pasta de dados.");Need(!File.Exists(target),"Arquivo já existe. Escolha outro nome.");
        string temp=Work();Directory.CreateDirectory(temp);string partial=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            Snapshot(Path.Combine(Root,Main),Path.Combine(temp,Main),true);
            var h=Path.Combine(Root,History);if(File.Exists(h))Snapshot(h,Path.Combine(temp,History),false);
            Directory.CreateDirectory(ModelsFolder);
            Need((File.GetAttributes(ModelsFolder)&FileAttributes.ReparsePoint)==0,"A pasta de modelos não pode ser um vínculo externo.");
            foreach(var model in Directory.GetFiles(ModelsFolder,"*.json",SearchOption.TopDirectoryOnly)){var info=new FileInfo(model);Need((info.Attributes&FileAttributes.ReparsePoint)==0,"Modelo vinculado externamente: "+info.Name);VisualLabelTemplate.Load(model);Directory.CreateDirectory(Path.Combine(temp,"ModelosEtiquetas"));File.Copy(model,Path.Combine(temp,"ModelosEtiquetas",info.Name));}
            var files=Directory.GetFiles(temp,"*",SearchOption.AllDirectories).Select(f=>new BackupFile(Path.GetRelativePath(temp,f).Replace('\\','/'),new FileInfo(f).Length,Hash(f))).ToList();Need(files.Count<=1000&&files.Sum(f=>f.Bytes)<=Limit,"Backup excede o limite de 512 MB ou 1000 arquivos.");Need(files.All(f=>AllowedName(f.Name)),"Nome de arquivo de modelo inválido.");
            File.WriteAllText(Path.Combine(temp,Manifest),JsonSerializer.Serialize(new BackupManifest(2,DateTime.UtcNow.ToString("O"),files,DeploymentMode.EnvironmentId),JsonOptions));
            ZipFile.CreateFromDirectory(temp,partial,CompressionLevel.Optimal,false);InspectCore(partial,null);File.Move(partial,target);return target;
        }finally{Cleanup(temp);if(File.Exists(partial))File.Delete(partial);}
    }
    public static string Manual(string target){SecurityService.Require("Settings");var p=CreateCore(target);SecurityService.BackupAudit("BACKUP_CRIADO",Path.GetFileName(p));return p;}
    public static string ManualProtected(string target,string password)
    {
        SecurityService.Require("Settings");Directory.CreateDirectory(Folder);target=Path.GetFullPath(target);
        Need(!Under(target,Root)&&!Under(target,Pending)&&!Under(target,Previous),"Salve o backup fora da pasta de dados.");Need(!File.Exists(target),"Arquivo já existe. Escolha outro nome.");
        string work=Work();Directory.CreateDirectory(work);string zip=Path.Combine(work,"backup.zip"),partial=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{CreateCore(zip);ProtectedBackup.Encrypt(zip,partial,password);File.Move(partial,target);SecurityService.BackupAudit("BACKUP_PROTEGIDO",Path.GetFileName(target));return target;}
        finally{Cleanup(work);if(File.Exists(partial))File.Delete(partial);}
    }
    private static T WithDecoded<T>(string file,string password,Func<string,T> action)
    {
        SecurityService.Require("Settings");string work=Work();Directory.CreateDirectory(work);string zip=Path.Combine(work,"backup.zip");
        try{ProtectedBackup.Decrypt(file,zip,password);return action(zip);}finally{Cleanup(work);}
    }
    public static BackupManifest VerifyProtected(string file,string password)=>WithDecoded(file,password,Verify);
    public static void ScheduleProtected(string file,string password)=>WithDecoded(file,password,zip=>{ScheduleRestore(zip,Path.GetFileName(file));return true;});
    public static void Automatic(){Directory.CreateDirectory(Folder);string day=DateTime.Now.ToString("yyyyMMdd");if(Directory.GetFiles(Folder,"AUTO_V2_"+day+"_*.zip").Length==0)CreateCore(Path.Combine(Folder,"AUTO_V2_"+Stamp()+".zip"));}
    private static bool ValidManifestEnvironment(string? environment)
    {
#if SYGMA_INTEGRATION
        return environment == DeploymentMode.EnvironmentId;
#else
        return environment is "TESTE" or "PRODUCAO";
#endif
    }
    private static BackupManifest InspectCore(string zip,string? destination)
    {
        string dir=destination??Work();Directory.CreateDirectory(dir);
        try{
            using var z=ZipFile.OpenRead(zip);Need(z.Entries.Count is >=2 and <=1001,"Quantidade de arquivos inválida.");var entries=new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);foreach(var e in z.Entries){Need(e.FullName==Manifest||AllowedName(e.FullName),"Arquivo inesperado no ZIP: "+e.FullName);Need(entries.TryAdd(e.FullName,e),"Nome duplicado no ZIP.");Need(e.Length>=0&&e.Length<=Limit,"Arquivo muito grande.");}
            Need(entries.Values.Sum(x=>x.Length)<=Limit+1024*1024,"Backup muito grande.");Need(entries.TryGetValue(Manifest,out var me)&&me.Length<=1024*1024,"Manifesto inválido.");BackupManifest m;using(var stream=me!.Open())m=JsonSerializer.Deserialize<BackupManifest>(stream)??throw new InvalidDataException("Manifesto inválido.");Need((m.Version==1||m.Version==2)&&m.Files!=null&&m.Files.Count==entries.Count-1&&m.Files.Any(f=>f.Name==Main),"Manifesto incompatível.");var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var f in m.Files){Need(AllowedName(f.Name)&&names.Add(f.Name)&&entries.TryGetValue(f.Name,out _)&&f.Bytes>=0&&f.Bytes<=Limit,"Registro inválido no manifesto.");var e=entries[f.Name];Need(e.Length==f.Bytes,"Tamanho divergente: "+f.Name);string path=Local(dir,f.Name);Directory.CreateDirectory(Path.GetDirectoryName(path)!);using(var input=e.Open())using(var output=new FileStream(path,FileMode.CreateNew)){byte[] buffer=new byte[65536];long count=0;int n;while((n=input.Read(buffer,0,buffer.Length))>0){count+=n;Need(count<=f.Bytes,"Tamanho descompactado inválido.");output.Write(buffer,0,n);}Need(count==f.Bytes,"Arquivo incompleto.");}Need(string.Equals(Hash(path),f.Sha256,StringComparison.OrdinalIgnoreCase),"SHA-256 divergente: "+f.Name);if(f.Name==Main||f.Name==History)CheckDb(path,f.Name==Main);else VisualLabelTemplate.Load(path);}
            if(m.Version==2){Need(ValidManifestEnvironment(m.EnvironmentId),"Origem do backup inválida.");Need(ReadEnvironment(Path.Combine(dir,Main))==m.EnvironmentId,"Origem do banco não corresponde ao manifesto.");CheckMaintenance(Path.Combine(dir,Main));}
            return m;
        }catch{Cleanup(dir);throw;}finally{if(destination==null)Cleanup(dir);}
    }
    private static string ReadEnvironment(string path){using var c=Open(path,true);return Convert.ToString(Scalar(c,"SELECT Value FROM AppMetadata WHERE Key='SygmaEnvironment'"))??"";}
    private static void CheckMaintenance(string path){using var c=Open(path,true);Need(Convert.ToString(Scalar(c,"SELECT Value FROM AppMetadata WHERE Key='SygmaMaintenanceVersion'"))=="1","Versão de manutenção do backup incompatível.");}
    private static void RequireRestoreEnvironment(BackupManifest m){Need(m.Version==2,"Backup antigo sem origem verificada. A restauração automática está bloqueada; solicite recuperação assistida em base isolada.");Need(m.EnvironmentId==DeploymentMode.EnvironmentId,"Backup de outro ambiente. Restauração bloqueada.");}
    public static BackupManifest Verify(string zip){SecurityService.Require("Settings");return InspectCore(zip,null);}
    public static void ScheduleRestore(string zip)=>ScheduleRestore(zip,Path.GetFileName(zip));
    private static void ScheduleRestore(string zip,string auditName){SecurityService.Require("Settings");Need(!Directory.Exists(Pending),"Já existe restauração pendente. Reinicie o sistema.");RequireRestoreEnvironment(InspectCore(zip,null));Directory.CreateDirectory(Folder);if(Directory.Exists(Previous))Directory.Move(Previous,Path.Combine(Folder,"Anterior_"+Stamp()));string safe=CreateCore(Path.Combine(Folder,"PRE_RESTAURACAO_"+Stamp()+".zip"));string temp=Root+"_Restore_Staging_"+Guid.NewGuid().ToString("N");try{RequireRestoreEnvironment(InspectCore(zip,temp));SecurityService.BackupAudit("RESTAURACAO_AGENDADA",auditName+"; segurança: "+Path.GetFileName(safe));Directory.Move(temp,Pending);}finally{Cleanup(temp);}}
    private static long HighWater(string folder){string path=Path.Combine(folder,History);if(!File.Exists(path))return 2200;using var c=Open(path,true);long max=2200;if(Has(c,"Gm670ProjectSequence"))max=Math.Max(max,Convert.ToInt64(Scalar(c,"SELECT COALESCE(MAX(LastNumber),2200) FROM Gm670ProjectSequence")));if(Has(c,"LabelExports")){using var q=c.CreateCommand();q.CommandText="SELECT Projects FROM LabelExports WHERE Operation LIKE 'ZIP%' OR Operation LIKE 'USB%'";using var r=q.ExecuteReader();while(r.Read())foreach(Match m in Regex.Matches(r.GetString(0),@"(?<![0-9A-Za-z_])([0-9]{3,9})\.spr(?![0-9A-Za-z_])",RegexOptions.IgnoreCase))if(long.TryParse(m.Groups[1].Value,out long n))max=Math.Max(max,n);}return max;}
    private static void PreserveSequence(string dir,long number){if(number<=2200)return;using var c=Open(Path.Combine(dir,History),false);using var q=c.CreateCommand();q.CommandText="""
        CREATE TABLE IF NOT EXISTS LabelExports(Id INTEGER PRIMARY KEY AUTOINCREMENT,Timestamp TEXT NOT NULL,UserName TEXT NOT NULL,Operation TEXT NOT NULL,ProjectCount INTEGER NOT NULL CHECK(ProjectCount > 0),Projects TEXT NOT NULL,Destination TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS Gm670ProjectSequence(Id INTEGER PRIMARY KEY CHECK(Id=1),LastNumber INTEGER NOT NULL CHECK(LastNumber>=2200 AND LastNumber<=999999999));
        INSERT INTO Gm670ProjectSequence VALUES(1,$n) ON CONFLICT(Id) DO UPDATE SET LastNumber=MAX(LastNumber,excluded.LastNumber);
        """;q.Parameters.AddWithValue("$n",number);q.ExecuteNonQuery();}
    // Called before any database connection at startup, with the application mutex held.
    public static bool ApplyPending(){if(!Directory.Exists(Root)&&Directory.Exists(Previous)){Directory.Move(Previous,Root);if(Directory.Exists(Pending))Directory.Move(Pending,Root+"_Restore_Interrompida_"+Stamp());throw new IOException("Restauração interrompida: dados anteriores recuperados. Abra o SYGMA novamente.");}if(!Directory.Exists(Pending))return false;Need(Directory.Exists(Root)&&!Directory.Exists(Previous),"Estado de restauração inesperado. Consulte o administrador.");CheckDb(Path.Combine(Pending,Main),true);Need(ReadEnvironment(Path.Combine(Pending,Main))==DeploymentMode.EnvironmentId,"Restauração pendente sem origem compatível. Consulte o administrador; os dados atuais não foram substituídos.");CheckMaintenance(Path.Combine(Pending,Main));if(File.Exists(Path.Combine(Pending,History)))CheckDb(Path.Combine(Pending,History),false);PreserveSequence(Pending,HighWater(Root));SqliteConnection.ClearAllPools();Directory.Move(Root,Previous);try{Directory.Move(Pending,Root);}catch{Directory.Move(Previous,Root);throw;}return true;}
}
