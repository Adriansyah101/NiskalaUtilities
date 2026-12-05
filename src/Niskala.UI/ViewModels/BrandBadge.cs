using System.Globalization;
using Niskala.Cleaner.Rules;
using Niskala.Repair.Drivers;
using Niskala.UI.Services;
using Windows.UI;

namespace Niskala.UI.ViewModels;

public sealed class BrandBadge
{
    public const string AllGpusGlyph = "";

    private const int HexDigits = 6;

    private static readonly Dictionary<string, (string Monogram, string Accent)> Browsers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["brave"] = ("Br", "#E8451F"),
        ["edge"] = ("Ed", "#0C59A4"),
        ["chrome"] = ("Ch", "#1A73E8"),
        ["firefox"] = ("Ff", "#E25920"),
        ["opera"] = ("Op", "#D6142A"),
        ["opera-gx"] = ("Gx", "#C8143F"),
        ["vivaldi"] = ("Vv", "#D93434"),
        ["librewolf"] = ("Lw", "#0077CC"),
    };

    private static readonly string[] Fallback = ["#4F46E5", "#0369A1", "#0F766E", "#B45309", "#BE185D"];

    private BrandBadge(string monogram, string glyph, string accent)
    {
        Monogram = monogram;
        Glyph = glyph;
        AccentHex = accent;
        Accent = ParseColor(accent);
    }

    public string Monogram { get; }

    public string Glyph { get; }

    public string AccentHex { get; }

    public Color Accent { get; }

    public bool IsMonogram => Monogram.Length > 0;

    public static BrandBadge ForBrowser(BrowserDefinition browser)
    {
        ArgumentNullException.ThrowIfNull(browser);
        return Browsers.TryGetValue(browser.Id, out (string Monogram, string Accent) known)
            ? new BrandBadge(known.Monogram, string.Empty, known.Accent)
            : new BrandBadge(MonogramOf(browser.Name), string.Empty, Fallback[StableIndex(browser.Id, Fallback.Length)]);
    }

    public static BrandBadge ForVendor(VendorChoice choice) => choice switch
    {
        VendorChoice.Nvidia => new BrandBadge("Nv", string.Empty, "#76B900"),
        VendorChoice.Amd => new BrandBadge("Am", string.Empty, "#E4002B"),
        VendorChoice.Intel => new BrandBadge("In", string.Empty, "#0068B5"),
        VendorChoice.Qualcomm => new BrandBadge("Qc", string.Empty, "#3253DC"),
        _ => new BrandBadge(string.Empty, AllGpusGlyph, "#475569"),
    };

    public static BrandBadge ForSection(RuleSection section) => new(string.Empty, Strings.SectionGlyph(section), SectionAccent(section));

    public static string SectionAccent(RuleSection section) => section switch
    {
        RuleSection.TemporaryAndCaches => "#2563EB",
        RuleSection.CrashesAndReports => "#C2410C",
        RuleSection.UpdateAndDelivery => "#15803D",
        RuleSection.Logs => "#7C3AED",
        _ => "#0E7490",
    };

    public static string MonogramOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        string word = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(w => w.Any(char.IsLetterOrDigit)) ?? string.Empty;
        char[] letters = [.. word.Where(char.IsLetterOrDigit).Take(2)];
        return letters.Length switch
        {
            0 => "?",
            1 => char.ToUpperInvariant(letters[0]).ToString(),
            _ => string.Concat(char.ToUpperInvariant(letters[0]), char.ToLowerInvariant(letters[1])),
        };
    }

    public static Color ParseColor(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);
        string digits = hex.TrimStart('#');
        if (digits.Length != HexDigits || !uint.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
        {
            throw new FormatException($"{hex} is not a #RRGGBB colour.");
        }

        return new Color { A = byte.MaxValue, R = (byte)(rgb >> 16), G = (byte)(rgb >> 8), B = (byte)rgb };
    }

    private static int StableIndex(string text, int length)
    {
        int sum = 0;
        foreach (char c in text)
        {
            sum = unchecked((sum * 31) + c);
        }

        return (int)((uint)sum % (uint)length);
    }
}
