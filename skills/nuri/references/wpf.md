# Nuri WPF Renderer Reference

Read this file only when the application targets WPF. Package: `Nuri.WPF` (pulls in the `Nuri` core package). Optional diagnostics: `Nuri.WPF.Diagnostics`.

Target frameworks: `net6.0-windows` through `net9.0-windows`. Windows only.

## Startup Model 1: Minimal (`Run`)

For a small app with no host-owned window setup. Usable from a plain `Program.cs`; no `[STAThread]` or manual `SetApartmentState` needed. `Run` uses the current thread when it is already STA and otherwise creates and owns a WPF STA application thread.

```csharp
using Nuri.WPF;

namespace MyApp;

internal static class Program
{
    private static void Main()
    {
        NuriApplication.Run<AppComponent>("My App", width: 720, height: 480);
    }
}
```

## Startup Model 2: Builder with DevTools (`Create` + `Show`)

`Create` returns a `NuriApplicationBuilder<TComponent>`. The `UseAttachDevTools()` extension comes from the `Nuri.WPF.Diagnostics` package and defaults to F12.

```csharp
using System.Windows;
using Nuri.WPF;
using Nuri.WPF.Diagnostics;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var application = new Application();

        var app = NuriApplication.Create<AppComponent>("My App", width: 940, height: 620);

#if DEBUG
        app.UseAttachDevTools();
#endif

        application.MainWindow = app.Show();
        application.Run();
    }
}
```

## Startup Model 3: Host-Owned Window (`Attach`)

Use `Attach` when the app already has a WPF `Application`/`Window` (existing apps, custom startup, services). Call it on the WPF STA thread that owns the window.

```csharp
using System.Windows;
using Nuri.WPF;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var window = new Window
        {
            Title = "My App",
            Width = 720,
            Height = 480
        };

        NuriApplication.Attach(window, new AppComponent());
        window.Show();
    }
}
```

## Dependency Injection

Nuri consumes an `IServiceProvider`; it does not create the container. Configure once before the first render; `useService<T>()` resolves from it during `Render()`.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Nuri.Runtime;

var services = new ServiceCollection();
services.AddSingleton<ITodoService, TodoService>();

NuriServices.UseServiceProvider(services.BuildServiceProvider());
NuriApplication.Run<AppComponent>("Todo");
```

Service state does not automatically invalidate components. Expose observable state through `Store<T>` or subscribe in `useEffect`.

## WPF-Familiar Factory Aliases

These produce platform-neutral Nuri elements (safe inside components):

```csharp
Button("Save", Save);
TextBox().OnTextChanged(value => setText(_ => value));
CheckBox("Enabled", value => setEnabled(_ => value));
RadioButton("Option A", value => setSelected(_ => value));
ToggleButton("Pinned", value => setPinned(_ => value));
PasswordBox();
```

## Native Control Islands (Escape Hatch)

To adopt an existing WPF control that Nuri does not materialize, use `Native<FrameworkElement>`. `mount` runs once and may return an unmount cleanup; `render` runs after mount and after each committed Nuri render, projecting Nuri state into the native control. Islands are leaves: Nuri does not reconcile their internals or map their events. Use a stable `.Key(...)` when an island can move among siblings. Islands are not portable to Avalonia.

## Multi-Window

Each `Window` gets its own root through `NuriApplication.Attach(window, component)`. Share state across windows with `Store<T>`; per-window state stays in components. Roots are disposed automatically when the window closes.

## Verification

```powershell
dotnet build -c Release
dotnet run -c Release    # exercise the changed behavior; press F12 in DEBUG builds with DevTools attached
```
