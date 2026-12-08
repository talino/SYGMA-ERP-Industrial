using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Media.Imaging;

namespace SYGMA.Desktop.Services;

public sealed record Gm670Model(string Id, string ImageName, string SprPath, string ImagePath)
{
    public string Display => $"{Id} — {Path.GetFileNameWithoutExtension(ImageName)}";
}
public sealed record Gm670Package(string SprName, string ImageName, byte[] Spr, byte[] Png);

public static class Gm670ExportService
{
    private static string AssetDir => Path.Combine(AppContext.BaseDirectory, "GM670");
    public static IReadOnlyList<Gm670Model> LoadModels()
    {
        var models = new List<Gm670Model>();
        foreach (string path in Directory.GetFiles(AssetDir, "*.spr").OrderBy(x => x))
        {
            var node = JsonNode.Parse(File.ReadAllText(path))!;
            string name = Path.GetFileName(node["ImgItemInfo"]![0]!["ImagePixPath"]!.GetValue<string>());
            string image = Path.Combine(AssetDir, "Image", name);
            if (!File.Exists(image)) throw new IOException($"Imagem ausente: {name}");
            models.Add(new(Path.GetFileNameWithoutExtension(path), name, path, image));
        }
        return models;
    }
    public static BitmapSource LoadPreview(Gm670Model model)
    {
        using var stream = File.OpenRead(model.ImagePath);
        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        frame.Freeze(); return frame;
    }
    public static Gm670Package Original(Gm670Model model) => new(model.Id + ".spr", model.ImageName,
        File.ReadAllBytes(model.SprPath), File.ReadAllBytes(model.ImagePath));
    public static Gm670Package Generated(BitmapSource bitmap, string id)
    {
        if (id.Length < 3 || id.Length > 9 || id.Any(c => c < '0' || c > '9'))
            throw new ArgumentException("Informe um número de projeto de 3 a 9 dígitos.");
        if (File.Exists(Path.Combine(AssetDir, id + ".spr")))
            throw new ArgumentException("Esse número pertence a um modelo original. Escolha outro número.");
        if (bitmap.PixelWidth != 1216 || bitmap.PixelHeight != 308)
            throw new ArgumentException("Imagem fora do padrão 1216 x 308.");
        string imageName = id + "_sygma.png";
        var json = JsonNode.Parse(File.ReadAllText(Path.Combine(AssetDir, "001.spr")))!;
        json["ImgItemInfo"]![0]!["ImagePixPath"] = "/Image/" + imageName;
        // Preserve the original printer's automatic MMyy date configuration.
        using var memory = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        var rgb = new FormatConvertedBitmap(bitmap, System.Windows.Media.PixelFormats.Rgb24, null, 0);
        encoder.Frames.Add(BitmapFrame.Create(rgb)); encoder.Save(memory);
        return new(id + ".spr", imageName,
            Encoding.UTF8.GetBytes(json.ToJsonString(new JsonSerializerOptions { WriteIndented = true })), memory.ToArray());
    }
    private static void ValidateBatch(IReadOnlyList<Gm670Package> packages)
    {
        if (packages.Count==0) throw new ArgumentException("Adicione pelo menos uma etiqueta.");
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var p in packages)
        {
            if(Path.GetFileName(p.SprName)!=p.SprName || Path.GetFileName(p.ImageName)!=p.ImageName || !p.SprName.EndsWith(".spr",StringComparison.OrdinalIgnoreCase) || !p.ImageName.EndsWith(".png",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Nome de arquivo inválido.");
            if(!names.Add(p.SprName) || !names.Add("Image/"+p.ImageName)) throw new ArgumentException("Projetos ou imagens duplicados no lote.");
        }
    }
    public static void SaveZip(Gm670Package package,string path) => SaveZipBatch(new[]{package},path);
    public static void SaveZipBatch(IReadOnlyList<Gm670Package> packages,string path)
    { SYGMA.Desktop.Data.SecurityService.Require("Labels",SYGMA.Desktop.Data.SecurityService.Export); 
        ValidateBatch(packages);
        bool created=false;
        try {
            using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write); created=true;
            using var zip=new ZipArchive(file,ZipArchiveMode.Create);
            foreach(var p in packages) { WriteEntry(zip,p.SprName,p.Spr); WriteEntry(zip,"Image/"+p.ImageName,p.Png); }
        } catch { if(created) TryDelete(path); throw; }
    }
    private static void WriteEntry(ZipArchive zip,string name,byte[] bytes)
    {
        using var stream=zip.CreateEntry(name,CompressionLevel.Optimal).Open(); stream.Write(bytes);
    }
    public static void SaveFolder(Gm670Package package,string path) => SaveFolderBatch(new[]{package},path);
    public static void SaveFolderBatch(IReadOnlyList<Gm670Package> packages,string path)
    { SYGMA.Desktop.Data.SecurityService.Require("Labels",SYGMA.Desktop.Data.SecurityService.Export); 
        ValidateBatch(packages);
        string imgDir=Path.Combine(path,"Image");
        var files=packages.SelectMany(p=>new[]{(Path:Path.Combine(imgDir,p.ImageName),Bytes:p.Png),(Path:Path.Combine(path,p.SprName),Bytes:p.Spr)}).ToArray();
        foreach(var f in files) if(File.Exists(f.Path)||Directory.Exists(f.Path)) throw new IOException($"Já existe: {f.Path}. Nenhum arquivo foi substituído.");
        Directory.CreateDirectory(imgDir);
        var created=new List<string>();
        try {
            foreach(var f in files) {
                using var output=new FileStream(f.Path,FileMode.CreateNew,FileAccess.Write);
                created.Add(f.Path); output.Write(f.Bytes);
            }
        } catch { foreach(var file in created.AsEnumerable().Reverse()) TryDelete(file); throw; }
    }
    private static void TryDelete(string file) { try { File.Delete(file); } catch { /* USB removal may prevent cleanup. */ } }
}
