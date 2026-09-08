# Nuri Troubleshooting and Self-Diagnosis

Follow this loop before changing code when runtime behavior is wrong: blank or stale UI, duplicated or lost state, unexpected re-renders, or slow interaction.

## 1. Reproduce With Diagnostics Enabled

Diagnostics are enabled automatically when DevTools is attached (`UseAttachDevTools()`). To enable them without the inspector UI, call:

```csharp
using Nuri.Runtime.Diagnostics;

NuriDiagnostics.Enable();
```

Then read the structured runtime state programmatically:

```csharp
RuntimeSnapshot snapshot = NuriDiagnostics.GetSnapshot();
```

`RuntimeSnapshot` contains:

- `Roots`: every registered application root with its component tree (`ComponentSnapshot`), `PatchBatchCount`, `PatchCount`, and last patch counts by operation type.
- `Stores`: registered stores, current value summaries, and subscriptions.
- `RecentLogs`: the ring buffer of `RuntimeLogEntry` values (each entry carries `Kind`, `RootId`, `ComponentId`, `Message`, and source type/file/member/line).
- `VirtualizedItems`: item and realized counts per virtualized host.

Renderer diagnostics packages (`Nuri.WPF.Diagnostics`, `Nuri.Avalonia.Diagnostics`) add the F12 inspector window over the same data.

## 2. Read the Log Kinds

| `RuntimeLogKind` | Meaning | Typical action |
|---|---|---|
| `DuplicateKey` | two siblings share a `.Key(...)` value | make keys unique among siblings; state will otherwise merge/reset unpredictably |
| `UnsupportedProperty` | a property in the virtual tree has no renderer mapping | check the property name and the installed package version; remove or replace the property |
| `UnsupportedEvent` | an event has no renderer materialization | use a supported event factory for the renderer |
| `FullRebuild` | the committed tree was replaced instead of patched | usually missing or unstable keys, or component identity changing every render |
| `SubtreeRebuild` | a subtree was rebuilt | expected after structural changes; investigate only when it repeats per interaction |
| `ComponentInvalidated` | a component was scheduled for re-render | verify the invalidation reason matches the state you changed |
| `ComponentRendered` / `ComponentUnmounted` | lifecycle markers | use to confirm mount/unmount expectations and effect cleanup |
| `StoreChanged` | a store set occurred | check which subscribers were invalidated |
| `AppLog` / `Console` | application and captured console output | read exceptions and own trace output here |

## 3. Common Agent Mistakes

| Symptom | Cause | Fix |
|---|---|---|
| State resets when list reorders/filters | missing `.Key(...)` on dynamic children | add stable sibling-unique keys |
| Two rows show the same state / key warning logged | duplicate keys | use a unique id per item, not the index, when items move |
| Hook values cross-wired after adding an `if` | hooks called conditionally or order changed between renders | call all hooks unconditionally in the same order; branch inside the returned tree instead |
| Callback uses an old value | stale closure over state | use `useLatest` + the `Update` pattern, or the functional setter `set(current => ...)` |
| UI does not update after mutating an object | same reference passed to the setter | produce a new value (`record with { ... }`, new array) |
| Every keystroke re-renders the whole window | fast-changing state lives too high in the tree | move it into the smallest component that renders it |
| Blank window, no errors | component threw during first render, or the root was never attached | check `Console`/`AppLog` entries; verify `Run`/`Show`/`Attach` was called on the correct thread |
| `UnauthorizedAccessException` / thread errors in WPF | renderer API called off the WPF STA thread | call `Show`/`Attach` from the UI thread; `Run` handles threading itself |
| Service resolves to null | `NuriServices.UseServiceProvider` not called before first render | configure DI before `Run`/`Show`/`Attach` |
| Animation does not run | `.Transition(...)` not chained after the animating property setter, or property unsupported by renderer | chain `.Transition(ms, easing)` after the setter; check `UnsupportedProperty` logs |

## 4. Version Drift

The skill documents the current `main` API. If a factory or modifier fails to compile against an installed NuGet package, the package is older than the documentation: check the package version, prefer the documented newer API after upgrading, or fall back to `Div(...)`-based composition that exists in older versions.

## 5. Verify the Fix

1. `dotnet build -c Release` passes.
2. Re-run the scenario; confirm the symptom is gone.
3. Re-check the snapshot: no new `DuplicateKey`/`Unsupported*` entries, and interactions produce patches (`PatchCount` grows) instead of repeated `FullRebuild` entries.
