using System.Collections.Generic;
using Nuri.Skia.Rendering;

namespace Nuri.Skia.Input
{
    internal static class HitTester
    {
        public static SkiaNode? HitTest(SkiaNode? root, float x, float y)
        {
            if (root == null)
                return null;

            return root.HitTest(x, y);
        }

        public static IReadOnlyList<SkiaNode> BuildBubblePath(SkiaNode? target)
        {
            var path = new List<SkiaNode>();
            var current = target;
            while (current != null)
            {
                path.Add(current);
                current = current.Parent;
            }

            return path;
        }

        public static IReadOnlyList<SkiaNode> BuildTunnelPath(SkiaNode? target)
        {
            var bubble = BuildBubblePath(target);
            var tunnel = new List<SkiaNode>(bubble.Count);
            for (var i = bubble.Count - 1; i >= 0; i--)
                tunnel.Add(bubble[i]);

            return tunnel;
        }
    }
}
