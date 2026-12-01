using System;
using System.Collections.Generic;
using Nuri.Platform.Abstractions;
using Nuri.Runtime.Diagnostics;
using Nuri.Runtime.Lifecycle;
using Nuri.VirtualDom;

namespace Nuri.Runtime
{
    public sealed class RenderCoordinator<TElement, TNativeRoot>
    {
        private readonly ApplicationRuntime<TElement> _runtime;
        private readonly IRendererAdapter<TNativeRoot> _renderer;
        private readonly IHostAdapter<TNativeRoot> _host;
        private readonly Func<TNativeRoot?> _getCurrentRoot;
        private readonly Action<TNativeRoot> _setCurrentRoot;
        private readonly Action<TElement> _applyHostProperties;
        private readonly string? _diagnosticsRootId;
        private readonly Action<TNativeRoot, VirtualEntry>? _onBeforeRootReplace;
        private readonly Func<string?>? _getEffectRootId;

        public RenderCoordinator(
            ApplicationRuntime<TElement> runtime,
            IRendererAdapter<TNativeRoot> renderer,
            IHostAdapter<TNativeRoot> host,
            Func<TNativeRoot?> getCurrentRoot,
            Action<TNativeRoot> setCurrentRoot,
            Action<TElement> applyHostProperties,
            string? diagnosticsRootId = null,
            Action<TNativeRoot, VirtualEntry>? onBeforeRootReplace = null,
            Func<string?>? getEffectRootId = null)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _getCurrentRoot = getCurrentRoot ?? throw new ArgumentNullException(nameof(getCurrentRoot));
            _setCurrentRoot = setCurrentRoot ?? throw new ArgumentNullException(nameof(setCurrentRoot));
            _applyHostProperties = applyHostProperties ?? throw new ArgumentNullException(nameof(applyHostProperties));
            _diagnosticsRootId = diagnosticsRootId;
            _onBeforeRootReplace = onBeforeRootReplace;
            _getEffectRootId = getEffectRootId;
        }

        public VirtualEntry CurrentVirtualEntry => _runtime.CurrentVirtualEntry;

        public void Initialize()
        {
            var renderResult = _runtime.Initialize();
            _applyHostProperties(renderResult.VisualNode);
            var root = _renderer.Build(renderResult.VirtualEntry);
            _host.SetContent(root);
            _setCurrentRoot(root);
            FlushEffects();
        }

        public void RebuildAll()
        {
            var root = _getCurrentRoot();
            if (root == null)
                return;

            var renderResult = _runtime.CreateRebuild();
            ComponentLifecycle.CleanupRemovedComponentState(renderResult.Operations);
            _applyHostProperties(renderResult.VisualNode);

            if (IsRootReplacement(renderResult.Operations, _runtime.CurrentVirtualEntry.Id))
            {
                _onBeforeRootReplace?.Invoke(root, _runtime.CurrentVirtualEntry);
                var newRoot = _renderer.Build(renderResult.VirtualEntry);
                _host.SetContent(newRoot);
                _setCurrentRoot(newRoot);
            }
            else
            {
                _renderer.ApplyDiff(root, renderResult.Operations);
            }

            RecordPatchBatch(renderResult.Operations);
            _runtime.Commit(renderResult);
            FlushEffects();
        }

        public bool RebuildSubtree(VirtualEntry oldEntry, VirtualEntry newEntry, string componentId)
        {
            if (oldEntry == null)
                throw new ArgumentNullException(nameof(oldEntry));
            if (newEntry == null)
                throw new ArgumentNullException(nameof(newEntry));

            var root = _getCurrentRoot();
            if (root == null)
                return true;

            newEntry.WithIdentity(oldEntry.Id, oldEntry.ParentId, rewriteChildren: false);
            newEntry.WithComponentId(componentId);

            if (!_runtime.CurrentVirtualEntry.ReplaceDescendantByComponentId(componentId, newEntry)
                && !_runtime.CurrentVirtualEntry.ReplaceDescendant(oldEntry.Id, newEntry))
                return false;

            var operations = VirtualTreeDiff.Diff(oldEntry, newEntry);
            ComponentLifecycle.CleanupRemovedComponentState(operations);
            _renderer.ApplyDiff(root, operations);
            RecordPatchBatch(operations);

            _runtime.CommitVirtualEntry(_runtime.CurrentVirtualEntry);
            FlushEffects();
            return true;
        }

        private void FlushEffects()
        {
            var rootId = _getEffectRootId?.Invoke();
            if (!string.IsNullOrWhiteSpace(rootId))
                ComponentLifecycle.FlushPendingEffects(rootId);
            else
                ComponentLifecycle.FlushPendingEffects();
        }

        private static bool IsRootReplacement(IReadOnlyList<PatchOperation> operations, string currentRootId)
        {
            return operations.Count == 1
                && operations[0] is ReplaceEntryPatch replace
                && string.Equals(replace.OldEntry.Id, currentRootId, StringComparison.Ordinal);
        }

        private void RecordPatchBatch(IReadOnlyList<PatchOperation> operations)
        {
            if (!string.IsNullOrWhiteSpace(_diagnosticsRootId))
                NuriDiagnostics.RecordPatchBatch(_diagnosticsRootId!, operations);
        }
    }
}
