using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SYGMA.Desktop.Services;

public sealed record OpticalLabel(string Brand, string Line, string Treatment, string Index,
    string Diameter, string Thickness, string Base, string Addition, string Side, string Barcode);

public static class OpticalLabelRenderer
{
    public const int Width = 1216;
    public const int Height = 308;
    // ISO/IEC 15417 Code 128: width sequences for symbol values 0–106.
    private static readonly string[] Patterns = [
        "212222",
        "222122",
        "222221",
        "121223",
        "121322",
        "131222",
        "122213",
        "122312",
        "132212",
        "221213",
        "221312",
        "231212",
        "112232",
        "122132",
        "122231",
        "113222",
        "123122",
        "123221",
        "223211",
        "221132",
        "221231",
        "213212",
        "223112",
        "312131",
        "311222",
        "321122",
        "321221",
        "312212",
        "322112",
        "322211",
        "212123",
        "212321",
        "232121",
        "111323",
        "131123",
        "131321",
        "112313",
        "132113",
        "132311",
        "211313",
        "231113",
        "231311",
        "112133",
        "112331",
        "132131",
        "113123",
        "113321",
        "133121",
        "313121",
        "211331",
        "231131",
        "213113",
        "213311",
        "213131",
        "311123",
        "311321",
        "331121",
        "312113",
        "312311",
        "332111",
        "314111",
        "221411",
        "431111",
        "111224",
        "111422",
        "121124",
        "121421",
        "141122",
        "141221",
        "112214",
        "112412",
        "122114",
        "122411",
        "142112",
        "142211",
        "241211",
        "221114",
        "413111",
        "241112",
        "134111",
        "111242",
        "121142",
        "121241",
        "114212",
        "124112",
        "124211",
        "411212",
        "421112",
        "421211",
        "212141",
        "214121",
        "412121",
        "111143",
        "111341",
        "131141",
        "114113",
        "114311",
        "411113",
        "411311",
        "113141",
        "114131",
        "311141",
        "411131",
        "211412",
        "211214",
        "211232",
        "2331112"
    ];
    public static int[] EncodeCode128B(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 24 || value.Any(c => c < 32 || c > 126))
            throw new ArgumentException("Código de barras: informe de 1 a 24 caracteres ASCII imprimíveis.");
        List<int> codes = [104];
        int sum = 104;
        for (int i=0; i<value.Length; i++)
        {
            int code = value[i]-32;
            codes.Add(code);
            sum += code*(i+1);
        }
        codes.Add(sum%103); codes.Add(106);
        return codes.ToArray();
    }
    public static BitmapSource Render(OpticalLabel l)
    {
        if (string.IsNullOrWhiteSpace(l.Line)) throw new ArgumentException("Informe a linha da lente.");
        int[] codes=EncodeCode128B(l.Barcode);
        DrawingVisual visual = new();
        using (DrawingContext dc=visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White,null,new Rect(0,0,Width,Height));
            dc.DrawRoundedRectangle(null,new Pen(Brushes.Black,4),new Rect(5,5,1206,298),12,12);
            Text(dc,l.Brand,20,13,68,460,true);
            Text(dc,l.Line,490,35,44,410,true);
            dc.DrawRoundedRectangle(Brushes.Black,null,new Rect(914,15,218,56),6,6);
            Text(dc,l.Treatment,924,23,31,198,true,Brushes.White);
            Text(dc,$"Index {l.Index}",22,125,28,215);
            Text(dc,l.Thickness,245,125,28,205);
            Text(dc,$"Ø {l.Diameter} mm",460,125,28,285);
            dc.DrawLine(new Pen(Brushes.Black,3),new Point(770,122),new Point(770,288));
            Text(dc,$"Base {l.Base}",790,122,34,330,true);
            Text(dc,"ADD",790,176,25,330);
            Text(dc,$"{l.Addition}  {l.Side}",790,209,57,330,true);
            int modules=codes.Sum(c=>Patterns[c].Sum(w=>w-'0'));
            int unit=Math.Min(5, 700/(modules+20));
            if(unit<2) throw new ArgumentException("Código longo demais para este modelo.");
            int x=25+(700-(modules+20)*unit)/2+10*unit;
            foreach(int c in codes)
            {
                bool bar=true;
                foreach(char w in Patterns[c])
                {
                    int width=(w-'0')*unit;
                    if(bar) dc.DrawRectangle(Brushes.Black,null,new Rect(x,171,width,78));
                    x+=width; bar=!bar;
                }
            }
            Text(dc,l.Barcode,25,255,27,700,true,null,TextAlignment.Center);
        }
        RenderTargetBitmap bitmap=new(Width,Height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual); bitmap.Freeze(); return bitmap;
    }
    public static void DrawBarcode(DrawingContext dc,string value,Rect area,double textSize)
    {
        int[] codes=EncodeCode128B(value);
        int modules=codes.Sum(c=>Patterns[c].Sum(w=>w-'0'));
        int unit=(int)Math.Floor(area.Width/(modules+20));
        if(unit<2 || area.Height<65) throw new ArgumentException("Amplie a área do código de barras (mínimo 2 px por módulo e 65 px de altura).");
        double caption=Math.Min(textSize,area.Height/3);
        double barHeight=Math.Floor(area.Height-caption*1.5);
        if(barHeight<35) throw new ArgumentException("Altura insuficiente para código de barras.");
        dc.DrawRectangle(Brushes.White,null,area);
        double x=Math.Round(area.X+(area.Width-(modules+20)*unit)/2)+10*unit;
        foreach(int c in codes)
        {
            bool bar=true;
            foreach(char w in Patterns[c])
            {
                int width=(w-'0')*unit;
                if(bar) dc.DrawRectangle(Brushes.Black,null,new Rect(x,Math.Round(area.Y),width,barHeight));
                x+=width; bar=!bar;
            }
        }
        Text(dc,value,area.X,area.Y+barHeight,caption,area.Width,true,null,TextAlignment.Center);
    }
    private static void Text(DrawingContext dc,string text,double x,double y,double size,double width,
        bool bold=false,Brush? color=null,TextAlignment align=TextAlignment.Left)
    {
        FormattedText ft=new(text??"",CultureInfo.GetCultureInfo("pt-BR"),FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Arial"),FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal),
            size,color??Brushes.Black,1.0);
        while(ft.WidthIncludingTrailingWhitespace>width && size>10) { size--; ft.SetFontSize(size); }
        if(ft.WidthIncludingTrailingWhitespace>width) throw new ArgumentException("Texto longo demais para a etiqueta.");
        dc.DrawText(ft,new Point(align==TextAlignment.Center ? x+(width-ft.Width)/2 : x,y));
    }
}
