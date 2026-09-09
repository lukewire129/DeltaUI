# Nuri Design and Formatting Conventions

Apply these conventions to every Nuri UI so generated apps look consistent. Do not invent arbitrary hex colors.

## Color API Mapping

| Target | Fluent API |
|---|---|
| Text color | `.FontColor("#hex")` |
| Container/element background | `.Background("#hex")` |
| Border color | `.Brush("#hex")` |
| Border thickness | `.Thickness(1)` or `.Thickness(left, top, right, bottom)` |
| Corner radius | `.CornerRadius(8)` (Div elements) |

There is no `.Foreground(...)`, `.Color(...)`, or `.Border(...)` in the DSL; colors are plain hex strings, `ColorValue`, or `BrushValue`. `.Brush(...)` applies a default thickness when none is set.

## Color Palettes

### Dark theme

| Role | Hex | Usage |
|------|-----|-------|
| Deep background | `#0B1120` / `#0F172A` | Root background |
| Surface | `#111827` | Card, panel |
| Surface alt | `#1E293B` | Secondary panel, sidebar |
| Border | `#334155` | Panel borders |
| Border subtle | `#475569` | Dividers |
| Primary text | `#F8FAFC` | Headings |
| Secondary text | `#94A3B8` | Muted text |
| Tertiary text | `#CBD5E1` | Labels |
| Muted text | `#64748B` | Hints, disabled |
| Accent blue | `#2563EB` | Active buttons |
| Accent blue dark | `#1D4ED8` | Button brush |
| Selected bg | `#DBEAFE` | Selected items |
| Success | `#047857` / `#86EFAC` | Positive state |
| Error | `#BE123C` | Error state |

### Light theme

| Role | Hex | Usage |
|------|-----|-------|
| Canvas | `#F3F4F6` / `#F8FAFC` | Page background |
| Surface | `#FFFFFF` | Card background |
| Primary text | `#111827` | Headings |
| Secondary text | `#6B7280` | Body text |
| Muted text | `#64748B` | Hints |
| Border | `#E5E7EB` | Card borders |
| Accent blue | `#2563EB` | Active/selected |
| Selected bg | `#DBEAFE` | Selected row |
| Error | `#BE123C` | Error state |

### Centralized palette (recommended for larger apps)

```csharp
internal static class Palette
{
    public const string Canvas = "#0F172A";
    public const string Surface = "#111827";
    public const string SurfaceAlt = "#1E293B";
    public const string Border = "#334155";
    public const string TextPrimary = "#F8FAFC";
    public const string TextSecondary = "#94A3B8";
    public const string TextMuted = "#64748B";
    public const string Accent = "#2563EB";
    public const string AccentDark = "#1D4ED8";
    public const string Error = "#BE123C";
}
```

## Spacing, Fonts, Radius

- Spacing scale (multiples of 4): `4, 8, 12, 14, 16, 18, 20, 24, 32`.
- Font sizes: `11, 12, 13, 14, 15, 18, 20, 22, 26, 30`.
- Corner radius: `8, 10, 12, 14, 16, 18`.

## Formatting

Full rules: [FORMATTING.md](https://github.com/lukewire129/Nuri/blob/main/docs/guides/FORMATTING.md)

### Good

```csharp
public override IElement Render()
{
    var (count, setCount) = useState(0);

    return
        Div(
            Text("Counter")
                .FontSize(22)
                .FontWeight(FontWeightValue.Bold),
            Grid(
                Button("-", () => setCount(c => c - 1)).Column(0),
                Text(count.ToString()).Column(1),
                Button("+", () => setCount(c => c + 1)).Column(2)
            )
            .Columns(Pixels(60), Star, Pixels(60))
        )
        .Padding(24)
        .Background("#0f172a");
}
```

### Bad

```csharp
public override IElement Render()
{
    var (count, setCount) = useState(0);
    return Div(Text("Counter").FontSize(22).FontWeight(FontWeightValue.Bold), Grid(Button("-", () => setCount(c => c - 1)).Column(0), Text(count.ToString()).Column(1), Button("+", () => setCount(c => c + 1)).Column(2)).Columns(Pixels(60), Star, Pixels(60))).Padding(24).Background("#0f172a");
}
```

### Key rules

- `return` on its own line; indent the expression by 4 spaces.
- Container children (`Div`, `Grid`, `Column`, `Row`, `Stack`, `Panel`, `Scroll`) one per line.
- Container fluent calls at the closing-paren indentation.
- Control fluent calls indented 4 spaces under their receiver.
- One blank line between hooks, local functions, and the return expression.
- File-scoped namespace; record types at the bottom of the file.

## Component Decomposition

- Keep `Render()` under ~150 lines. Decompose into `private static IElement` helpers when it grows.
- Keep helper method parameters under 7. Use a record parameter object when more are needed.
- Extract repeated UI patterns into reusable static methods.

## Pre-Finish Checklist

- [ ] `Render()` follows the component structure template (hooks, functions, return order).
- [ ] `return` is on its own line with 4-space indentation.
- [ ] Container children are one per line.
- [ ] Hooks are called unconditionally in the same order on every render.
- [ ] `.Key(...)` is used for dynamic list children.
- [ ] Fast-changing state is in the smallest component that needs it.
- [ ] `useLatest` + `Update` pattern is used for complex state mutations.
- [ ] Colors come from the palettes above (not arbitrary hex values).
- [ ] `Render()` is under ~150 lines; large UIs are decomposed into static helpers.
- [ ] Helper methods have 7 or fewer parameters.
- [ ] Record types are at the bottom of the file.
- [ ] File-scoped namespace is used.
- [ ] The app builds with `dotnet build -c Release` and the changed behavior was exercised.
