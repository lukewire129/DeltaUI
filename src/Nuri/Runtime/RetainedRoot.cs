using System;
using System.Threading;
using Nuri.Platform.Abstractions;
using Nuri.Runtime.Diagnostics;
using Nuri.Runtime.Invalidation;
using Nuri.Runtime.Lifecycle;
using Nuri.UI;
using Nuri.UI.Dsl;
using Nuri.UI.Values;
using Nuri.VirtualDom;

namespace Nuri.Runtime
{
    public sealed class RetainedRoot<TNativeRoot> : IDisposable
        where TNativeRoot : class
    {
        private static int _nextTreeId;

        private readonly object _scheduleLock = new object();
        private readonly ComponentInvalidationQueue _invalidations = new ComponentInvalidationQueue();
        private readonly IUiScheduler _scheduler;
        private readonly ApplicationRuntime<IElement> _runtime;
        private readonly RenderCoordinator<IElement, TNativeRoot> _coordinator;
        private readonly Action? _beforeBatch;
        private readonly Action? _afterCommit;
        private readonly Action<TNativeRoot?, VirtualEntry?>? _onDispose;
        private readonly bool _includeInDiagnostics;
        private readonly string _treePrefix;

        private IElement _rootElement;
        private string _rootId;
        private TNativeRoot? _currentVisual;
        private bool _rebuildScheduled;
        private bool _disposed;

        public RetainedRoot(
            string rendererName,
            string treePrefixBase,
            IElement rootElement,
            IRendererAdapter<TNativeRoot> renderer,
            IHostAdapter<TNativeRoot> host,
            IUiScheduler scheduler,
            Action<IElement>? applyHostProperties = null,
            bool includeInDiagnostics = true,
            Action? beforeBatch = null,
            Action? afterCommit = null,
            Action<TNativeRoot, VirtualEntry>? beforeRootReplace = null,
            Action<TNativeRoot?, VirtualEntry?>? onDispose = null,
            Action<TNativeRoot>? onVisualChanged = null)
        {
            if (string.IsNullOrWhiteSpace(rendererName))
                throw new ArgumentException("Renderer name is required.", nameof(rendererName));
            if (rootElement == null)
                throw new ArgumentNullException(nameof(rootElement));
            if (renderer == null)
                throw new ArgumentNullException(nameof(renderer));
            if (host == null)
                throw new ArgumentNullException(nameof(host));

            _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
            _includeInDiagnostics = includeInDiagnostics;
            _beforeBatch = beforeBatch;
            _afterCommit = afterCommit;
            _onDispose = onDispose;

            var prefixBase = string.IsNullOrWhiteSpace(treePrefixBase) ? "tree" : treePrefixBase;
            _treePrefix = prefixBase + Interlocked.Increment(ref _nextTreeId);
            PrepareRoot(rootElement, _treePrefix);
            _rootElement = rootElement;
            _rootId = rootElement.Id;

            if (!_includeInDiagnostics)
                NuriDiagnostics.ExcludeRoot(_rootId);

            _runtime = new ApplicationRuntime<IElement>(
                () => _rootElement,
                element => VirtualEntryBuilder.ToVirtualEntry(element));

            _coordinator = new RenderCoordinator<IElement, TNativeRoot>(
                _runtime,
                renderer,
                host,
                () => _currentVisual,
                root =>
                {
                    _currentVisual = root;
                    onVisualChanged?.Invoke(root);
                },
                applyHostProperties ?? (_ => { }),
                _includeInDiagnostics ? _treePrefix : null,
                beforeRootReplace,
                () => _rootId);

            _coordinator.Initialize();

            if (_includeInDiagnostics)
                NuriDiagnostics.RegisterRoot(_treePrefix, rendererName, () => _disposed ? null : _runtime.CurrentVirtualEntry);
        }

        public string TreePrefix => _treePrefix;

        public string RootId => _rootId;

        public TNativeRoot? CurrentVisual => _currentVisual;

        public VirtualEntry CurrentVirtualEntry => _runtime.CurrentVirtualEntry;

        public bool IsDisposed => _disposed;

        public void Rebuild()
        {
            if (_disposed)
                return;

            _beforeBatch?.Invoke();
            _coordinator.RebuildAll();
            _afterCommit?.Invoke();
        }

        public void ReplaceRoot(IElement rootElement, bool resetState)
        {
            if (_disposed)
                return;

            if (rootElement == null)
                throw new ArgumentNullException(nameof(rootElement));

            _beforeBatch?.Invoke();

            if (resetState)
                ComponentLifecycle.DisposeSubtree(_rootId);

            if (!_includeInDiagnostics)
                NuriDiagnostics.IncludeRoot(_rootId);

            PrepareRoot(rootElement, _treePrefix);
            _rootElement = rootElement;
            _rootId = rootElement.Id;

            if (!_includeInDiagnostics)
                NuriDiagnostics.ExcludeRoot(_rootId);

            _coordinator.RebuildAll();
            _afterCommit?.Invoke();
        }

        public void DispatchRebuild()
        {
            if (_disposed)
                return;

            _scheduler.Schedule(Rebuild);
        }

        public void ScheduleComponentRebuild(Component component)
        {
            if (_disposed || component == null)
                return;

            if (!IsInThisTree(component))
                return;

            _invalidations.Enqueue(component);
            if (_includeInDiagnostics)
                NuriDiagnostics.Log(RuntimeLogKind.ComponentInvalidated, _treePrefix, component.Id, "Component scheduled for rebuild.");

            bool shouldSchedule;
            lock (_scheduleLock)
            {
                if (_disposed || _rebuildScheduled)
                    return;

                _rebuildScheduled = true;
                shouldSchedule = true;
            }

            if (shouldSchedule)
                _scheduler.Schedule(ProcessScheduledRebuild);
        }

        private void ProcessScheduledRebuild()
        {
            lock (_scheduleLock)
            {
                if (_disposed)
                {
                    _invalidations.Clear();
                    _rebuildScheduled = false;
                    return;
                }

                _rebuildScheduled = false;
            }

            var dirtyComponents = _invalidations.DrainCoveredByParents();
            if (dirtyComponents.Count == 0)
                return;

            if (_includeInDiagnostics)
                NuriDiagnostics.Log(RuntimeLogKind.SubtreeRebuild, _treePrefix, null, $"Processing {dirtyComponents.Count} dirty component(s).");

            _beforeBatch?.Invoke();
            foreach (var invalidation in dirtyComponents)
                RebuildComponent(invalidation.Component, invalidation.ComponentId);
            _afterCommit?.Invoke();
        }

        private void RebuildComponent(Component component, string componentId)
        {
            if (string.Equals(componentId, _runtime.CurrentVirtualEntry.Id, StringComparison.Ordinal))
            {
                if (_includeInDiagnostics)
                    NuriDiagnostics.Log(RuntimeLogKind.FullRebuild, _treePrefix, componentId, "Root component invalidated; running full rebuild.");
                _coordinator.RebuildAll();
                return;
            }

            var oldEntry = _runtime.CurrentVirtualEntry.FindByComponentId(componentId)
                ?? _runtime.CurrentVirtualEntry.FindById(componentId);
            if (oldEntry == null)
            {
                if (_includeInDiagnostics)
                    NuriDiagnostics.Log(RuntimeLogKind.FullRebuild, _treePrefix, componentId, "Component subtree not found; running full rebuild.");
                _coordinator.RebuildAll();
                return;
            }

            var newVisual = VirtualEntryBuilder.RenderComponentSubtree(component, componentId, oldEntry.ParentId);
            var newEntry = VirtualEntryBuilder.ToVirtualEntry(newVisual);
            if (!_coordinator.RebuildSubtree(oldEntry, newEntry, componentId))
            {
                if (_includeInDiagnostics)
                    NuriDiagnostics.Log(RuntimeLogKind.FullRebuild, _treePrefix, componentId, "Subtree replacement failed; running full rebuild.");
                _coordinator.RebuildAll();
            }
        }

        private bool IsInThisTree(Component component)
        {
            if (string.IsNullOrEmpty(component.Id))
                return false;

            return ComponentLifecycle.IsInSubtree(component.Id, _rootId);
        }

        private static void PrepareRoot(IElement rootElement, string treePrefix)
        {
            rootElement.LoadNodeNumber(treePrefix, 0);
            ElementTree<IElement, AnimationValue>.AssignDescendantIds(rootElement.Id, rootElement);
        }

        public void Dispose()
        {
            lock (_scheduleLock)
            {
                if (_disposed)
                    return;

                _disposed = true;
                _rebuildScheduled = false;
            }

            _invalidations.Clear();

            var visual = _currentVisual;
            VirtualEntry? currentEntry = null;
            try
            {
                currentEntry = _runtime.CurrentVirtualEntry;
            }
            catch (InvalidOperationException)
            {
            }

            _onDispose?.Invoke(visual, currentEntry);
            _currentVisual = null;

            ComponentLifecycle.DisposeSubtree(_rootId);
            NuriDiagnostics.UnregisterRoot(_treePrefix);

            if (!_includeInDiagnostics)
                NuriDiagnostics.IncludeRoot(_rootId);
        }
    }
}
