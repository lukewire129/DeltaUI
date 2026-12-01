using System;
using System.Diagnostics;
using Nuri.Skia.Rendering;
using Nuri.UI.Dsl;
using Nuri.UI.Values;
using Nuri.UI.Virtualization;
using Nuri.VirtualDom;

namespace Nuri.Skia.Rendering.Layout
{
    internal static class VirtualizedHost
    {
        public static (double Width, double Height) Measure(
            SkiaNode node,
            double availW,
            double availH)
        {
            var source = node.VirtualizedSource;
            if (source == null)
                return (0, 0);

            var totalH = source.Count * source.ItemExtent;
            var w = node.ExplicitWidth ?? (double.IsInfinity(availW) ? 0 : availW);
            var h = node.ExplicitHeight ?? (double.IsInfinity(availH) ? totalH : availH);
            return (w, h);
        }

        public static void Arrange(SkiaNode node)
        {
            var source = node.VirtualizedSource;
            if (source == null)
                return;

            var pad = node.Padding;
            node.ContentWidth = Math.Max(0, node.Width - pad.Left - pad.Right);
            node.ContentHeight = source.Count * source.ItemExtent;

            var viewportH = Math.Max(0, node.Height - pad.Top - pad.Bottom);
            node.ScrollY = LayoutEngine.ClampScroll(node.ScrollY, node.ContentHeight, viewportH);

            RealizeWindow(node, viewportH);
        }

        public static void RealizeWindow(SkiaNode node, double viewportH)
        {
            var source = node.VirtualizedSource;
            if (source == null)
                return;

            if (LayoutEngine.BuildItemNode == null || LayoutEngine.EvictItemNode == null)
            {
                Debug.WriteLine("[Nuri.Skia] Virtualized host has no item builder; skipping realization.");
                return;
            }

            if (source.MeasuresItemExtent)
                Debug.WriteLine("[Nuri.Skia] Variable item extents are not supported; using fixed ItemExtent.");

            var extent = Math.Max(1, source.ItemExtent);
            var firstVisible = (int)Math.Floor(node.ScrollY / extent);
            var lastVisible = (int)Math.Ceiling((node.ScrollY + Math.Max(0, viewportH)) / extent) - 1;

            var pixelBefore = (int)Math.Floor(source.BufferBeforePixels / extent);
            var pixelAfter = (int)Math.Ceiling(source.BufferAfterPixels / extent);
            var first = Math.Max(0, firstVisible - source.BufferBefore - pixelBefore);
            var last = Math.Min(source.Count - 1, lastVisible + source.BufferAfter + pixelAfter);

            if (source.Count == 0)
                first = 0;

            if (ReferenceEquals(source, node.RealizedSource) && first == node.RealizedFrom && last - first + 1 == node.RealizedCount)
                return;

            foreach (var child in node.Children)
                LayoutEngine.EvictItemNode(child);
            node.ClearChildren();

            if (source.Count == 0 || last < first)
            {
                node.SetRealizedRange(source, 0, 0);
                return;
            }

            var pad = node.Padding;
            var contentW = Math.Max(0, node.Width - pad.Left - pad.Right);
            var identities = source.GetIdentities();

            for (var index = first; index <= last; index++)
            {
                var element = source.RenderItem(index);
                element.Id = $"{node.Id}#{identities[index]}";
                element.ParentId = node.Id;
                Nuri.UI.ElementTree<IElement, AnimationValue>.AssignDescendantIds(element.Id, element);

                var entry = VirtualEntryBuilder.ToVirtualEntry(element);
                var child = LayoutEngine.BuildItemNode(entry);
                LayoutEngine.ArrangeNode(child, pad.Left, pad.Top + index * extent - node.ScrollY, contentW, extent);
                node.AddChild(child);
            }

            node.SetRealizedRange(source, first, last - first + 1);
            Debug.WriteLine($"[Nuri.Skia] Realized items {first}..{last} of {source.Count} in {node.Id}");
        }
    }
}
