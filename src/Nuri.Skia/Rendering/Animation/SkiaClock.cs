using System;
using System.Collections.Generic;
using System.Diagnostics;
using Nuri.Constants;
using Nuri.UI.Values;
using SkiaSharp;

namespace Nuri.Skia.Rendering.Animation
{
    public sealed class SkiaClock
    {
        private enum ValueKind
        {
            Double,
            Color,
            Thickness
        }

        private sealed class Running
        {
            public SkiaNode Node = null!;
            public string PropertyName = string.Empty;
            public ValueKind Kind;
            public double FromDouble;
            public double ToDouble;
            public SKColor FromColor;
            public SKColor ToColor;
            public ThicknessValue FromThickness;
            public ThicknessValue ToThickness;
            public long StartTicks;
            public long DurationTicks;
            public EasingValue? Easing;
            public bool NeedsArrange;
            public float LastX;
            public float LastY;
            public float LastWidth;
            public float LastHeight;
        }

        private readonly List<Running> _running = new();
        private Func<long> _nowTicks = () => DateTime.UtcNow.Ticks;

        public event Action? RunningChanged;

        public Action? TickRendered { get; set; }

        public Action? ArrangeRequested { get; set; }

        public Action<float, float, float, float>? DamageReported { get; set; }

        public bool HasRunning => _running.Count > 0;

        public void SetTimeProvider(Func<long> provider)
        {
            _nowTicks = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        public void Start(SkiaNode node, AnimationValue animation)
        {
            if (node == null || animation == null)
                return;

            if (!TryCreate(node, animation, out var running))
            {
                Debug.WriteLine($"[Nuri.Skia] Cannot animate {animation.PropertyName}; unsupported value.");
                return;
            }

            Cancel(node, animation.PropertyName);
            GetClientRenderBounds(node, out running.LastX, out running.LastY, out running.LastWidth, out running.LastHeight);
            _running.Add(running);
            RunningChanged?.Invoke();
        }

        public void Cancel(SkiaNode node, string propertyName)
        {
            for (var i = _running.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(_running[i].Node, node)
                    && string.Equals(_running[i].PropertyName, propertyName, StringComparison.Ordinal))
                    _running.RemoveAt(i);
            }

            RunningChanged?.Invoke();
        }

        public void CancelSubtree(SkiaNode node)
        {
            if (node == null)
                return;

            for (var i = _running.Count - 1; i >= 0; i--)
            {
                if (IsInSubtree(node, _running[i].Node))
                    _running.RemoveAt(i);
            }

            foreach (var child in node.Children)
                CancelSubtree(child);

            RunningChanged?.Invoke();
        }

        public void Tick()
        {
            if (_running.Count == 0)
                return;

            var now = _nowTicks();
            List<Running>? arrangeAnimations = null;

            for (var i = _running.Count - 1; i >= 0; i--)
            {
                var animation = _running[i];
                var progress = animation.DurationTicks <= 0
                    ? 1
                    : Math.Max(0, Math.Min(1, (double)(now - animation.StartTicks) / animation.DurationTicks));
                var eased = Ease(animation.Easing, progress);
                Apply(animation, eased);
                ReportBounds(animation);

                if (animation.NeedsArrange)
                {
                    arrangeAnimations ??= new List<Running>();
                    arrangeAnimations.Add(animation);
                }

                if (progress >= 1)
                    _running.RemoveAt(i);
            }

            if (arrangeAnimations != null)
            {
                ArrangeRequested?.Invoke();
                foreach (var animation in arrangeAnimations)
                {
                    if (!_running.Contains(animation))
                        continue;

                    ReportBounds(animation);
                }
            }

            TickRendered?.Invoke();
            RunningChanged?.Invoke();
        }

        private void ReportBounds(Running animation)
        {
            GetClientRenderBounds(animation.Node, out var x, out var y, out var w, out var h);
            DamageReported?.Invoke(
                Math.Min(animation.LastX, x),
                Math.Min(animation.LastY, y),
                Math.Max(animation.LastX + animation.LastWidth, x + w) - Math.Min(animation.LastX, x),
                Math.Max(animation.LastY + animation.LastHeight, y + h) - Math.Min(animation.LastY, y));
            animation.LastX = x;
            animation.LastY = y;
            animation.LastWidth = w;
            animation.LastHeight = h;
        }

