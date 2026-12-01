using System;
using Nuri.Platform.Abstractions;

namespace Nuri.Skia.Rendering
{
    internal sealed class SkiaHost : IHostAdapter<SkiaNode>
    {
        private readonly Action<SkiaNode> _setContent;

        public SkiaHost(Action<SkiaNode> setContent)
        {
            _setContent = setContent ?? throw new ArgumentNullException(nameof(setContent));
        }

        public void SetContent(SkiaNode root)
        {
            _setContent(root);
        }
    }
}
