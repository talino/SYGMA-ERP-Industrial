using System.Diagnostics;
using System.IO;
using SYGMA.Desktop.Data;
namespace SYGMA.Desktop.Services;
internal static class TechnicalLog
{
    private static readonly object Gate=new();
    internal static string Folder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),DeploymentMode.DataFolder+"_Logs");
    internal static string Record(string area,Exception error)
    {
        string id=Guid.NewGuid().ToString("N")[..12];
        try{lock(Gate){Directory.CreateDirectory(Folder);string file=Path.Combine(Folder,"erros.log");if(File.Exists(file)&&new FileInfo(file).Length>1024*1024)File.Move(file,Path.Combine(Folder,"erros.anterior.log"),true);
            // Do not persist exception messages, SQL parameters, user input or full source paths.
            var methods=new StackTrace(error,false).GetFrames()?.Take(12).Select(f=>f.GetMethod()?.DeclaringType?.FullName+"."+f.GetMethod()?.Name)??Enumerable.Empty<string>();
            File.AppendAllText(file,$"{DateTimeOffset.Now:O} | {id} | {area} | {error.GetType().FullName} | {string.Join(" > ",methods)}{Environment.NewLine}");}}
        catch{ /* Logging must not hide the original failure. */ }
        return id;
    }
}