        private bool TryCreate(SkiaNode node, AnimationValue animation, out Running running)
        {
            running = null!;
            var duration = animation.Duration.Ticks;
            var start = _nowTicks();

            switch (animation.PropertyName)
            {
                case "Opacity":
                case "TranslateX":
                case "TranslateY":
                case "ScaleX":
                case "ScaleY":
                case "Rotate":
                case "CornerRadius":
                    if (!ToDouble(animation.To, out var toDouble))
                        return false;
                    running = new Running
                    {
                        Node = node,
                        PropertyName = animation.PropertyName,
                        Kind = ValueKind.Double,
                        FromDouble = ToDouble(animation.From, out var fromDouble) ? fromDouble : ReadDouble(node, animation.PropertyName),
                        ToDouble = toDouble,
                        StartTicks = start,
                        DurationTicks = Math.Max(0, duration),
                        Easing = animation.Easing
                    };
                    return true;

                case PropertyKeys.Background:
                case PropertyKeys.Foreground:
                    if (!ToColor(animation.To, out var toColor))
                        return false;
                    running = new Running
                    {
                        Node = node,
                        PropertyName = animation.PropertyName,
                        Kind = ValueKind.Color,
                        FromColor = animation.From != null && ToColor(animation.From, out var fromColor)
                            ? fromColor
                            : ReadColor(node, animation.PropertyName),
                        ToColor = toColor,
                        StartTicks = start,
                        DurationTicks = Math.Max(0, duration),
                        Easing = animation.Easing
                    };
                    return true;

                case "Margin":
                case "Padding":
                    if (!ToThickness(animation.To, out var toThickness))
                        return false;
                    running = new Running
                    {
                        Node = node,
                        PropertyName = animation.PropertyName,
                        Kind = ValueKind.Thickness,
                        FromThickness = animation.From != null && ToThickness(animation.From, out var fromThickness)
                            ? fromThickness
                            : node.Padding,
                        ToThickness = toThickness,
                        StartTicks = start,
                        DurationTicks = Math.Max(0, duration),
                        Easing = animation.Easing,
                        NeedsArrange = true
                    };
                    return true;

                default:
                    return false;
            }
        }

        private static void Apply(Running animation, double eased)
        {
            var node = animation.Node;
            switch (animation.Kind)
            {
                case ValueKind.Double:
                    var value = animation.FromDouble + (animation.ToDouble - animation.FromDouble) * eased;
                    WriteDouble(node, animation.PropertyName, (float)value);
                    break;
                case ValueKind.Color:
                    node.SetAnimatedColor(animation.PropertyName, LerpColor(animation.FromColor, animation.ToColor, eased));
                    break;
                case ValueKind.Thickness:
                    node.Padding = LerpThickness(animation.FromThickness, animation.ToThickness, eased);
                    break;
            }
        }

        private static void WriteDouble(SkiaNode node, string propertyName, float value)
        {
            switch (propertyName)
            {
                case "Opacity":
                    node.Opacity = Math.Max(0, Math.Min(1, value));
                    break;
                case "TranslateX":
                    node.TranslateX = value;
                    break;
                case "TranslateY":
                    node.TranslateY = value;
                    break;
                case "ScaleX":
                    node.ScaleX = value;
                    break;
                case "ScaleY":
                    node.ScaleY = value;
                    break;
                case "Rotate":
                    node.Rotation = value;
                    break;
                case "CornerRadius":
                    node.CornerRadius = Math.Max(0, value);
                    break;
            }
        }

        private static double ReadDouble(SkiaNode node, string propertyName)
        {
            return propertyName switch
            {
                "Opacity" => node.Opacity,
                "TranslateX" => node.TranslateX,
                "TranslateY" => node.TranslateY,
                "ScaleX" => node.ScaleX,
                "ScaleY" => node.ScaleY,
                "Rotate" => node.Rotation,
                "CornerRadius" => node.CornerRadius,
                _ => 0
            };
        }

        private static SKColor ReadColor(SkiaNode node, string propertyName)
        {
            return propertyName == PropertyKeys.Foreground ? node.ForegroundColor : node.BackgroundColor;
        }

