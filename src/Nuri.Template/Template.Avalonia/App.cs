using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Nuri.Avalonia;
using Template.Avalonia.Components;

namespace Template.Avalonia;

public sealed class App : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new Window
            {
                Title = "Nuri Avalonia",
                Width = 720,
                Height = 480
            };

            NuriApplication.Attach(window, new CounterComponent());
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
