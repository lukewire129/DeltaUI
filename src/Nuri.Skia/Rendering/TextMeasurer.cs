using Nuri.Skia.Rendering.Text;
using Nuri.UI.Values;
using SkiaSharp;

namespace Nuri.Skia.Rendering
{
    internal static class TextMeasurer
    {
        public static (float Width, float Height) Measure(string? text, float fontSize, SKFontStyleWeight weight)
        {
            return Measure(text, fontSize, weight, null, double.PositiveInfinity, TextOverflowKind.Clip);
        }

        public static (float Width, float Height) Measure(
            string? text,
            float fontSize,
            SKFontStyleWeight weight,
            string? family,
            double maxWidth,
            TextOverflowKind overflow)
        {
            if (string.IsNullOrEmpty(text))
                return (0, 0);

            var block = TextLayout.Layout(
                text,
                new FontSpec(family, fontSize, weight),
                (float)maxWidth,
                overflow);
            return (block.Width, block.Height);
        }
    }
}
