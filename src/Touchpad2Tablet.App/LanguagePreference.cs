global using Touchpad2Tablet.Core;
using System.IO;
using System.Windows;
using System.Windows.Markup;

namespace Touchpad2Tablet.App;

public sealed class TrExtension(string text) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) => L10n.T(text);
}

internal static class LanguagePreference
{
    private static string FileName => Path.Combine(SettingsStore.DirectoryPath, "language.txt");
    public static string Current { get; private set; } = "auto";
    public static bool Restart { get; private set; }

    public static void Initialize()
    {
        try
        {
            var code = File.Exists(FileName) ? File.ReadAllText(FileName).Trim() : "auto";
            if (code is "zh" or "en" or "ja" or "ko")
                Current = code;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        L10n.Configure(Current);
    }

    public static void Save(string code)
    {
        Directory.CreateDirectory(SettingsStore.DirectoryPath);
        File.WriteAllText(FileName, code);
        Restart = true;
    }
}

public partial class MainWindow
{
    private void ChangeLanguage(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (LanguagePicker.SelectedValue is not string code || code == LanguagePreference.Current)
            return;

        if (_preparingTablet || _preparingPen || _tabletInstallPending)
        {
            LanguagePicker.SelectedValue = LanguagePreference.Current;
            System.Windows.MessageBox.Show(this, L10n.T("请等待 Windows 授权提示和驱动检查完成。"));
            return;
        }

        if (System.Windows.MessageBox.Show(this, L10n.Preview(code, "切换语言需要重启应用，正在进行的定位会中断。现在重启？"),
            "Touchpad 2 Tablet", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
        {
            try
            {
                LanguagePreference.Save(code);
                _allowExit = true;
                Close();
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                System.Windows.MessageBox.Show(this, L10n.T("无法保存语言设置。"));
            }
        }
        LanguagePicker.SelectedValue = LanguagePreference.Current;
    }
}
