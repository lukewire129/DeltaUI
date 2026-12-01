using System;
using Avalonia.Controls;
using Nuri.Platform.Abstractions;
using Nuri.Runtime;
using Nuri.UI.Dsl;

namespace Nuri.Avalonia
{
    public sealed class AvaloniaApplicationRoot : IDisposable
    {
        private RetainedRoot<Control>? _root;

        private RetainedRoot<Control> Root =>
            _root ?? throw new InvalidOperationException("AvaloniaApplicationRoot is not initialized.");

        private AvaloniaApplicationRoot()
        {
        }

        public static AvaloniaApplicationRoot Initialize(IElement rootElement, Window mainWindow)
        {
            return Initialize(rootElement, mainWindow, includeInDiagnostics: true);
        }

        public static AvaloniaApplicationRoot Initialize(
            IElement rootElement,
            Window mainWindow,
            bool includeInDiagnostics)
        {
            if (mainWindow == null)
                throw new ArgumentNullException(nameof(mainWindow));

            var instance = new AvaloniaApplicationRoot();
            var host = new AvaloniaApplicationHost(mainWindow);
            instance.InitializeInternal(rootElement, host, new AvaloniaScheduler(), includeInDiagnostics, host.ApplyWindowProperties);
            return instance;
        }

        public static AvaloniaApplicationRoot Initialize(
            IElement rootElement,
            IHostAdapter<Control> host,
            IUiScheduler scheduler,
            Action<IElement>? applyHostProperties = null)
        {
            return Initialize(rootElement, host, scheduler, includeInDiagnostics: true, applyHostProperties);
        }

        public static AvaloniaApplicationRoot Initialize(
            IElement rootElement,
            IHostAdapter<Control> host,
            IUiScheduler scheduler,
            bool includeInDiagnostics,
            Action<IElement>? applyHostProperties = null)
        {
            var instance = new AvaloniaApplicationRoot();
            instance.InitializeInternal(rootElement, host, scheduler, includeInDiagnostics, applyHostProperties ?? (_ => { }));
            return instance;
        }

        public void Rebuild()
        {
            Root.Rebuild();
        }

        public void ReplaceRoot(IElement rootElement, bool resetState)
        {
            Root.ReplaceRoot(rootElement, resetState);
        }

        public void DispatchRebuild()
        {
            Root.DispatchRebuild();
        }

        public void ScheduleComponentRebuild(Component component)
        {
            Root.ScheduleComponentRebuild(component);
        }

        private void InitializeInternal(
            IElement rootElement,
            IHostAdapter<Control> host,
            IUiScheduler scheduler,
            bool includeInDiagnostics,
            Action<IElement> applyHostProperties)
        {
            _root = new RetainedRoot<Control>(
                rendererName: "Avalonia",
                treePrefixBase: "avalonia",
                rootElement: rootElement,
                renderer: new AvaloniaRendererAdapter(),
                host: host,
                scheduler: scheduler,
                applyHostProperties: applyHostProperties,
                includeInDiagnostics: includeInDiagnostics,
                beforeRootReplace: (oldVisual, _) => AvaloniaVirtualEntryRenderer.DetachNativeControls(oldVisual),
                onDispose: (visual, _) =>
                {
                    if (visual != null)
                        AvaloniaVirtualEntryRenderer.DetachNativeControls(visual);
                });
        }

        public void Dispose()
        {
            _root?.Dispose();
        }
    }
}
