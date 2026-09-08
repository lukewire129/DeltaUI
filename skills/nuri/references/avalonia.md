# Nuri Avalonia Renderer Reference

Read this file only when the application targets Avalonia. Packages: `Avalonia` (11.3.x), `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, and `Nuri.Avalonia` (pulls in the `Nuri` core package). Optional diagnostics: `Nuri.Avalonia.Diagnostics`.

Target framework: `net8.0` or later. Cross-platform.

## Recommended Startup: Host-Owned Window (`Attach`)

The Avalonia host owns application startup, window configuration, and services. Nuri attaches a virtual root to an existing window and disposes it when the window closes.

```csharp
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Nuri.Avalonia;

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
                Title = "My App",
                Width = 720,
                Height = 480
            };

            NuriApplication.Attach(window, new AppComponent());
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
```

Entry point:

```csharp
using Avalonia;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args) =>
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
```

`NuriApplication.Attach(window, rootElement)` accepts any `IElement` (components are elements) and has an `includeInDiagnostics` overload; roots are registered in diagnostics by default.

## Alternative Startup: Builder (`Create` + `Run`)

For a minimal app without a hand-written Avalonia `Application` class:

```csharp
using Nuri.Avalonia;

NuriApplication.Run<AppComponent>(args, "My App", width: 720, height: 480);
```

`Create<TComponent>(args, title, width, height)` returns a `NuriApplicationBuilder<TComponent>` when configuration is needed before `Run()`.

## Diagnostics (DevTools)

Add `Nuri.Avalonia.Diagnostics`. On a builder, attach the F12 inspector (default key):

```csharp
using Nuri.Avalonia.Diagnostics;

var builder = NuriApplication.Create<AppComponent>(args, "My App");

#if DEBUG
builder.UseAttachDevTools();
#endif

builder.Run();
```

For host-owned applications, open the inspector programmatically with `AvaloniaDevTools.OpenInspector()` while the Avalonia `Application` is running. `Attach` registers roots in diagnostics by default.

## Window Customization Extensions

`Nuri.Avalonia.WindowExtensions` provides fluent helpers applied to the host `Window` before `Attach`:

```csharp
var window = new Window { Title = "My App", Width = 720, Height = 480 }
    .WithTransparentBackground()
    .ExtendClientAreaIntoTitleBar()
    .WithTitleBarHeight(36)
    .WithSystemDecorations(SystemDecorations.None)
    .WithResize();
```

Also available: `WithChromeHints(...)`, `WithTopmost(...)`, `WithTaskbarVisibility(...)`, `WithWindowState(...)`, `WithMinimumSize(...)`, `WithMaximumSize(...)`. Transparency and chrome behavior vary by OS and compositor; test every supported platform.

## Dependency Injection

Same Core contract as WPF: configure `NuriServices.UseServiceProvider(provider)` once before the first render; `useService<T>()` resolves during `Render()`. Use `Store<T>` or `useEffect` for observable service state.

## Native Control Islands (Escape Hatch)

`Native<Control>` adopts an existing Avalonia control: `mount` runs once and may return cleanup, `render` projects Nuri state after each committed render. Islands are leaves and are not portable to WPF. Use a stable `.Key(...)` when an island can move among siblings.

## Verification

```powershell
dotnet build -c Release
dotnet run -c Release    # exercise the changed behavior
```
