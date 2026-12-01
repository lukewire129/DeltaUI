using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nuri.Skia.Input;
using Nuri.Skia.Rendering;
using Nuri.UI.Controls;
using Nuri.UI.Dsl;
using Nuri.UI.Events;
using Nuri.UI.Values;
using SkiaSharp;

using Nuri.Skia;
using Nuri.Skia.Rendering.Animation;

namespace Nuri.SkiaDemo;

internal static class Program
{
    private static void Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "--snapshot")
        {
            RunSnapshot(args[1]);
            return;
        }

        NuriApplication.Run<DemoComponent>("Nuri.Skia", 800, 1000);
    }

    private const int SnapshotWidth = 800;
    private const int SnapshotHeight = 1500;

    private static void RunSnapshot(string path)
    {
        using var root = NuriApplication.InitializeHeadless(
            new WindowView(new DemoComponent()).WithTitle("Nuri.Skia").WithSize(800, 600).Background("#F3F3F3"), SnapshotWidth, SnapshotHeight);

        var before = RenderAndSave(root, path);

        var button = FindFirstButton(root.RootNode);
        if (button != null)
        {
            var (absX, absY) = AbsolutePosition(button);
            var cx = absX + button.Width / 2;
            var cy = absY + button.Height / 2;
            Console.WriteLine($"clicking button {button.Id} at ({cx},{cy})");
            root.InputRouter.RouteMouseDown(new MouseInputEvent(cx, cy, MouseInputButton.Primary, PointerButtons.Primary, KeyModifiers.None));
            root.InputRouter.RouteMouseUp(new MouseInputEvent(cx, cy, MouseInputButton.Primary, PointerButtons.None, KeyModifiers.None));
        }
        else
        {
            Console.WriteLine("WARNING: no button node found");
        }

        var afterPath = Path.Combine(
            Path.GetDirectoryName(path) ?? ".",
            Path.GetFileNameWithoutExtension(path) + "-clicked" + Path.GetExtension(path));
        var after = RenderAndSave(root, afterPath);

        Console.WriteLine($"snapshot saved path={path} hash={before:X8}");
        Console.WriteLine($"clicked snapshot saved path={afterPath} hash={after:X8}");
        Console.WriteLine($"state-changed={before != after}");
        Console.WriteLine($"count text after: {FindTextContaining(root.RootNode, "Count:")?.Text}");
        Console.WriteLine($"korean-pixels={CountTextPixels(root, "안녕")}");
        Console.WriteLine($"arabic-pixels={CountTextPixels(root, "مرحبا")}");
        Console.WriteLine($"wrap-height={FindTextHeight(root, "랩핑됩니다")}");
        Console.WriteLine($"ellipsis-width={FindTextWidth(root, "말줄임표")}");

        TestTextInput(root);
        TestCheckBox(root);
        TestScrolling(root);
        TestVirtualized(root);
        TestAnimation(root, path);

        Console.WriteLine($"hello-text={FindTextContaining(root.RootNode, "Hello,")?.Text}");
        Console.WriteLine($"subscribed-text={FindTextContaining(root.RootNode, "subscribed=")?.Text}");

        TestIme(root);

        var finalPath = Path.Combine(
            Path.GetDirectoryName(path) ?? ".",
            Path.GetFileNameWithoutExtension(path) + "-final" + Path.GetExtension(path));
        RenderAndSave(root, finalPath);
        Console.WriteLine($"final snapshot saved path={finalPath}");

        SaveTextboxCrop(root, path);
    }

    private static void ClickAt(SkiaRoot root, SkiaNode node)
    {
        EnsureVisible(root, node);
        var (absX, absY) = AbsolutePosition(node);
        var cx = absX + node.Width / 2;
        var cy = absY + node.Height / 2;
        root.InputRouter.RouteMouseDown(new MouseInputEvent(cx, cy, MouseInputButton.Primary, PointerButtons.Primary, KeyModifiers.None));
        root.InputRouter.RouteMouseUp(new MouseInputEvent(cx, cy, MouseInputButton.Primary, PointerButtons.None, KeyModifiers.None));
    }

    private static void EnsureVisible(SkiaRoot root, SkiaNode node)
    {
        var scroll = node.Parent;
        while (scroll != null && !(scroll.ClipToBounds && scroll.ContentHeight > scroll.Height + 1))
            scroll = scroll.Parent;

        if (scroll == null)
            return;

        var (scrollX, scrollY) = AbsolutePosition(scroll);
        var wheelX = scrollX + scroll.Width / 2;
        var wheelY = scrollY + scroll.Height / 2;

        for (var i = 0; i < 40; i++)
        {
            var (_, nodeY) = AbsolutePosition(node);
            var top = nodeY;
            var bottom = nodeY + node.Height;

            if (top >= scrollY && bottom <= scrollY + scroll.Height)
                return;

            var delta = bottom > scrollY + scroll.Height ? -120 : 120;
            root.InputRouter.RouteMouseWheel(new WheelInputEvent(wheelX, wheelY, delta, PointerButtons.None, KeyModifiers.None));
        }
    }

    private static SkiaNode? FindNode(SkiaNode? node, Func<SkiaNode, bool> predicate)
    {
        if (node == null)
            return null;

        if (predicate(node))
            return node;

        foreach (var child in node.Children)
        {
            var found = FindNode(child, predicate);
            if (found != null)
                return found;
        }

        return null;
    }

    private static void TestTextInput(SkiaRoot root)
    {
        var nameBox = FindNode(root.RootNode, n => n.Type == VirtualControlTypes.Input && n.Kind == InputTypes.Text);
        if (nameBox == null)
        {
            Console.WriteLine("textbox-test=NOTFOUND");
            return;
        }

        ClickAt(root, nameBox);
        root.InputRouter.RouteCharInput('X');
        root.InputRouter.RouteCharInput('Y');
        root.InputRouter.RouteCharInput('Z');
        root.InputRouter.RouteKeyDown(new KeyInputEvent(0x08, KeyboardKey.Backspace, KeyModifiers.None, false));
        root.InputRouter.RouteCharInput('a');
        root.InputRouter.RouteCharInput('b');
        var nameAfter = FindNode(root.RootNode, n => n.Type == VirtualControlTypes.Input && n.Kind == InputTypes.Text);
        Console.WriteLine($"textbox-test=edittext:{nameAfter?.EditText} caret:{nameAfter?.CaretIndex} focused:{root.InputRouter.Focus.Focused?.Id == nameAfter?.Id}");
    }

    private static void TestIme(SkiaRoot root)
    {
        var nameBox = FindNode(root.RootNode, n => n.Type == VirtualControlTypes.Input && n.Kind == InputTypes.Text);
        if (nameBox == null)
        {
            Console.WriteLine("ime-test=NOTFOUND");
            return;
        }

        ClickAt(root, nameBox);
        root.InputRouter.RouteImeResult("한글");
        var afterResult = FindNode(root.RootNode, n => n.Type == VirtualControlTypes.Input && n.Kind == InputTypes.Text);
        Console.WriteLine($"ime-test=resultlen:{afterResult?.EditText.Length} caret:{afterResult?.CaretIndex} endswith-hangul:{afterResult?.EditText.EndsWith("한글")}");

        if (afterResult != null)
        {
            var caretBefore = afterResult.GetCaretPixelX();
            root.InputRouter.RouteImeComposition("ㄱ", 1);
            var preview = FindNode(root.RootNode, n => n.Type == VirtualControlTypes.Input && n.Kind == InputTypes.Text);
            Console.WriteLine($"ime-test=compositionlen:{preview?.ImeComposition.Length} cursor:{preview?.ImeCursorPos}");
            Console.WriteLine($"ime-test=caret-before:{caretBefore} caret-with-preview:{preview?.GetCaretPixelX()} moves-right:{(preview?.GetCaretPixelX() ?? 0) > caretBefore}");

            root.InputRouter.RouteImeComposition("ㄱ\0", 1);
            var trimmed = FindNode(root.RootNode, n => n.Type == VirtualControlTypes.Input && n.Kind == InputTypes.Text);
            Console.WriteLine($"ime-test=nulltrim:{trimmed?.ImeComposition.Length == 1}");

            var repro = FindNode(root.RootNode, n => n.Type == VirtualControlTypes.Input && n.Kind == InputTypes.Text);
            if (repro != null)
            {
                repro.EditText = "ㄹ";
                repro.CaretIndex = 1;
                repro.EditSyncedLength = 1;
                repro.ImeComposition = "ㄹ";
                repro.ImeCursorPos = 1;
                repro.CaretVisible = true;
                Console.WriteLine($"ime-test=repro-caret-x:{repro.GetCaretPixelX()}");
            }
        }
    }

    private static void TestAnimation(SkiaRoot root, string path)
    {
        var clock = root.Clock;
        if (clock == null)
        {
            Console.WriteLine("animation-test=NO-CLOCK");
            return;
        }

        var manualTicks = 0L;
        clock.SetTimeProvider(() => manualTicks);

        TestOneAnimation(root, clock, ref manualTicks, "Fade", "Fade box", 4_000_000L, box => $"opacity:{box.Opacity:F2}");
        TestOneAnimation(root, clock, ref manualTicks, "Slide", "Slide box", 4_000_000L, box => $"translateX:{box.TranslateX:F1}");
        TestOneAnimation(root, clock, ref manualTicks, "BG color", "Color box", 4_000_000L, box => $"bg:{box.BackgroundColor}");
        TestOneAnimation(root, clock, ref manualTicks, "Corners", "Corner box", 4_000_000L, box => $"corner:{box.CornerRadius:F1}");
        TestOneAnimation(root, clock, ref manualTicks, "Spin", "Spin box", 6_000_000L, box => $"rotate:{box.Rotation:F1}");
        Console.WriteLine($"animation-test=idle:{!clock.HasRunning}");
        ScanAnimationFrames(root, clock, ref manualTicks);
    }

    private static void ScanAnimationFrames(
        SkiaRoot root,
        Nuri.Skia.Rendering.Animation.SkiaClock clock,
        ref long manualTicks)
    {
        var spinButton = FindNode(root.RootNode,
            n => n.Type == VirtualControlTypes.Input && (n.Text == "Spin" || n.EditText == "Spin"));
        if (spinButton == null)
            return;

        ClickAt(root, spinButton);
        var startTicks = manualTicks;

        var worstBlobs = 0;
        var worstFrame = -1;
        using var surface = new SkiaSurface();
        surface.EnsureSurface(SnapshotWidth, SnapshotHeight);

        for (var frame = 0; frame <= 30; frame++)
        {
            manualTicks = startTicks + frame * 160_000L;
            clock.Tick();

            surface.Clear(SKColors.Magenta);
            if (surface.Canvas != null && root.RootNode != null)
                root.RootNode.Draw(surface.Canvas);
            surface.Flush();

            var blobs = CountUnpaintedBlobs(surface);
            if (blobs > worstBlobs)
            {
                worstBlobs = blobs;
                worstFrame = frame;
            }
        }

        Console.WriteLine($"animation-test=unpainted-worst:{worstBlobs} at frame:{worstFrame}");
    }

    private static int CountUnpaintedBlobs(SkiaSurface surface)
    {
        var blobs = 0;
        for (var y = 0; y < 600; y += 4)
        {
            var run = 0;
            for (var x = 0; x < 800; x += 4)
            {
                var pixel = surface.GetPixel(x, y);
                if (pixel.Red == 255 && pixel.Green == 0 && pixel.Blue == 255)
                {
                    run++;
                    if (run == 12)
                        blobs++;
                }
                else
                {
                    run = 0;
                }
            }
        }

        return blobs;
    }

    private static void TestOneAnimation(
        SkiaRoot root,
        Nuri.Skia.Rendering.Animation.SkiaClock clock,
        ref long manualTicks,
        string buttonLabel,
        string boxLabel,
        long durationTicks,
        Func<SkiaNode, string> describe)
    {
        var button = FindNode(root.RootNode,
            n => n.Type == VirtualControlTypes.Input && (n.Text == buttonLabel || n.EditText == buttonLabel));
        if (button == null)
        {
            Console.WriteLine($"animation-test={buttonLabel}:NOTFOUND");
            return;
        }

        ClickAt(root, button);
        var startTicks = manualTicks;

        var box = FindTextContaining(root.RootNode, boxLabel)?.Parent;
        if (box == null)
        {
            Console.WriteLine($"animation-test={buttonLabel}:NO-BOX");
            return;
        }

        Console.WriteLine($"animation-test={buttonLabel} start:{describe(box)} running:{clock.HasRunning}");
        manualTicks = startTicks + durationTicks / 2;
        clock.Tick();
        Console.WriteLine($"animation-test={buttonLabel} mid:{describe(box)}");
        manualTicks = startTicks + durationTicks + 1_000_000L;
        clock.Tick();
        Console.WriteLine($"animation-test={buttonLabel} end:{describe(box)}");
        manualTicks = startTicks + durationTicks + 1_000_000L;
    }

    private static void TestCheckBox(SkiaRoot root)
    {
        var checkBox = FindNode(root.RootNode, n => n.Type == VirtualControlTypes.Input && n.Kind == InputTypes.Checkbox);
        if (checkBox == null)
        {
            Console.WriteLine("checkbox-test=NOTFOUND");
            return;
        }

        ClickAt(root, checkBox);
        var after = FindNode(root.RootNode, n => n.Type == VirtualControlTypes.Input && n.Kind == InputTypes.Checkbox);
        Console.WriteLine($"checkbox-test=checked:{after?.IsChecked}");

        var toggle = FindNode(root.RootNode, n => n.Type == VirtualControlTypes.Input && n.Kind == InputTypes.Toggle);
        if (toggle == null)
        {
            Console.WriteLine("toggle-test=NOTFOUND");
            return;
        }

        ClickAt(root, toggle);
        var toggleAfter = FindNode(root.RootNode, n => n.Type == VirtualControlTypes.Input && n.Kind == InputTypes.Toggle);
        Console.WriteLine($"toggle-test=checked:{toggleAfter?.IsChecked} width:{toggleAfter?.Width}");
    }

    private static void TestScrolling(SkiaRoot root)
    {
        var scroll = FindNode(root.RootNode, n => n.ClipToBounds && n.VirtualizedSource == null && n.ContentHeight > n.Height + 1);
        if (scroll == null)
        {
            Console.WriteLine("scroll-test=NOTFOUND");
            return;
        }

        var (absX, absY) = AbsolutePosition(scroll);
        for (var i = 0; i < 3; i++)
        {
            root.InputRouter.RouteMouseWheel(new WheelInputEvent(
                absX + scroll.Width / 2, absY + scroll.Height / 2, -120, PointerButtons.None, KeyModifiers.None));
        }

        Console.WriteLine($"scroll-test=offset:{scroll.ScrollY} content:{scroll.ContentHeight} viewport:{scroll.Height}");
    }

    private static void TestVirtualized(SkiaRoot root)
    {
        var list = FindNode(root.RootNode, n => n.VirtualizedSource != null);
        if (list?.VirtualizedSource == null)
        {
            Console.WriteLine("virtualized-test=NOTFOUND");
            return;
        }

        var total = list.VirtualizedSource.Count;
        Console.WriteLine($"virtualized-test=total:{total} realized:{list.RealizedCount} range:{list.RealizedFrom}..{list.RealizedFrom + list.RealizedCount - 1}");

        for (var i = 0; i < 5; i++)
        {
            root.InputRouter.RouteMouseWheel(new WheelInputEvent(
                780, 100, -120, PointerButtons.None, KeyModifiers.None));
        }

        var (absX, absY) = AbsolutePosition(list);
        Console.WriteLine($"virtualized-pos=visible:{absX},{absY} size:{list.Width}x{list.Height}");
        for (var i = 0; i < 10; i++)
        {
            root.InputRouter.RouteMouseWheel(new WheelInputEvent(
                absX + list.Width / 2, absY + list.Height / 2, -120, PointerButtons.None, KeyModifiers.None));
        }

        Console.WriteLine($"virtualized-test-after-wheel=offset:{list.ScrollY} range:{list.RealizedFrom}..{list.RealizedFrom + list.RealizedCount - 1}");
    }

    private static uint RenderAndSave(SkiaRoot root, string path)
    {
        using var surface = new SkiaSurface();
        surface.EnsureSurface(SnapshotWidth, SnapshotHeight);
        surface.Clear(SKColors.White);
        if (surface.Canvas != null && root.RootNode != null)
            root.RootNode.Draw(surface.Canvas);
        surface.Flush();
        surface.SaveToFile(path);

        if (root.RootNode == null)
            return 0;

        uint hash = 2166136261;
        for (var y = 0; y < SnapshotHeight; y += 4)
        {
            for (var x = 0; x < SnapshotWidth; x += 4)
            {
                var pixel = surface.GetPixel(x, y);
                hash ^= pixel.Red;
                hash *= 16777619;
                hash ^= pixel.Green;
                hash *= 16777619;
                hash ^= pixel.Blue;
                hash *= 16777619;
            }
        }

        return hash;
    }

    private static SkiaNode? FindTextContaining(SkiaNode? node, string substring)
    {
        if (node == null)
            return null;

        if (node.Type == VirtualControlTypes.Text && node.Text != null && node.Text.Contains(substring))
            return node;

        foreach (var child in node.Children)
        {
            var found = FindTextContaining(child, substring);
            if (found != null)
                return found;
        }

        return null;
    }

    private static int CountTextPixels(SkiaRoot root, string substring)
    {
        var node = FindTextContaining(root.RootNode, substring);
        if (node == null || root.RootNode == null)
            return -1;

        using var surface = new SkiaSurface();
        surface.EnsureSurface(SnapshotWidth, SnapshotHeight);
        surface.Clear(SKColors.White);
        if (surface.Canvas != null)
            root.RootNode.Draw(surface.Canvas);
        surface.Flush();

        var (absX, absY) = AbsolutePosition(node);
        var background = surface.GetPixel((int)absX, (int)absY);
        var count = 0;
        for (var y = (int)absY; y < absY + node.Height; y += 2)
        {
            for (var x = (int)absX; x < absX + node.Width; x += 2)
            {
                if (surface.GetPixel(x, y) != background)
                    count++;
            }
        }

        return count;
    }

    private static float FindTextHeight(SkiaRoot root, string substring)
    {
        return FindTextContaining(root.RootNode, substring)?.Height ?? -1;
    }

    private static float FindTextWidth(SkiaRoot root, string substring)
    {
        return FindTextContaining(root.RootNode, substring)?.Width ?? -1;
    }

    private static (float X, float Y) AbsolutePosition(SkiaNode node)
    {
        var x = 0f;
        var y = 0f;
        var current = node;
        while (current != null)
        {
            x += current.X;
            y += current.Y;
            current = current.Parent;
        }

        return (x, y);
    }

    private static void SaveTextboxCrop(SkiaRoot root, string path)
    {
        var box = FindNode(root.RootNode, n => n.Type == VirtualControlTypes.Input && n.Kind == InputTypes.Text);
        if (box == null || root.RootNode == null)
            return;

        using var surface = new SkiaSurface();
        surface.EnsureSurface(SnapshotWidth, SnapshotHeight);
        surface.Clear(SKColors.White);
        if (surface.Canvas != null)
            root.RootNode.Draw(surface.Canvas);
        surface.Flush();

        var (absX, absY) = AbsolutePosition(box);
        var crop = new SKRectI(
            Math.Max(0, (int)absX - 8),
            Math.Max(0, (int)absY - 8),
            Math.Min(SnapshotWidth, (int)(absX + box.Width + 8)),
            Math.Min(SnapshotHeight, (int)(absY + box.Height + 8)));

        using var image = surface.Snapshot();
        if (image == null)
            return;

        using var subset = image.Subset(crop);
        using var bitmap = SKBitmap.FromImage(subset);
        using var scaled = bitmap.Resize(
            new SKImageInfo(bitmap.Width * 4, bitmap.Height * 4),
            SKSamplingOptions.Default);
        using var data = scaled.Encode(SKEncodedImageFormat.Png, 100);

        var cropPath = Path.Combine(
            Path.GetDirectoryName(path) ?? ".",
            Path.GetFileNameWithoutExtension(path) + "-crop.png");
        using var stream = File.OpenWrite(cropPath);
        data.SaveTo(stream);
        Console.WriteLine($"crop saved path={cropPath}");
    }

    private static string? FindFirstText(SkiaNode? node)
    {
        if (node == null)
            return null;

        if (node.Type == VirtualControlTypes.Text)
            return node.Text;

        foreach (var child in node.Children)
        {
            var found = FindFirstText(child);
            if (found != null)
                return found;
        }

        return null;
    }

    private static SkiaNode? FindFirstButton(SkiaNode? node)
    {
        if (node == null)
            return null;

        if (node.Type == VirtualControlTypes.Input)
            return node;

        foreach (var child in node.Children)
        {
            var found = FindFirstButton(child);
            if (found != null)
                return found;
        }

        return null;
    }
}

