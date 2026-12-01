using System;
using System.Collections.Generic;
using HarfBuzzSharp;
using SkiaSharp;

namespace Nuri.Skia.Rendering.Text
{
    internal sealed class ShapedRun
    {
        public ShapedRun(
            uint[] glyphs,
            float[] advances,
            float[] xOffsets,
            float[] yOffsets,
            uint[] clusters,
            string[] fonts,
            int[] fontIndices,
            float width,
            bool isRightToLeft)
        {
            Glyphs = glyphs;
            Advances = advances;
            XOffsets = xOffsets;
            YOffsets = yOffsets;
            Clusters = clusters;
            Fonts = fonts;
            FontIndices = fontIndices;
            Width = width;
            IsRightToLeft = isRightToLeft;
        }

        public uint[] Glyphs { get; }

        public float[] Advances { get; }

        public float[] XOffsets { get; }

        public float[] YOffsets { get; }

        public uint[] Clusters { get; }

        public string[] Fonts { get; }

        public int[] FontIndices { get; }

        public float Width { get; }

        public bool IsRightToLeft { get; }

        public int Count => Glyphs.Length;
    }

    internal static class TextShaper
    {
        private const int MaxCacheEntries = 512;
        private static readonly object SyncRoot = new object();
        private static readonly Dictionary<string, ShapedRun> Cache = new(StringComparer.Ordinal);

        public static ShapedRun Shape(string text, string? family, float size, SKFontStyleWeight weight)
        {
            var key = $"{family ?? FontManager.DefaultFamily}|{(int)weight}|{size}|{text}";
            lock (SyncRoot)
            {
                if (Cache.TryGetValue(key, out var cached))
                    return cached;
            }

            var shaped = ShapeCore(text, family, size, weight);

            lock (SyncRoot)
            {
                if (Cache.Count >= MaxCacheEntries)
                    Cache.Clear();
                Cache[key] = shaped;
            }

            return shaped;
        }

        private static ShapedRun ShapeCore(string text, string? family, float size, SKFontStyleWeight weight)
        {
            var emptyFonts = Array.Empty<string>();
            if (string.IsNullOrEmpty(text))
                return new ShapedRun(
                    Array.Empty<uint>(), Array.Empty<float>(), Array.Empty<float>(),
                    Array.Empty<float>(), Array.Empty<uint>(), emptyFonts, Array.Empty<int>(), 0, false);

            var chain = FontManager.ResolveChain(family);
            var groups = SplitGroups(text, chain, weight);

            var glyphs = new List<uint>();
            var advances = new List<float>();
            var xOffsets = new List<float>();
            var yOffsets = new List<float>();
            var clusters = new List<uint>();
            var fontIndices = new List<int>();
            var fonts = new List<string>();
            var width = 0f;
            var hasRtl = false;

            foreach (var group in groups)
            {
                var substring = text.Substring(group.Start, group.Length);
                using var font = FontManager.CreateHarfBuzzFont(group.Family, weight, size);
                using var buffer = new HarfBuzzSharp.Buffer();
                buffer.AddUtf16(substring);
                buffer.GuessSegmentProperties();
                buffer.Direction = group.IsRightToLeft ? Direction.RightToLeft : Direction.LeftToRight;
                font.Shape(buffer, Array.Empty<Feature>());

                var infos = buffer.GlyphInfos;
                var positions = buffer.GlyphPositions;
                var count = Math.Min(infos.Length, positions.Length);

                var fontIndex = fonts.IndexOf(group.Family);
                if (fontIndex < 0)
                {
                    fontIndex = fonts.Count;
                    fonts.Add(group.Family);
                }

                for (var i = 0; i < count; i++)
                {
                    glyphs.Add(infos[i].Codepoint);
                    var advance = positions[i].XAdvance / 64f;
                    advances.Add(advance);
                    xOffsets.Add(positions[i].XOffset / 64f);
                    yOffsets.Add(positions[i].YOffset / 64f);
                    clusters.Add((uint)(group.Start + infos[i].Cluster));
                    fontIndices.Add(fontIndex);
                    width += advance;
                }

                hasRtl |= group.IsRightToLeft;
            }

            return new ShapedRun(
                glyphs.ToArray(), advances.ToArray(), xOffsets.ToArray(), yOffsets.ToArray(),
                clusters.ToArray(), fonts.ToArray(), fontIndices.ToArray(), width, hasRtl);
        }

        private sealed class TextGroup
        {
            public int Start;
            public int Length;
            public string Family = string.Empty;
            public bool IsRightToLeft;
        }

        private static List<TextGroup> SplitGroups(string text, IReadOnlyList<string> chain, SKFontStyleWeight weight)
        {
            var codepoints = new List<(uint Codepoint, int Index, int Utf16Length, bool IsRtl)>();
            for (var i = 0; i < text.Length;)
            {
                var codepoint = (uint)char.ConvertToUtf32(text, i);
                var length = char.IsSurrogatePair(text, i) ? 2 : 1;
                codepoints.Add((codepoint, i, length, IsRightToLeft(codepoint)));
                i += length;
            }

            var directions = new bool[codepoints.Count];
            var lastStrong = false;
            var hasStrong = false;
            for (var i = 0; i < codepoints.Count; i++)
            {
                if (IsStrong(codepoints[i].Codepoint))
                {
                    lastStrong = codepoints[i].IsRtl;
                    hasStrong = true;
                    directions[i] = lastStrong;
                }
            }

            var nextStrong = false;
            var hasNext = false;
            for (var i = codepoints.Count - 1; i >= 0; i--)
            {
                if (IsStrong(codepoints[i].Codepoint))
                {
                    nextStrong = codepoints[i].IsRtl;
                    hasNext = true;
                }
                else if (!hasStrong)
                {
                    directions[i] = false;
                }
                else
                {
                    directions[i] = hasNext ? nextStrong : lastStrong;
                }
            }

            if (!hasStrong)
            {
                for (var i = 0; i < directions.Length; i++)
                    directions[i] = false;
            }

            var groups = new List<TextGroup>();
            TextGroup? current = null;

            for (var i = 0; i < codepoints.Count; i++)
            {
                var (codepoint, index, utf16Length, _) = codepoints[i];
                var family = FontManager.FindFamilyForCodepoint(chain, weight, codepoint);

                if (current != null
                    && current.IsRightToLeft == directions[i]
                    && current.Family == family)
                {
                    current.Length += utf16Length;
                    continue;
                }

                current = new TextGroup
                {
                    Start = index,
                    Length = utf16Length,
                    Family = family,
                    IsRightToLeft = directions[i]
                };
                groups.Add(current);
            }

            return groups;
        }

        private static bool IsStrong(uint codepoint)
        {
            if (codepoint < 0x0590)
                return codepoint is >= 0x0041 and <= 0x005A or >= 0x0061 and <= 0x007A;

            return true;
        }

        private static bool IsRightToLeft(uint codepoint)
        {
            return (codepoint >= 0x0590 && codepoint <= 0x08FF)
                || (codepoint >= 0xFB50 && codepoint <= 0xFDFF)
                || (codepoint >= 0xFE70 && codepoint <= 0xFEFF);
        }
    }
}
