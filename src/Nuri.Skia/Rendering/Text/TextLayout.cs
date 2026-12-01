using System;
using System.Collections.Generic;
using Nuri.UI.Values;
using SkiaSharp;

namespace Nuri.Skia.Rendering.Text
{
    public enum TextAlignment
    {
        Start,
        Center,
        End
    }

    internal readonly struct FontSpec
    {
        public FontSpec(string? family, float size, SKFontStyleWeight weight)
        {
            Family = family;
            Size = size;
            Weight = weight;
        }

        public string? Family { get; }

        public float Size { get; }

        public SKFontStyleWeight Weight { get; }
    }

    internal sealed class TextLine
    {
        public TextLine(ShapedRun run, int glyphStart, int glyphCount, float width)
        {
            Run = run;
            GlyphStart = glyphStart;
            GlyphCount = glyphCount;
            Width = width;
        }

        public ShapedRun Run { get; }

        public int GlyphStart { get; }

        public int GlyphCount { get; }

        public float Width { get; }
    }

    internal sealed class TextBlock
    {
        public TextBlock(List<TextLine> lines, float width, float ascent, float lineHeight)
        {
            Lines = lines;
            Width = width;
            Ascent = ascent;
            LineHeight = lineHeight;
        }

        public List<TextLine> Lines { get; }

        public float Width { get; }

        public float Height => Lines.Count * LineHeight;

        public float Ascent { get; }

        public float LineHeight { get; }
    }

    internal static class TextLayout
    {
        private const string Ellipsis = "\u2026";

        public static TextBlock Layout(
            string? text,
            FontSpec spec,
            float maxWidth,
            TextOverflowKind overflow)
        {
            var (ascent, lineHeight) = FontManager.GetLineMetrics(spec.Family, spec.Size, spec.Weight);
            var lines = new List<TextLine>();
            var blockWidth = 0f;

            if (string.IsNullOrEmpty(text))
                return new TextBlock(lines, 0, ascent, lineHeight);

            var paragraphs = text.Split('\n');
            foreach (var paragraph in paragraphs)
            {
                if (overflow == TextOverflowKind.Wrap && !float.IsInfinity(maxWidth))
                    LayoutWrapped(paragraph, spec, maxWidth, lines, ref blockWidth);
                else
                    LayoutSingle(paragraph, spec, maxWidth, overflow, lines, ref blockWidth);
            }

            return new TextBlock(lines, blockWidth, ascent, lineHeight);
        }

        public static float AlignOffset(TextAlignment alignment, float contentWidth, float lineWidth)
        {
            return alignment switch
            {
                TextAlignment.Center => (contentWidth - lineWidth) / 2,
                TextAlignment.End => contentWidth - lineWidth,
                _ => 0
            };
        }

        private static void LayoutSingle(
            string paragraph,
            FontSpec spec,
            float maxWidth,
            TextOverflowKind overflow,
            List<TextLine> lines,
            ref float blockWidth)
        {
            if (paragraph.Length == 0)
            {
                lines.Add(new TextLine(EmptyRun(), 0, 0, 0));
                return;
            }

            var run = TextShaper.Shape(paragraph, spec.Family, spec.Size, spec.Weight);
            if (run.Width <= maxWidth || float.IsInfinity(maxWidth))
            {
                lines.Add(new TextLine(run, 0, run.Count, run.Width));
                blockWidth = Math.Max(blockWidth, run.Width);
                return;
            }

            if (overflow == TextOverflowKind.Ellipsis)
            {
                var ellipsis = TextShaper.Shape(Ellipsis, spec.Family, spec.Size, spec.Weight);
                var keepWidth = Math.Max(0, maxWidth - ellipsis.Width);
                var keep = 0;
                var width = 0f;
                while (keep < run.Count && width + run.Advances[keep] <= keepWidth)
                {
                    width += run.Advances[keep];
                    keep++;
                }

                var merged = MergePrefix(run, keep, ellipsis);
                lines.Add(new TextLine(merged, 0, merged.Count, width + ellipsis.Width));
                blockWidth = Math.Max(blockWidth, width + ellipsis.Width);
                return;
            }

            lines.Add(new TextLine(run, 0, run.Count, run.Width));
            blockWidth = Math.Max(blockWidth, run.Width);
        }

