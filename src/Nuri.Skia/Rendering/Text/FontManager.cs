using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using HarfBuzzSharp;
using SkiaSharp;

namespace Nuri.Skia.Rendering.Text
{
    internal static class FontManager
    {
        public const string DefaultFamily = "Segoe UI";

        private static readonly object SyncRoot = new object();
        private static readonly Dictionary<string, SKTypeface> Typefaces = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, (Blob Blob, Face Face)> HarfBuzzFaces = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, Font> HarfBuzzLookupFonts = new(StringComparer.Ordinal);

        private static readonly string[] FallbackFamilies =
        {
            "Malgun Gothic",
            "Microsoft YaHei",
            "Yu Gothic",
            "Nirmala UI",
            "Leelawadee UI",
            "Segoe UI Symbol",
            "Segoe UI Emoji",
            "Arial"
        };

        public static SKTypeface GetTypeface(string? family, SKFontStyleWeight weight)
        {
            var key = $"{family ?? DefaultFamily}|{(int)weight}";
            lock (SyncRoot)
            {
                if (Typefaces.TryGetValue(key, out var cached))
                    return cached;

                var typeface = SKTypeface.FromFamilyName(
                    string.IsNullOrEmpty(family) ? DefaultFamily : family,
                    new SKFontStyle(weight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright))
                    ?? SKTypeface.FromFamilyName(DefaultFamily)
                    ?? SKTypeface.Default;

                Typefaces[key] = typeface;
                return typeface;
            }
        }

        public static SKFont CreateFont(string? family, float size, SKFontStyleWeight weight)
        {
            return new SKFont(GetTypeface(family, weight), size);
        }

        public static (float Ascent, float LineHeight) GetLineMetrics(string? family, float size, SKFontStyleWeight weight)
        {
            using var font = CreateFont(family, size, weight);
            var metrics = font.Metrics;
            return (metrics.Ascent, metrics.Descent - metrics.Ascent + metrics.Leading);
        }

        public static Font CreateHarfBuzzFont(string? family, SKFontStyleWeight weight, float sizePx)
        {
            var face = GetHarfBuzzFace(family, weight);
            var font = new Font(face);
            font.SetFunctionsOpenType();
            var scale = Math.Max(1, (int)(sizePx * 64));
            font.SetScale(scale, scale);
            return font;
        }

        public static IReadOnlyList<string> ResolveChain(string? requestedFamily)
        {
            var chain = new List<string>();
            if (!string.IsNullOrEmpty(requestedFamily))
                chain.Add(requestedFamily);

            foreach (var fallback in FallbackFamilies)
            {
                var exists = false;
                foreach (var added in chain)
                {
                    if (string.Equals(added, fallback, StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                    chain.Add(fallback);
            }

            return chain;
        }

        public static string FindFamilyForCodepoint(IReadOnlyList<string> chain, SKFontStyleWeight weight, uint codepoint)
        {
            foreach (var family in chain)
            {
                if (HasGlyph(family, weight, codepoint))
                    return family;
            }

            return chain.Count > 0 ? chain[0] : DefaultFamily;
        }

        public static bool HasGlyph(string family, SKFontStyleWeight weight, uint codepoint)
        {
            try
            {
                return GetHarfBuzzLookupFont(family, weight).TryGetNominalGlyph(codepoint, out _);
            }
            catch
            {
                return false;
            }
        }

        private static Font GetHarfBuzzLookupFont(string family, SKFontStyleWeight weight)
        {
            var key = $"{family}|{(int)weight}";
            lock (SyncRoot)
            {
                if (HarfBuzzLookupFonts.TryGetValue(key, out var cached))
                    return cached;

                var font = new Font(GetHarfBuzzFace(family, weight));
                font.SetFunctionsOpenType();
                HarfBuzzLookupFonts[key] = font;
                return font;
            }
        }

        private static Face GetHarfBuzzFace(string? family, SKFontStyleWeight weight)
        {
            var key = $"{family ?? DefaultFamily}|{(int)weight}";
            lock (SyncRoot)
            {
                if (HarfBuzzFaces.TryGetValue(key, out var cached))
                    return cached.Face;

                var typeface = GetTypeface(family, weight);
                using var asset = typeface.OpenStream();
                var bytes = new byte[asset.Length];
                var read = asset.Read(bytes, bytes.Length);

                var unmanaged = Marshal.AllocHGlobal(read);
                try
                {
                    Marshal.Copy(bytes, 0, unmanaged, read);
                    var blob = new Blob(unmanaged, read, MemoryMode.Duplicate);
                    var face = new Face(blob, 0);
                    HarfBuzzFaces[key] = (blob, face);

                    Debug.WriteLine($"[Nuri.Skia] HarfBuzz face cached: {key} (glyphs={face.GlyphCount})");
                    return face;
                }
                finally
                {
                    Marshal.FreeHGlobal(unmanaged);
                }
            }
        }
    }
}
