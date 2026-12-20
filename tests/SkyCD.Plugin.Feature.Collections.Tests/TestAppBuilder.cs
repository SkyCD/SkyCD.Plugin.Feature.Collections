using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Themes.Simple;
using SkyCD.UI.Styles;

[assembly: AvaloniaTestApplication(typeof(SkyCD.Plugin.Feature.Collections.Tests.TestAppBuilder))]
namespace SkyCD.Plugin.Feature.Collections.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TestApplication>().UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    private sealed class TestApplication : Application
    {
        public override void Initialize()
        {
            Styles.Add(new SimpleTheme());
            Styles.Add(new SkyCdComponentStyles());
        }
    }
}
