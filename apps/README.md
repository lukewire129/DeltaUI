# Building Applications From This Repository

This folder is the workspace for applications built on top of a Nuri clone. It is the entry point for tasks like "build a todo solution based on this repository", for both humans and coding agents.

For the component and hook authoring rules, read [`skills/nuri/SKILL.md`](../skills/nuri/SKILL.md) and the renderer reference it selects. This file only covers the repository-based project setup.

## Rules

1. Create each application as its own project under `apps/<AppName>/`.
2. Reference the renderer projects directly with `ProjectReference`. Do not use NuGet packages inside this repository; project references always match the current source.
3. Do not modify anything under `src/`, `docs/`, `tests/`, or `samples/` while building an application. If the app exposes a library bug or gap, stop and report it instead of patching the library as a side effect.
4. Do not add application projects to `Nuri.sln`. They build standalone.
5. Components stay platform-neutral: no `System.Windows.*` or `Avalonia.*` types inside component classes. Renderer types appear only in the application host (startup) code, and only through the `Nuri.WPF` / `Nuri.Avalonia` host APIs.

## Reference Paths

| Target | ProjectReference | App TargetFramework |
|---|---|---|
| WPF app | `src/Nuri.WPF/Nuri.WPF.csproj` | `net8.0-windows` or `net9.0-windows`, `UseWPF=true` |
| WPF DevTools | `src/Nuri.WPF.Diagnostics/Nuri.WPF.Diagnostics.csproj` | same as above |
| Avalonia app | `src/Nuri.Avalonia/Nuri.Avalonia.csproj` (+ `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent` 11.3.x packages) | `net8.0` |
| Avalonia DevTools | `src/Nuri.Avalonia.Diagnostics/Nuri.Avalonia.Diagnostics.csproj` | same as above |

`Nuri.WPF` and `Nuri.Avalonia` reference Core (`src/Nuri/Nuri.csproj`) transitively; never reference Core alone for a UI app.

## Minimal WPF Application

See [`HelloNuri/`](HelloNuri/) for the complete working seed. The whole app is three files:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net9.0-windows</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <UseWPF>true</UseWPF>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\Nuri.WPF\Nuri.WPF.csproj" />
  </ItemGroup>
</Project>
```

```csharp
using Nuri.WPF;

internal static class Program
{
    private static void Main()
    {
        NuriApplication.Run<AppComponent>("My App", width: 720, height: 480);
    }
}
```

No XAML files, no `[STAThread]` (the host manages the STA thread), no ViewModel. For Avalonia startup, window customization, and diagnostics wiring, read `skills/nuri/references/avalonia.md` and `skills/nuri/references/wpf.md`.

## Build and Run

```powershell
dotnet build apps/<AppName> -c Release
dotnet run --project apps/<AppName> -c Release
```

## Pattern Anchors

Imitate these samples for common scenarios (they build against the same source):

- Forms, keyed lists, filtering: `samples/WPF/Nuri.TodoValidationSample`
- Keyboard-driven interaction: `samples/WPF/Nuri.CommandPaletteSample`
- Recursive keyed trees: `samples/WPF/Nuri.ExplorerTreeSample`
- Routing and navigation: `samples/WPF/RouterSample`
- Cross-renderer parity (WPF/Avalonia/Duxel): `samples/Avalonia/Nuri.AnimatedDashboardSample`

## Finished Applications

`HelloNuri` is the tracked seed and CI smoke project. Other apps under `apps/` are working artifacts of their own tasks: keep them, move them to their own repository, or delete them as the task requires.