internal sealed class DemoComponent : Component
{
    private static IElement AnimBox(
        string label,
        string background,
        Func<Div, IElement> configure,
        string property,
        int milliseconds,
        EasingValue? easing)
    {
        var box = Column(new IElement[]
            {
                Text(label).FontSize(15).FontColor("#1B1B1B")
            })
            .Width(300)
            .Height(56)
            .Padding(12)
            .Background(background)
            .CornerRadius(6);
        return configure(box).Transitions(property, milliseconds, easing);
    }

    public override IElement Render()
    {
        var (count, setCount) = useState(0);
        var (lastKey, setLastKey) = useState("none");
        var (focused, setFocused) = useState("none");
        var (name, setName) = useState("");
        var (password, setPassword) = useState("");
        var (subscribed, setSubscribed) = useState(false);
        var (darkMode, setDarkMode) = useState(false);
        var (accent, setAccent) = useState(false);
        var (shown, setShown) = useState(true);
        var (slid, setSlid) = useState(false);
        var (round, setRound) = useState(false);
        var (spun, setSpun) = useState(false);

        var scrollRows = new List<IElement>();
        for (var i = 1; i <= 30; i++)
            scrollRows.Add(Text($"Scroll row {i}").FontSize(14).FontColor("#323232"));

        var bigList = Enumerable.Range(0, 10000).Select(i => $"Item {i}").ToList();

        return Scroll(Column(new IElement[]
            {
                Text("Nuri.Skia controls demo")
                    .FontSize(13)
                    .FontColor("#605E5C"),
                Text($"Count: {count}")
                    .FontSize(28)
                    .FontWeight(FontWeightValue.Bold)
                    .FontColor("#1B1B1B"),
                Row(new IElement[]
                    {
                        Button("Increment", () => setCount(current => current + 1)),
                        Button("Decrement", () => setCount(current => current - 1)),
                        Button("Reset", () => setCount(_ => 0))
                    }).Spacing(12),
                Column(new IElement[]
                    {
                        Text("Click here to focus, then press Up / Down / Space / Backspace")
                            .FontSize(15)
                            .FontColor("#0067C0")
                    })
                    .Width(460)
                    .Padding(16)
                    .Background("#FFFFFF")
                    .OnKeyDown(key =>
                    {
                        setLastKey(_ => key.ToString());
                        if (key == KeyboardKey.Up || key == KeyboardKey.Space)
                            setCount(current => current + 1);
                        else if (key == KeyboardKey.Down)
                            setCount(current => current - 1);
                        else if (key == KeyboardKey.Backspace)
                            setCount(_ => 0);
                    })
                    .OnFocus(isFocused => setFocused(_ => isFocused ? "key-panel" : "none"))
                    .OnLoaded(() => Console.WriteLine("[Nuri.Skia] key panel loaded")),
                Grid(
                        Button("G1", () => setCount(current => current + 1)),
                        Button("G2", () => setCount(current => current + 2)),
                        Button("G3", () => setCount(current => current + 3)),
                        Button("G4", () => setCount(current => current + 4))
                    )
                    .Rows("Auto,Auto")
                    .Columns("*,*")
                    .Spacing(8)
                    .AutoFlow(),
                Text($"focus: {focused}   last key: {lastKey}")
                    .FontSize(14)
                    .FontColor("#605E5C"),
                Text("안녕하세요! HarfBuzz shaping으로 그려진 한글입니다")
                    .FontSize(18)
                    .FontColor("#1B1B1B"),
                Text("مرحبا بكم في Nuri Native")
                    .FontSize(18)
                    .FontColor("#1B1B1B"),
                Text("이 문단은 너비가 420으로 제한되어 있어서 자동으로 여러 줄로 랩핑됩니다. 단어 경계에서 줄이 바뀌고, 남은 공간은 다음 줄로 넘어갑니다.")
                    .FontSize(15)
                    .FontColor("#323232")
                    .Width(420)
                    .TextOverflow(TextOverflowValue.Wrap),
                Text("이 텍스트는 300 너비를 넘어가면 말줄임표로 잘립니다. Ellipsis overflow demo text.")
                    .FontSize(15)
                    .FontColor("#323232")
                    .Width(300)
                    .TextOverflow(TextOverflowValue.Ellipsis),
                Row(new IElement[]
                    {
                        TextBox(name, value => setName(_ => value)).Width(220),
                        PasswordBox().Width(220).OnTextChanged(value => setPassword(_ => value))
                    }).Spacing(12),
                Text($"Hello, {name} (pw length: {password.Length})")
                    .FontSize(14)
                    .FontColor("#605E5C"),
                Row(new IElement[]
                    {
                        CheckBox("Subscribe", value => setSubscribed(_ => value)).Checked(subscribed),
                        new Nuri.UI.Dsl.Input(InputTypes.Toggle).OnCheckChanged(value => setDarkMode(_ => value)).Checked(darkMode),
                        Text("Dark mode").FontSize(14).FontColor("#1B1B1B")
                    }).Spacing(12),
                Text($"subscribed={subscribed} dark={darkMode}")
                    .FontSize(14)
                    .FontColor("#605E5C"),
                Scroll(Column(scrollRows.ToArray())).Height(140),
                VirtualizedItems(bigList, item => item, 36, item => Text(item).FontSize(14).FontColor("#1B1B1B"))
                    .Height(200),
                Row(new IElement[]
                    {
                        Button("Fade", () => setShown(current => !current)),
                        Button("Slide", () => setSlid(current => !current)),
                        Button("BG color", () => setAccent(current => !current)),
                        Button("Corners", () => setRound(current => !current)),
                        Button("Spin", () => setSpun(current => !current))
                    }).Spacing(12),
                AnimBox("Fade box", "#C7E0F4",
                    box => box.SetProperty("Opacity", shown ? 1.0 : 0.0),
                    "Opacity", 400, EasingValue.CubicInOut),
                AnimBox("Slide box", "#C9E7CB",
                    box => box.SetProperty("TranslateX", slid ? -120.0 : 0.0),
                    "TranslateX", 400, EasingValue.CubicOut),
                AnimBox("Color box", "#EDEBE9",
                    box => box.Background(accent ? "#0078D4" : "#EDEBE9"),
                    "Background", 400, EasingValue.CubicInOut),
                AnimBox("Corner box", "#FCE8C0",
                    box => box.CornerRadius(round ? 24 : 6),
                    "CornerRadius", 400, EasingValue.CubicInOut),
                AnimBox("Spin box", "#D8CFF0",
                    box => box.SetProperty("Rotate", spun ? 180.0 : 0.0),
                    "Rotate", 600, EasingValue.CubicInOut),
            })
            .Padding(24)
            .Spacing(16)
            .Background("#F3F3F3")).Height(600).Background("#F3F3F3");
    }
}
