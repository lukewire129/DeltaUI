using System;
using System.Windows;
using System.Windows.Threading;
using Nuri.Platform.Abstractions;
using Nuri.Runtime;
using Nuri.UI.Dsl;
using Nuri.WPF.Diagnostics;

namespace Nuri.WPF
{
    public sealed class ApplicationRoot : IDisposable
    {
        private RetainedRoot<FrameworkElement>? _root;
        private WpfApplicationHost? _host;
        private bool _includeInDiagnostics = true;

        private RetainedRoot<FrameworkElement> Root =>
            _root ?? throw new InvalidOperationException("ApplicationRoot is not initialized.");

        private ApplicationRoot()
        {
        }

        public static ApplicationRoot Initialize(IElement rootElement, Window mainWindow)
        {
            return Initialize(rootElement, mainWindow, includeInDiagnostics: true);
        }

        public static ApplicationRoot Initialize(
            IElement rootElement,
            Window mainWindow,
            bool includeInDiagnostics)
        {
            var instance = new ApplicationRoot();
            instance.InitializeInternal(rootElement, mainWindow, includeInDiagnostics);
            return instance;
        }

        public static ApplicationRoot Initialize(
            IElement rootElement,
            IHostAdapter<FrameworkElement> host,
            Func<Dispatcher?> dispatcherProvider,
            Action<IElement>? applyHostProperties = null)
        {
            var instance = new ApplicationRoot();
            instance.InitializeInternal(rootElement, host, dispatcherProvider, applyHostProperties ?? (_ => { }));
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

        private void InitializeInternal(IElement rootElement, Window mainWindow, bool includeInDiagnostics)
        {
            _includeInDiagnostics = includeInDiagnostics;
            InitializeInternal(
                rootElement,
                new WpfApplicationHost(mainWindow),
                () => _root?.CurrentVisual?.Dispatcher ?? mainWindow.Dispatcher ?? Application.Current?.Dispatcher,
                element =>
                {
                    if (_host is not null)
                        _host.ApplyWindowProperties(element);
                });
        }

        private void InitializeInternal(
            IElement rootElement,
            IHostAdapter<FrameworkElement> host,
            Func<Dispatcher?> dispatcherProvider,
            Action<IElement> applyHostProperties)
        {
            _host = host as WpfApplicationHost;
            var scheduler = new WpfScheduler(dispatcherProvider);

            _root = new RetainedRoot<FrameworkElement>(
                rendererName: "WPF",
                treePrefixBase: "window",
                rootElement: rootElement,
                renderer: new WpfRendererAdapter(),
                host: host,
                scheduler: scheduler,
                applyHostProperties: applyHostProperties,
                includeInDiagnostics: _includeInDiagnostics,
                beforeRootReplace: (oldVisual, oldEntry) =>
                {
                    WpfVirtualEntryRenderer.DetachEvents(oldVisual, oldEntry);
                    RemoveVirtualizationDiagnostics(oldVisual);
                },
                onDispose: (visual, entry) =>
                {
                    if (visual != null && entry != null)
                        WpfVirtualEntryRenderer.DetachEvents(visual, entry);
                    if (visual != null)
                        RemoveVirtualizationDiagnostics(visual);
                    if (_includeInDiagnostics && _root != null)
                        WpfDevToolsRuntime.UnregisterRoot(_root.TreePrefix);
                });

            if (_includeInDiagnostics)
            {
                WpfDevToolsRuntime.RegisterRoot(
                    _root.TreePrefix,
                    () => _root.CurrentVisual,
                    () => _root.IsDisposed ? null : _root.CurrentVirtualEntry);
            }
        }

        public void Dispose()
        {
            _root?.Dispose();
        }

        private static void RemoveVirtualizationDiagnostics(FrameworkElement element)
        {
            if (element is WpfVirtualizedItemsHost virtualizedItems)
                virtualizedItems.RemoveDiagnostics();

            foreach (var child in LogicalTreeHelper.GetChildren(element))
            {
                if (child is FrameworkElement childElement)
                    RemoveVirtualizationDiagnostics(childElement);
            }
        }
    }
}
