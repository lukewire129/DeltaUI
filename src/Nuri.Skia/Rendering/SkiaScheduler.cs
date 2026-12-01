using System;
using Nuri.Platform.Abstractions;
using Nuri.Skia.Win32;

namespace Nuri.Skia.Rendering
{
    internal sealed class SkiaScheduler : IUiScheduler
    {
        private readonly Win32Window? _window;

        public SkiaScheduler(Win32Window? window)
        {
            _window = window;
        }

        public void Schedule(Action action)
        {
            if (action == null)
                return;

            if (_window != null)
                _window.EnqueueDispatch(action);
            else
                action();
        }
    }
}
