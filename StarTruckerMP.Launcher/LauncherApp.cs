using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using StarTruckerMP.Launcher.Localization;
using StarTruckerMP.Launcher.Services;
using StarTruckerMP.Launcher.UI;

namespace StarTruckerMP.Launcher;

internal sealed class LauncherApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;

        // Fluent paints checks, selection and focus rings from these keys. Left alone they
        // are the stock violet accent, which contradicts the amber cockpit palette.
        Resources["SystemAccentColor"] = LauncherTheme.AmberColor;
        Resources["SystemAccentColorLight1"] = Color.Parse("#FFB45B");
        Resources["SystemAccentColorLight2"] = Color.Parse("#FFC77E");
        Resources["SystemAccentColorLight3"] = Color.Parse("#FFD9A2");
        Resources["SystemAccentColorDark1"] = Color.Parse("#D98C2A");
        Resources["SystemAccentColorDark2"] = Color.Parse("#B8741F");
        Resources["SystemAccentColorDark3"] = Color.Parse("#8F5815");
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // Buttons and inputs are created in field initializers, which run before the window
        // constructor, so the language has to be selected before the window is built.
        var migrated = SettingsStore.MigrateLegacySettings();
        var settings = new SettingsStore().Load();
        Strings.Set(Strings.Parse(settings.Language));

        if (migrated)
            new LauncherLogger().Log(Strings.SettingsMigrated);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();

        base.OnFrameworkInitializationCompleted();
    }
}
