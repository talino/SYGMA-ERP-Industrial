using System.Globalization;
using System.Windows.Data;

namespace SYGMA.Desktop;

// Presentation boundary only. Persisted dates remain ISO (yyyy-MM-dd).
public static class BrazilianDate
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    public const string Format = "dd/MM/yyyy";

    public static string Display(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        // Preserve any stored time and timezone without changing the instant.
        if (value.Length >= 10 &&
            (value.Length == 10 || value[10] == ' ' || value[10] == 'T') &&
            DateTime.TryParseExact(value[..10], "yyyy-MM-dd", Invariant, DateTimeStyles.None, out var date))
        {
            string suffix = value.Length == 10 ? "" : " " + value[11..];
            return date.ToString(Format, Invariant) + suffix;
        }
        return value; // Preserve unexpected legacy values for investigation.
    }

    public static string ToIso(string? input, bool optional = false)
    {
        string text = (input ?? "").Trim();
        if (optional && text.Length == 0) return "";
        if (!DateTime.TryParseExact(text, Format, Invariant, DateTimeStyles.None, out var date))
            throw new InvalidOperationException("Informe uma data válida no formato DD/MM/AAAA (ex.: 05/12/2026).");
        return date.ToString("yyyy-MM-dd", Invariant);
    }

    public static string Today() => DateTime.Today.ToString(Format, Invariant);
}

public sealed class BrazilianDateConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is DateTime date ? date.ToString(BrazilianDate.Format, CultureInfo.InvariantCulture) : BrazilianDate.Display(value as string);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException("Conversor exclusivo de exibição.");
}