        private static void LayoutWrapped(
            string paragraph,
            FontSpec spec,
            float maxWidth,
            List<TextLine> lines,
            ref float blockWidth)
        {
            if (paragraph.Length == 0)
            {
                lines.Add(new TextLine(EmptyRun(), 0, 0, 0));
                return;
            }

            var run = TextShaper.Shape(paragraph, spec.Family, spec.Size, spec.Weight);
            var isSpace = FindSpaces(paragraph, run);

            var lineStart = SkipSpaces(isSpace, 0);
            var lineWidth = 0f;
            var lastBreak = -1;
            var lastBreakWidth = 0f;

            for (var i = lineStart; i < run.Count; i++)
            {
                if (lineWidth + run.Advances[i] > maxWidth && i > lineStart)
                {
                    if (lastBreak >= lineStart)
                    {
                        EmitLine(run, lineStart, lastBreak, lastBreakWidth, lines, ref blockWidth);
                        lineStart = SkipSpaces(isSpace, lastBreak + 1);
                        i = lineStart - 1;
                    }
                    else
                    {
                        EmitLine(run, lineStart, i - 1, lineWidth, lines, ref blockWidth);
                        lineStart = i;
                        i = lineStart - 1;
                    }

                    lineWidth = 0;
                    lastBreak = -1;
                    lastBreakWidth = 0;
                    continue;
                }

                lineWidth += run.Advances[i];
                if (isSpace[i])
                {
                    lastBreak = i;
                    lastBreakWidth = lineWidth;
                }
            }

            EmitLine(run, lineStart, run.Count - 1, lineWidth, lines, ref blockWidth);
        }

        private static void EmitLine(
            ShapedRun run,
            int start,
            int endInclusive,
            float width,
            List<TextLine> lines,
            ref float blockWidth)
        {
            if (endInclusive < start)
            {
                lines.Add(new TextLine(EmptyRun(), 0, 0, 0));
                return;
            }

            lines.Add(new TextLine(run, start, endInclusive - start + 1, width));
            blockWidth = Math.Max(blockWidth, width);
        }

        private static bool[] FindSpaces(string paragraph, ShapedRun run)
        {
            var isSpace = new bool[run.Count];
            for (var i = 0; i < run.Count; i++)
            {
                var cluster = run.Clusters[i];
                if (cluster < paragraph.Length && (paragraph[(int)cluster] == ' ' || paragraph[(int)cluster] == '\t'))
                    isSpace[i] = true;
            }

            return isSpace;
        }

        private static int SkipSpaces(bool[] isSpace, int start)
        {
            while (start < isSpace.Length && isSpace[start])
                start++;
            return start;
        }

        private static readonly ShapedRun Empty = new ShapedRun(
            Array.Empty<uint>(), Array.Empty<float>(), Array.Empty<float>(), Array.Empty<float>(),
            Array.Empty<uint>(), Array.Empty<string>(), Array.Empty<int>(), 0, false);

        private static ShapedRun EmptyRun()
        {
            return Empty;
        }

        private static ShapedRun MergePrefix(ShapedRun run, int keep, ShapedRun suffix)
        {
            var total = keep + suffix.Count;
            var glyphs = new uint[total];
            var advances = new float[total];
            var xOffsets = new float[total];
            var yOffsets = new float[total];
            var clusters = new uint[total];
            var fontIndices = new int[total];

            var fonts = new List<string>(run.Fonts);
            var suffixRemap = new int[suffix.Fonts.Length];
            for (var i = 0; i < suffix.Fonts.Length; i++)
            {
                var existing = fonts.IndexOf(suffix.Fonts[i]);
                if (existing < 0)
                {
                    existing = fonts.Count;
                    fonts.Add(suffix.Fonts[i]);
                }

                suffixRemap[i] = existing;
            }

            Array.Copy(run.Glyphs, 0, glyphs, 0, keep);
            Array.Copy(run.Advances, 0, advances, 0, keep);
            Array.Copy(run.XOffsets, 0, xOffsets, 0, keep);
            Array.Copy(run.YOffsets, 0, yOffsets, 0, keep);
            Array.Copy(run.Clusters, 0, clusters, 0, keep);
            Array.Copy(run.FontIndices, 0, fontIndices, 0, keep);

            Array.Copy(suffix.Glyphs, 0, glyphs, keep, suffix.Count);
            Array.Copy(suffix.Advances, 0, advances, keep, suffix.Count);
            Array.Copy(suffix.XOffsets, 0, xOffsets, keep, suffix.Count);
            Array.Copy(suffix.YOffsets, 0, yOffsets, keep, suffix.Count);

            var suffixCluster = keep > 0 ? clusters[keep - 1] : 0;
            for (var i = 0; i < suffix.Count; i++)
            {
                clusters[keep + i] = suffixCluster;
                fontIndices[keep + i] = suffixRemap[suffix.FontIndices[i]];
            }

            var width = 0f;
            for (var i = 0; i < total; i++)
                width += advances[i];

            return new ShapedRun(glyphs, advances, xOffsets, yOffsets, clusters, fonts.ToArray(), fontIndices, width, run.IsRightToLeft);
        }
    }
}