        private static bool ToDouble(object? value, out double result)
        {
            switch (value)
            {
                case double d:
                    result = d;
                    return true;
                case float f:
                    result = f;
                    return true;
                case int i:
                    result = i;
                    return true;
                case long l:
                    result = l;
                    return true;
                case LengthValue length when length.Unit == LengthUnit.Pixel:
                    result = length.Value;
                    return true;
                case CornerRadiusValue radius:
                    result = (radius.TopLeft + radius.TopRight + radius.BottomRight + radius.BottomLeft) / 4;
                    return true;
                default:
                    result = 0;
                    return false;
            }
        }

        private static bool ToColor(object? value, out SKColor result)
        {
            var color = SkiaProperties.ToSKColor(value);
            if (value is string text && string.IsNullOrEmpty(text))
            {
                result = SKColors.Transparent;
                return false;
            }

            result = color;
            return true;
        }

        private static bool ToThickness(object? value, out ThicknessValue result)
        {
            switch (value)
            {
                case ThicknessValue thickness:
                    result = thickness;
                    return true;
                case double d:
                    result = ThicknessValue.Uniform(d);
                    return true;
                default:
                    result = default;
                    return false;
            }
        }

        private static SKColor LerpColor(SKColor from, SKColor to, double t)
        {
            return new SKColor(
                (byte)(from.Red + (to.Red - from.Red) * t),
                (byte)(from.Green + (to.Green - from.Green) * t),
                (byte)(from.Blue + (to.Blue - from.Blue) * t),
                (byte)(from.Alpha + (to.Alpha - from.Alpha) * t));
        }

        private static ThicknessValue LerpThickness(ThicknessValue from, ThicknessValue to, double t)
        {
            return new ThicknessValue(
                from.Left + (to.Left - from.Left) * t,
                from.Top + (to.Top - from.Top) * t,
                from.Right + (to.Right - from.Right) * t,
                from.Bottom + (to.Bottom - from.Bottom) * t);
        }

        public static void GetClientRenderBounds(SkiaNode node, out float x, out float y, out float width, out float height)
        {
            var halfW = node.Width / 2;
            var halfH = node.Height / 2;
            var radians = node.Rotation * (float)Math.PI / 180;
            var cos = (float)Math.Cos(radians);
            var sin = (float)Math.Sin(radians);

            var minX = float.PositiveInfinity;
            var minY = float.PositiveInfinity;
            var maxX = float.NegativeInfinity;
            var maxY = float.NegativeInfinity;

            for (var corner = 0; corner < 4; corner++)
            {
                var localX = (corner % 2 == 0 ? -halfW : halfW) * node.ScaleX;
                var localY = (corner < 2 ? -halfH : halfH) * node.ScaleY;
                var rotatedX = localX * cos - localY * sin;
                var rotatedY = localX * sin + localY * cos;

                var pointX = node.X + node.TranslateX + halfW + rotatedX;
                var pointY = node.Y + node.TranslateY + halfH + rotatedY;

                if (pointX < minX)
                    minX = pointX;
                if (pointY < minY)
                    minY = pointY;
                if (pointX > maxX)
                    maxX = pointX;
                if (pointY > maxY)
                    maxY = pointY;
            }

            x = minX - 2;
            y = minY - 2;
            width = maxX - minX + 4;
            height = maxY - minY + 4;

            var current = node.Parent;
            while (current != null)
            {
                x += current.X;
                y += current.Y;
                current = current.Parent;
            }
        }

        private static bool IsInSubtree(SkiaNode root, SkiaNode node)
        {
            var current = node;
            while (current != null)
            {
                if (ReferenceEquals(current, root))
                    return true;

                current = current.Parent;
            }

            return false;
        }

        public static double Ease(EasingValue? easing, double t)
        {
            if (easing == null)
                return t;

            return (easing.Kind, easing.Mode) switch
            {
                (EasingKind.Cubic, EasingModeValue.In) => t * t * t,
                (EasingKind.Cubic, EasingModeValue.Out) => 1 - Math.Pow(1 - t, 3),
                (EasingKind.Cubic, EasingModeValue.InOut) => t < 0.5
                    ? 4 * t * t * t
                    : 1 - Math.Pow(-2 * t + 2, 3) / 2,
                _ => t
            };
        }
    }
}
