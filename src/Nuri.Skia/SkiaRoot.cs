using System;
using System.Collections.Generic;
using System.Diagnostics;
using Nuri.Runtime;
using Nuri.Skia.Input;
using Nuri.Skia.Rendering;
using Nuri.Skia.Rendering.Animation;
using Nuri.Skia.Rendering.Layout;
using Nuri.Skia.Win32;
using Nuri.UI.Dsl;

namespace Nuri.Skia
{
    public sealed class SkiaRoot : IDisposable
    {
        private readonly RetainedRoot<SkiaNode> _root;
        private readonly SkiaRenderer _renderer;
        private readonly InputRouter _router;
        private readonly SkiaClock _clock;
        private readonly Win32Window? _window;

        private Dictionary<string, (double X, double Y)>? _savedScroll;
        private double _lastArrangeWidth;
        private double _lastArrangeHeight;
        private bool _disposed;

        private SkiaRoot(IElement rootElement, Win32Window? window, bool includeInDiagnostics)
        {
            _window = window;
            _renderer = new SkiaRenderer();
            _router = new InputRouter();
            _clock = new SkiaClock();

            _clock.TickRendered = () => _window?.RequestPaint();
            _clock.DamageReported = (x, y, width, height) => _window?.InvalidateRegion(x, y, width, height);
            _clock.ArrangeRequested = ArrangeCurrentSize;
            _clock.RunningChanged += OnClockRunningChanged;
            _renderer.AnimationClock = _clock;

            _router.InvalidateRequested = () =>
            {
                ArrangeCurrentSize();
                _window?.Invalidate();
            };
            _router.CaretTimerRequested = enable =>
            {
                if (enable)
                    _window?.EnableCaretTimer();
                else
                    _window?.DisableCaretTimer();
            };
            _router.CompositionWindowRequested = (x, y) => _window?.SetCompositionWindow(x, y);

            _renderer.NodesAdded += nodes => _router.RouteNodesAdded(nodes);
            _renderer.NodesRemoved += nodes => _router.RouteNodesRemoved(nodes);
            _renderer.VirtualizedChanged += () =>
            {
                ArrangeCurrentSize();
                _window?.Invalidate();
            };

            Component.AnyStateChanged += OnAnyComponentStateChanged;

            _root = new RetainedRoot<SkiaNode>(
                rendererName: "Skia",
                treePrefixBase: "skia",
                rootElement: rootElement,
                renderer: _renderer,
                host: new SkiaHost(root =>
                {
                    _router.SetRoot(root);
                    ArrangeCurrentSize();
                    _window?.Invalidate();
                }),
                scheduler: new SkiaScheduler(window),
                applyHostProperties: element => ApplyHostProperties(element, window),
                includeInDiagnostics: includeInDiagnostics,
                beforeBatch: () => _savedScroll = CaptureScrollOffsets(),
                afterCommit: () =>
                {
                    if (_savedScroll != null)
                    {
                        RestoreScrollOffsets(_savedScroll);
                        _savedScroll = null;
                    }

                    ArrangeCurrentSize();
                    _window?.Invalidate();
                },
                beforeRootReplace: (oldRoot, _) => _clock.CancelSubtree(oldRoot),
                onDispose: (visual, _) =>
                {
                    if (visual != null)
                        _clock.CancelSubtree(visual);
                });

            _router.SetRoot(_root.CurrentVisual);
            if (_root.CurrentVisual != null)
                _router.RouteNodesAdded(SkiaRenderer.CollectSubtree(_root.CurrentVisual));
            ArrangeCurrentSize();

            if (window != null)
            {
                window.BindInput(_router);
                window.OnAnimationTick = () => _clock.Tick();
                window.OnRender = canvas => _root.CurrentVisual?.Draw(canvas);
                window.OnResized = (width, height) =>
                {
                    Arrange(width, height);
                    window.Invalidate();
                };
                window.OnDpiChanged = _ =>
                {
                    ArrangeCurrentSize();
                    window.Invalidate();
                };
            }
        }

        public SkiaNode? RootNode => _root.CurrentVisual;

        public InputRouter InputRouter => _router;

        public SkiaClock Clock => _clock;

        internal static SkiaRoot Initialize(IElement rootElement, Win32Window? window, bool includeInDiagnostics = true)
        {
            return new SkiaRoot(rootElement, window, includeInDiagnostics);
        }

        public void Arrange(double width, double height)
        {
            var rootVisual = _root.CurrentVisual;
            if (_disposed || rootVisual == null)
                return;

            _lastArrangeWidth = width;
            _lastArrangeHeight = height;
            LayoutEngine.Arrange(rootVisual, width, height, _renderer.Build, _renderer.EvictSubtree);
            Debug.WriteLine($"[Nuri.Skia] Arranged {_root.TreePrefix}: {width}x{height}");
        }

        public void Rebuild()
        {
            _root.Rebuild();
        }

        public void ReplaceRoot(IElement rootElement, bool resetState)
        {
            _root.ReplaceRoot(rootElement, resetState);
        }

        public void ScheduleComponentRebuild(Component component)
        {
            _root.ScheduleComponentRebuild(component);
        }

        private void OnClockRunningChanged()
        {
            if (_clock.HasRunning)
                _window?.EnableAnimationTimer();
            else
                _window?.DisableAnimationTimer();
        }

        private void OnAnyComponentStateChanged(object? sender, Component component)
        {
            _root.ScheduleComponentRebuild(component);
        }

        private void ArrangeCurrentSize()
        {
            if (_window != null)
                Arrange(_window.Width, _window.Height);
            else if (_lastArrangeWidth > 0 && _lastArrangeHeight > 0)
                Arrange(_lastArrangeWidth, _lastArrangeHeight);
        }

        private Dictionary<string, (double X, double Y)> CaptureScrollOffsets()
        {
            var result = new Dictionary<string, (double X, double Y)>(StringComparer.Ordinal);
            if (_root.CurrentVisual != null)
                CollectScrollOffsets(_root.CurrentVisual, result);
            return result;
        }

        private static void CollectScrollOffsets(SkiaNode node, Dictionary<string, (double X, double Y)> result)
        {
            if ((node.ScrollX != 0 || node.ScrollY != 0) && !string.IsNullOrEmpty(node.Id))
                result[node.Id] = (node.ScrollX, node.ScrollY);

            foreach (var child in node.Children)
                CollectScrollOffsets(child, result);
        }

        private void RestoreScrollOffsets(Dictionary<string, (double X, double Y)> saved)
        {
            if (saved.Count == 0)
                return;

            foreach (var pair in saved)
            {
                var node = _renderer.FindNodeById(pair.Key);
                if (node == null)
                    continue;

                node.ScrollX = pair.Value.X;
                node.ScrollY = pair.Value.Y;
            }
        }

        private static void ApplyHostProperties(IElement element, Win32Window? window)
        {
            if (window == null)
                return;

            if (element.Properties.TryGetValue("Title", out var title) && title is string titleText)
                window.SetTitle(titleText);
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            Component.AnyStateChanged -= OnAnyComponentStateChanged;
            _clock.RunningChanged -= OnClockRunningChanged;
            _window?.DisableAnimationTimer();
            _window?.DisableCaretTimer();
            _router.SetRoot(null);
            _root.Dispose();
        }
    }
}
