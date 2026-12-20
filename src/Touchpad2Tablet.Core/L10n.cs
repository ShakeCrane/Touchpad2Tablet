using System.Globalization;
using System.Text.Json;

namespace Touchpad2Tablet.Core;

public static class L10n
{
    private static IReadOnlyDictionary<string, string>? _strings;
    public static string Language { get; private set; } = "zh";

    public static string Resolve(string preference, CultureInfo system) =>
        (preference == "auto" ? system.TwoLetterISOLanguageName : preference) switch
        {
            "zh" => "zh",
            "ja" => "ja",
            "ko" => "ko",
            _ => "en"
        };

    // Select once before building any windows or starting capture threads.
    public static void Configure(string preference)
    {
        Language = Resolve(preference, CultureInfo.CurrentUICulture);
        _strings = Language == "zh" ? null : Load(Language);
    }

    internal static Dictionary<string, string> Load(string language)
    {
        using var stream = typeof(L10n).Assembly.GetManifestResourceStream($"Localization.{language}.json")
            ?? throw new InvalidOperationException(language);
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }

    public static string T(string source) =>
        _strings != null && _strings.TryGetValue(source, out var value) ? value : source;

    public static string Preview(string preference, string source)
    {
        var target = Resolve(preference, CultureInfo.CurrentUICulture);
        if (target == Language) return T(source);
        return target == "zh" ? source : Load(target).GetValueOrDefault(source, source);
    }

    public static string F(FormattableString text) =>
        string.Format(CultureInfo.CurrentCulture, T(text.Format), text.GetArguments());
}
