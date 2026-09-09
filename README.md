# Nuri

[![CI](https://github.com/lukewire129/Nuri/actions/workflows/ci.yml/badge.svg)](https://github.com/lukewire129/Nuri/actions/workflows/ci.yml)

**Nuri.WPF** [![NuGet](https://img.shields.io/nuget/v/Nuri.WPF.svg)](https://www.nuget.org/packages/Nuri.WPF/) 
[![NuGet Downloads](https://img.shields.io/nuget/dt/Nuri.WPF.svg)](https://www.nuget.org/packages/Nuri.WPF/)

**Nuri.Avalonia**[![NuGet](https://img.shields.io/nuget/v/Nuri.Avalonia.svg)](https://www.nuget.org/packages/Nuri.Avalonia/) 
[![NuGet Downloads](https://img.shields.io/nuget/dt/Nuri.Avalonia.svg)](https://www.nuget.org/packages/Nuri.Avalonia/)

---

Nuri is a C# MVU UI library. Components describe UI with platform-neutral virtual elements, and renderer adapters materialize those descriptions into native controls.

The recommended renderer paths are WPF through `Nuri.WPF` and Avalonia through `Nuri.Avalonia`. Avalonia applications should keep their host lifecycle and attach Nuri content to an existing window. Duxel on Windows through `Nuri.Duxel.Windows` remains available for renderer testing and experimentation.

The platform-neutral immediate-mode Duxel renderer is packaged as `Nuri.Duxel` and is referenced by the Windows host.

## What Nuri Does

- Component `Render()` methods return virtual UI descriptions, not native WPF controls.
- State changes re-render the dirty component subtree when possible.
- Virtual trees are diffed into patch operations and applied by the renderer.
- Keys preserve row/component identity across list insert, remove, move, and replace.
- Events, values, animation descriptions, routing, and lifecycle hooks live in Core.
- WPF-specific control creation, property mapping, event mapping, and animation materialization stay in `Nuri.WPF`.

## Project Layout

- `src/Nuri`: platform-neutral runtime, DSL, virtual DOM, diffing, patch operations, values, events, routing, and lifecycle hooks.
- `src/Nuri.WPF`: WPF renderer adapter, WPF control registry, WPF property/event mapping, WPF animation materialization, and application host.
- `src/Nuri.WPF.Diagnostics`: WPF runtime inspector package and `UseAttachDevTools()` integration.
- `src/Nuri.Avalonia`: retained-control adapter for Avalonia host applications.
- `src/Nuri.Avalonia.Diagnostics`: Avalonia runtime inspector package and `UseAttachDevTools()` integration.
- `src/Nuri.Duxel/Nuri.Duxel`: Duxel immediate-mode renderer adapter over `Duxel.App`.
- `src/Nuri.Duxel/Nuri.Duxel.Windows`: Windows application/frame integration over `Duxel.Windows.App`.
- `src/Nuri.Duxel/Nuri.Duxel.Diagnostics`: Duxel runtime inspector package and `UseAttachDevTools()` integration.
- `src/Nuri.WPF.PreviewHost` and `src/Nuri.Duxel/Nuri.Duxel.PreviewHost`: out-of-process preview hosts.
- `src/Nuri.Formatter`: conservative C# formatter used by the Visual Studio integration.
- `samples/WPF`: focused WPF samples that exercise concrete behavior.
- `samples/Avalonia`: Avalonia host and renderer integration samples.
- `samples/Duxel`: focused Duxel renderer testing samples.
- `tests/Nuri.Tests`: lightweight Core behavior tests.
- `perf`: performance sanity harnesses.

## Basic WPF App

Start a Nuri WPF app through `NuriApplication`:

```csharp
using Nuri.WPF;

namespace NuriSample;

internal static class Program
{
    private static void Main()
    {
        NuriApplication.Run<CounterComponent>("Nuri Sample", width: 480, height: 320);
    }
}
```

`NuriApplication.Run<TComponent>` uses the current thread when it is already STA. Otherwise it creates and owns a WPF STA application thread, so a Program.cs entry point does not need `[STAThread]` or manual `SetApartmentState` calls. APIs that return native WPF objects, such as `Show` and `Attach`, still need to be called from their owning WPF STA thread.

Create components by inheriting `Component` and returning `IElement` from `Render()`:

```csharp
using Nuri.UI.Dsl;

namespace NuriSample;

public sealed class CounterComponent : Component
{
    public override IElement Render()
    {
        var (count, setCount) = useState(0);

        return Div(
            Button($"Count: {count}", () => setCount(current => current + 1)),
            Button("Reset", () => setCount(_ => 0))
        );
    }
}
```

`useState` setters receive the current stored value. Use `setCount(current => current + 1)` for updates based on existing state, and `_ => value` to assign a specific value.

WPF-familiar factory aliases are available while still producing platform-neutral Nuri elements:

```csharp
Button("Save", Save);
TextBox().OnTextChanged(value => setText(_ => value));
CheckBox("Enabled", value => setEnabled(_ => value));
RadioButton("Option A", value => setSelected(_ => value));
ToggleButton("Pinned", value => setPinned(_ => value));
PasswordBox();
```

## Basic Avalonia App

For Avalonia, create and configure the native application and window in the host, then attach Nuri content to the window:

```csharp
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Nuri.Avalonia;

public sealed class App : Application
{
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
```

`Attach` is the recommended integration path: Avalonia continues to own application startup, window configuration, and application services, while Nuri owns the attached virtual tree and disposes it when the window closes.

WPF supports the same two startup models: use `NuriApplication.Run(...)` for the minimal path or create a `Window` in `App.OnStartup` and call `NuriApplication.Attach(...)` for host-owned configuration. The [Getting Started guide](docs/guides/GETTING_STARTED.md) includes WPF and Avalonia `Attach` examples plus Avalonia window transparency and title-bar customization extensions.

## Basic Duxel Test App

`Nuri.Duxel.Windows` uses the same Core component API but is intended for renderer testing and experimentation rather than as the recommended starting point for a new application.

```csharp
using Nuri.Duxel;

var app = NuriApplication.Create<CounterComponent>(
    title: "Nuri Duxel",
    width: 720,
    height: 480);

app.Run();
```

## Learn Nuri

The detailed guides keep the README focused while documenting the runtime contracts users and coding agents need:

- [Getting Started](docs/guides/GETTING_STARTED.md): renderer selection, first component, keys, DI setup, and component boundaries.
- [Hook Reference](docs/guides/HOOKS.md): state, reducer, refs, memoization, effects, stores, services, navigation, and render-scope guidance.
- [Nuri AI Skill](skills/nuri/SKILL.md): concise AI authoring rules that point back to the full guides.

## Create a New App

Install the Nuri templates once (published with the `Nuri.Templates` package):

```powershell
dotnet new install Nuri.Templates
```

Then scaffold an application or a single component:

```powershell
dotnet new nuri.wpf -n MyApp        # WPF application
dotnet new nuri.avalonia -n MyApp   # Avalonia application
dotnet new nuri-component -n Todo   # component item inside an existing project
```

## Build with an AI Agent

Nuri UI is pure C# with no XAML, which makes it a natural target for coding agents. The repository ships an agent skill (`skills/nuri/`) covering renderer selection, component structure, hook rules, keyed reconciliation, design conventions, and runtime self-diagnosis.

The zero-install path is handing the repository itself to a coding agent: clone it, then ask "build &lt;your app&gt; based on this repository". The agent enters application mode through `AGENTS.md`, auto-loads the bootstrap skill (`.claude/skills/`, `.agents/skills/`, `.opencode/skills/`), and follows [apps/README.md](apps/README.md) to create a project under `apps/` that references the `src/` projects directly, with no NuGet install required. `apps/HelloNuri` is the working seed.

Install it into Claude Code through the bundled plugin marketplace:

```
/plugin marketplace add lukewire129/Nuri
/plugin install nuri@nuri
```

For any agent that supports the SKILL.md standard (Claude Code, Codex, Cursor, and compatible tools):

```powershell
npx skills add lukewire129/Nuri --skill nuri
```

Alternatively, copy the `skills/nuri/` folder into your agent's skills directory (`.claude/skills/`, `.codex/skills/`, and similar).

## Routing

Use `useNavigation` when a component owns local navigation state:

```csharp
var (navigation, navigator) = useNavigation("overview");

return Div(
    Button("Overview", () => navigator.Navigate("overview")),
    Button("Details", () => navigator.Navigate("details")),
    Button("Back", navigator.GoBack),
    Router(navigation,
        Route("overview", () => Text("Overview")),
        Route("details", () => Text("Details")))
);
```

`Navigator` supports:

- `Navigate(route)`: push current route and move to `route`.
- `Replace(route)`: change route without adding history.
- `GoBack()`: return to the previous route when available.
- `CanGoBack`: inspect whether the back stack has entries.

## Layout

Use `Grid(...)` with fluent `.Rows(...)` and `.Columns(...)` for layout:

```csharp
return Grid(
        Header().Row(0).ColumnSpan(2),
        Sidebar().Row(1).Column(0),
        Content().Row(1).Column(1)
    )
    .Rows("Auto,*")
    .Columns(240, Star);
```

Numeric row and column values use pixels. A comma-separated string can combine
pixel values with `Auto`, `*`, and weighted star values such as `2*`.
The explicit `Pixels(240)` form remains available for compatibility.

`Scroll` is a single-content viewport. Put vertical layout and spacing on its one `Column` child:

```csharp
return Grid(Rows(Auto, Star),
    Toolbar().Row(0),
    Div(DivTypes.Scroll,
        Div(rows).Spacing(8))
        .Row(1));
```

## Keys

Use explicit keys for rows and components whose identity must survive reorder, filter, edit, or remove operations:

```csharp
Div(items.Select(item =>
    (IElement)new TodoItemComponent(item).Key(item.Id)
).ToArray());
```

`Name` remains a key fallback for compatibility, but new code should prefer `.Key("...")`.

## Animation

Call `.Transition(...)` after the property setter that should animate:

```csharp
Text("Play")
    .Margin(30, isPlaying ? 0 : 100, 0, 0)
    .Transition(500, EasingValue.CubicInOut);
```

Use `.Transitions("Margin", ...)` only when the animated property needs to be selected explicitly.

## Runtime Diagnostics

Reference the diagnostics package that matches the renderer: `Nuri.WPF.Diagnostics`, `Nuri.Avalonia.Diagnostics`, or `Nuri.Duxel.Diagnostics`. All expose `UseAttachDevTools()`, default to F12, and compile the same platform-neutral inspector UI into the renderer-specific package.

```csharp
var app = NuriApplication.Create<AppComponent>("Nuri App", 940, 620);

#if DEBUG
app.UseAttachDevTools();
#endif

app.Run();
```

Import `Nuri.WPF.Diagnostics` for WPF, `Nuri.Avalonia.Diagnostics` for Avalonia, or `Nuri.Duxel.Diagnostics` for Duxel. The matching samples are `Nuri.WPFDiagnosticsSample` and `Nuri.DuxelDiagnosticsSample`.

## WPF Samples

Run samples with `dotnet run --project ... -c Release`.

```powershell
dotnet run --project "samples\WPF\Nuri.TodoValidationSample\Nuri.TodoValidationSample.csproj" -c Release
dotnet run --project "samples\WPF\Nuri.SettingsPreferencesSample\Nuri.SettingsPreferencesSample.csproj" -c Release
dotnet run --project "samples\WPF\Nuri.ModalDialogSample\Nuri.ModalDialogSample.csproj" -c Release
dotnet run --project "samples\WPF\Nuri.CommandPaletteSample\Nuri.CommandPaletteSample.csproj" -c Release
dotnet run --project "samples\WPF\Nuri.ExplorerTreeSample\Nuri.ExplorerTreeSample.csproj" -c Release
dotnet run --project "samples\WPF\Nuri.VirtualExplorerTreeSample\Nuri.VirtualExplorerTreeSample.csproj" -c Release
dotnet run --project "samples\WPF\Nuri.WPFDiagnosticsSample\Nuri.WPFDiagnosticsSample.csproj" -c Debug
dotnet run --project "samples\WPF\RouterSample\RouterSample.csproj" -c Release
```

Sample coverage:

- `Nuri.TodoValidationSample`: controlled input, list diff, filter, item edit, remove, keyed rows, scroll layout.
- `Nuri.SettingsPreferencesSample`: checkbox, radio, toggle, form grouping, validation.
- `Nuri.ModalDialogSample`: mount/unmount, effect cleanup, overlay layering.
- `Nuri.CommandPaletteSample`: controlled search input, keyboard events, filtered keyed list, selection, command execution.
- `Nuri.ExplorerTreeSample`: recursive keyed components, subtree lifecycle cleanup, rename, add, and delete behavior.
- `Nuri.VirtualExplorerTreeSample`: 10,101 generated tree nodes flattened into a fixed-extent WPF recycling viewport.
- `RouterSample`: router, nested router, `useNavigation`, effects, keyed list behavior.
- `Nuri.WPFDiagnosticsSample`: WPF runtime inspector, hooks, stores, patch counts, console capture, and component highlighting.

## Duxel Samples

```powershell
dotnet run --project "samples\Duxel\Nuri.DuxelSample\Nuri.DuxelSample.csproj" -c Release
dotnet run --project "samples\Duxel\Nuri.DuxelExplorerTreeSample\Nuri.DuxelExplorerTreeSample.csproj" -c Release
dotnet run --project "samples\Duxel\Nuri.DuxelVirtualExplorerTreeSample\Nuri.DuxelVirtualExplorerTreeSample.csproj" -c Release
dotnet run --project "samples\Duxel\Nuri.DuxelDiagnosticsSample\Nuri.DuxelDiagnosticsSample.csproj" -c Debug
```

## Validation

Build the solution after meaningful changes:

```powershell
dotnet build "Nuri.sln" -c Release
```

Run the Core, renderer, and diagnostics tests:

```powershell
dotnet run --project "tests\Nuri.Tests\Nuri.Tests.csproj" -c Release
dotnet run --project "tests\Nuri.RendererTests\Nuri.RendererTests.csproj" -c Release
dotnet run --project "tests\Nuri.DuxelRendererTests\Nuri.DuxelRendererTests.csproj" -c Release
dotnet run --project "tests\Nuri.DevToolsTests\Nuri.DevToolsTests.csproj" -c Release
dotnet run --project "tests\Nuri.DuxelDiagnosticsTests\Nuri.DuxelDiagnosticsTests.csproj" -c Release
dotnet run --project "tests\Nuri.AvaloniaDiagnosticsTests\Nuri.AvaloniaDiagnosticsTests.csproj" -c Release
dotnet run --project "tests\Nuri.FormatterTests\Nuri.FormatterTests.csproj" -c Release
```

Pushes to `main` and pull requests run the same build and test set through the [CI workflow](.github/workflows/ci.yml).

Performance sanity checks:

```powershell
dotnet run --project "perf\Nuri.Performance\Nuri.Performance.csproj" -c Release -- --label after
dotnet run --project "perf\Nuri.WPFPerformance\Nuri.WpfPerformance.csproj" -c Release -- --label after
dotnet run --project "perf\Nuri.DuxelPerformance\Nuri.DuxelPerformance.csproj" -c Release -- --label after
```

Patch count matters, especially for keyed reconciliation and reorder behavior.
