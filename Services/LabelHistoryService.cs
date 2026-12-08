using Microsoft.Data.Sqlite;
using System.Globalization;
using System.IO;

namespace SYGMA.Desktop.Services;

public sealed record LabelHistoryEntry(long Id, string Timestamp, string User, string Operation, int Count, string Projects, string Destination)
{
    public string DateDisplay => DateTimeOffset.Parse(Timestamp, CultureInfo.InvariantCulture).ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss");
}

public static class LabelHistoryService
{
    private static string DirectoryPath => Path.GetDirectoryName(SYGMA.Desktop.Data.DatabaseService.CurrentDatabasePath)!;
    internal static SqliteConnection Open()
    {
        Directory.CreateDirectory(DirectoryPath);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.Combine(DirectoryPath, "etiquetas_historico.db") }.ToString());
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS LabelExports (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Timestamp TEXT NOT NULL,
                    UserName TEXT NOT NULL,
                    Operation TEXT NOT NULL,
                    ProjectCount INTEGER NOT NULL CHECK(ProjectCount > 0),
                    Projects TEXT NOT NULL,
                    Destination TEXT NOT NULL
                );
                """;
            command.ExecuteNonQuery();
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }
    public static void Record(string user, string operation, int count, string projects, string destination)
    { SYGMA.Desktop.Data.SecurityService.Require("Labels",SYGMA.Desktop.Data.SecurityService.Export); 
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO LabelExports(Timestamp,UserName,Operation,ProjectCount,Projects,Destination) VALUES ($time,$user,$operation,$count,$projects,$destination)";
        command.Parameters.AddWithValue("$time", DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$user", user);
        command.Parameters.AddWithValue("$operation", operation);
        command.Parameters.AddWithValue("$count", count);
        command.Parameters.AddWithValue("$projects", projects);
        command.Parameters.AddWithValue("$destination", destination);
        command.ExecuteNonQuery();
    }
    public sealed record HistoryPage(IReadOnlyList<LabelHistoryEntry> Entries,long Total,long Projects,int Page);
    public static HistoryPage LoadPage(string term,int page,int pageSize=50)
    {
        SYGMA.Desktop.Data.SecurityService.Require("Labels",SYGMA.Desktop.Data.SecurityService.Read);
        if(pageSize<1||pageSize>200)throw new ArgumentOutOfRangeException(nameof(pageSize));
        using var c=Open();using var tx=c.BeginTransaction();
        c.CreateFunction<string,string,string,string,string,long>("history_match",(timestamp,user,operation,projectNames,destination)=>
        {
            string date=DateTimeOffset.TryParse(timestamp,CultureInfo.InvariantCulture,DateTimeStyles.None,out var d)?d.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss"):timestamp;
            return new[]{date,user,operation,projectNames,destination}.Any(v=>v.Contains(term,StringComparison.OrdinalIgnoreCase))?1L:0L;
        },isDeterministic:true);
        string where=term.Length==0?"":" WHERE history_match(Timestamp,UserName,Operation,Projects,Destination)=1";
        long total,projects;using(var q=c.CreateCommand()){q.Transaction=tx;q.CommandText="SELECT COUNT(*),COALESCE(SUM(ProjectCount),0) FROM LabelExports"+where;using var r=q.ExecuteReader();r.Read();total=r.GetInt64(0);projects=r.GetInt64(1);}
        page=(int)Math.Clamp((long)page,0L,Math.Max(0,(total-1)/pageSize));var list=new List<LabelHistoryEntry>();
        using(var q=c.CreateCommand()){q.Transaction=tx;q.CommandText="SELECT Id,Timestamp,UserName,Operation,ProjectCount,Projects,Destination FROM LabelExports"+where+" ORDER BY Id DESC LIMIT $limit OFFSET $offset";q.Parameters.AddWithValue("$limit",pageSize);q.Parameters.AddWithValue("$offset",(long)page*pageSize);using var r=q.ExecuteReader();while(r.Read())list.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetInt32(4),r.GetString(5),r.GetString(6)));}
        tx.Commit();return new(list,total,projects,page);
    }
    public static IReadOnlyList<LabelHistoryEntry> Load()
    { SYGMA.Desktop.Data.SecurityService.Require("Labels",SYGMA.Desktop.Data.SecurityService.Read); 
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id,Timestamp,UserName,Operation,ProjectCount,Projects,Destination FROM LabelExports ORDER BY Id DESC";
        using var reader = command.ExecuteReader();
        var entries = new List<LabelHistoryEntry>();
        while (reader.Read()) entries.Add(new(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetInt32(4), reader.GetString(5), reader.GetString(6)));
        return entries;
    }
}
