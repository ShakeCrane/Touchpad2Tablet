using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Touchpad2Tablet.Core;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class LocalizationTests
{
    [Theory]
    [InlineData("zh-CN", "zh")]
    [InlineData("zh-TW", "zh")]
    [InlineData("ja-JP", "ja")]
    [InlineData("ko-KR", "ko")]
    [InlineData("en-GB", "en")]
    [InlineData("fr-FR", "en")]
    public void WindowsLanguageAndManualChoice(string culture, string expected)
    {
        var system = CultureInfo.GetCultureInfo(culture);
        Assert.Equal(expected, L10n.Resolve("auto", system));
        foreach (var code in new[] { "en", "zh", "ja", "ko" })
            Assert.Equal(code, L10n.Resolve(code, system));
    }

    [Fact]
    public void EmbeddedCatalogsHaveMatchingFormatsAndCompleteLabels()
    {
        static string[] Slots(string s) =>
            Regex.Matches(s, @"\{\d+[^}]*\}").Select(m => m.Value).Order().ToArray();

        var en = L10n.Load("en");
        Assert.True(en.Count >= 670);
        foreach (var language in new[] { "en", "ja", "ko" })
        {
            var catalog = L10n.Load(language);
            Assert.Equal(catalog["跟随系统"], L10n.Preview(language, "跟随系统"));
            Assert.Equal(en.Keys.Order(), catalog.Keys.Order());
            foreach (var (source, translation) in catalog)
            {
                Assert.False(string.IsNullOrWhiteSpace(translation), source);
                Assert.Equal(Slots(source), Slots(translation));
                Assert.Equal(CompositeFormat.Parse(source).MinimumArgumentCount,
                    CompositeFormat.Parse(translation).MinimumArgumentCount);
            }
        }

        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, "src")))
            root = root.Parent;
        Assert.NotNull(root);
        foreach (var project in new[] { "Touchpad2Tablet.App", "Touchpad2Tablet.Core" })
        {
            var folder = Path.Combine(root.FullName, "src", project);
            foreach (var file in Directory.EnumerateFiles(folder, "*.xaml"))
            {
                foreach (var attr in XDocument.Load(file).Descendants().Attributes())
                    if (attr.Value.StartsWith("{loc:Tr '", StringComparison.Ordinal))
                        Assert.Contains(attr.Value[9..^2], en.Keys);
            }
            foreach (var file in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
            {
                foreach (Match match in Regex.Matches(File.ReadAllText(file), "L10n\\.T\\(\"((?:[^\"\\\\]|\\\\.)*)\"\\)"))
                    Assert.Contains(Regex.Unescape(match.Groups[1].Value), en.Keys);

                // Each F call uses one interpolated literal. Preserve alignment and format suffixes.
                foreach (Match match in Regex.Matches(File.ReadAllText(file), "L10n\\.F\\(\\$\"((?:[^\"\\\\]|\\\\.)*)\"\\)"))
                {
                    var slot = 0;
                    var key = Regex.Replace(Regex.Unescape(match.Groups[1].Value), @"\{[^}:,]+([:,][^}]*)?\}",
                        m => "{" + slot++ + m.Groups[1].Value + "}");
                    Assert.Contains(key, en.Keys);
                }
            }
        }
    }
}
