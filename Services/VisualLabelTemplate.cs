using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SYGMA.Desktop.Services;

public sealed class VisualLabelElement
{
    public string Kind { get; set; } = "Texto";
    public string Value { get; set; } = "Texto";
    public double X { get; set; } = 20;
    public double Y { get; set; } = 20;
    public double Width { get; set; } = 200;
    public double Height { get; set; } = 50;
    public string Font { get; set; } = "Arial";
    public double Size { get; set; } = 36;
    public bool Bold { get; set; } = true;
    public string? ImageData { get; set; }
    public override string ToString() => $"{Kind} — {(Kind == "Imagem" ? "Logotipo" : Value)}";
    public VisualLabelElement Copy() => (VisualLabelElement)MemberwiseClone();
}

public sealed class VisualLabelTemplate
{
    public int Version { get; set; } = 1;
    public List<VisualLabelElement> Elements { get; set; } = [];
    public static VisualLabelTemplate Default() => new() { Elements = [
        new() { Kind="Moldura", Value="Borda", X=5,Y=5,Width=1206,Height=298,Size=3 },
        new() { Value="{Marca}",X=24,Y=12,Width=430,Height=92,Size=82 },
        new() { Value="{Linha}",X=460,Y=26,Width=420,Height=70,Size=46 },
        new() { Kind="Moldura",Value="Tratamento",X=905,Y=20,Width=285,Height=68,Size=3 },
        new() { Value="{Tratamento}",X=918,Y=30,Width=260,Height=48,Size=38 },
        new() { Value="Index {Indice}",X=45,Y=108,Width=340,Height=55,Size=42 },
        new() { Value="{Medida}",X=440,Y=108,Width=230,Height=55,Size=42 },
        new() { Value="Ø {Diametro} mm",X=740,Y=108,Width=440,Height=55,Size=40 },
        new() { Kind="Código de barras",Value="{Codigo}",X=25,Y=171,Width=535,Height=112,Size=26 },
        new() { Value="Base",X=655,Y=166,Width=190,Height=38,Size=29 },
        new() { Value="{Base}",X=615,Y=208,Width=235,Height=78,Size=66 },
        new() { Value="ADD",X=925,Y=166,Width=165,Height=38,Size=29 },
        new() { Value="{ADD} {Lado}",X=870,Y=208,Width=265,Height=78,Size=65 }
    ] };
    public static VisualLabelTemplate Load(string path)
    {
        if (new FileInfo(path).Length > 12_000_000) throw new ArgumentException("Modelo muito grande.");
        var t=JsonSerializer.Deserialize<VisualLabelTemplate>(File.ReadAllText(path)) ?? throw new ArgumentException("Modelo inválido.");
        Validate(t); return t;
    }
    public void Save(string path)
    {
        Validate(this);
        File.WriteAllText(path,JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));
    }
    public static void Validate(VisualLabelTemplate t)
    {
        if(t.Version!=1 || t.Elements is null || t.Elements.Count>80) throw new ArgumentException("Versão ou quantidade de elementos inválida (máximo 80).");
        foreach(var e in t.Elements) ValidateElement(e);
    }
    public static void ValidateElement(VisualLabelElement e)
    {
        if(e is null || e.Kind is not ("Texto" or "Código de barras" or "Imagem" or "Moldura" or "Retângulo") || e.Value is null || e.Value.Length>300 || e.Font is null || e.Font.Length>100 ||
            new[]{e.X,e.Y,e.Width,e.Height,e.Size}.Any(v=>!double.IsFinite(v)) || e.X<0 || e.Y<0 || e.Width<8 || e.Height<8 || e.X+e.Width>1216 || e.Y+e.Height>308 || e.Size<1 || e.Size>200)
            throw new ArgumentException("Elemento fora dos limites da etiqueta ou propriedades inválidas.");
        // Keep the lower right region free for the printer's native MMyy overlay.
        if(e.Kind!="Moldura" && e.X+e.Width>1140 && e.Y+e.Height>185) throw new ArgumentException("Reserve a faixa inferior direita para a data automática da GM670.");
        if(e.Kind=="Imagem" && (string.IsNullOrEmpty(e.ImageData) || e.ImageData.Length>4_000_000)) throw new ArgumentException("Imagem ausente ou muito grande.");
    }
    public static string Resolve(string value, OpticalLabel l)
    {
        foreach(var pair in new Dictionary<string,string>{["Marca"]=l.Brand,["Linha"]=l.Line,["Tratamento"]=l.Treatment,["Indice"]=l.Index,["Diametro"]=l.Diameter,["Medida"]=l.Thickness,["Base"]=l.Base,["ADD"]=l.Addition,["Lado"]=l.Side,["Codigo"]=l.Barcode})
            value=value.Replace("{"+pair.Key+"}",pair.Value,StringComparison.Ordinal);
        return value;
    }
    public BitmapSource Render(OpticalLabel l)
    {
        Validate(this);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White,null,new Rect(0,0,1216,308));
            foreach(var e in Elements)
            {
                var r=new Rect(e.X,e.Y,e.Width,e.Height);
                var text=Resolve(e.Value,l);
                switch(e.Kind)
                {
                    case "Moldura": dc.DrawRoundedRectangle(null,new Pen(Brushes.Black,Math.Min(12,e.Size)),r,10,10); break;
                    case "Retângulo": dc.DrawRectangle(Brushes.Black,null,r); break;
                    case "Imagem":
                        using(var ms=new MemoryStream(Convert.FromBase64String(e.ImageData!)))
                        {
                            var frame=BitmapFrame.Create(ms,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                            double s=Math.Min(r.Width/frame.PixelWidth,r.Height/frame.PixelHeight);
                            dc.DrawImage(frame,new Rect(r.X+(r.Width-frame.PixelWidth*s)/2,r.Y+(r.Height-frame.PixelHeight*s)/2,frame.PixelWidth*s,frame.PixelHeight*s));
                        }
                        break;
                    case "Código de barras": OpticalLabelRenderer.DrawBarcode(dc,text,r,e.Size); break;
                    default:
                        if(string.IsNullOrEmpty(text)) break;
                        var ft=new FormattedText(text,CultureInfo.GetCultureInfo("pt-BR"),FlowDirection.LeftToRight,new Typeface(new FontFamily(e.Font),FontStyles.Normal,e.Bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal),e.Size,Brushes.Black,1.0);
                        double size=e.Size;
                        while((ft.WidthIncludingTrailingWhitespace>r.Width || ft.Height>r.Height) && size>8) { size--; ft.SetFontSize(size); }
                        if(ft.WidthIncludingTrailingWhitespace>r.Width || ft.Height>r.Height) throw new ArgumentException($"Texto não cabe: {e.Value}");
                        dc.DrawText(ft,new Point(r.X,r.Y)); break;
                }
            }
        }
        var bitmap=new RenderTargetBitmap(1216,308,96,96,PixelFormats.Pbgra32); bitmap.Render(visual); bitmap.Freeze(); return bitmap;
    }
}
