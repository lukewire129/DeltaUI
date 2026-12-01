using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nuri.Platform.Abstractions;
using Nuri.Runtime;
using Nuri.Runtime.Invalidation;
using Nuri.Runtime.Lifecycle;
using Nuri.UI;
using Nuri.UI.Dsl;
using Nuri.UI.Values;
using Nuri.VirtualDom;

namespace Nuri.Tests;

internal static class CoreStabilizationTests
{
    public static void RunAll()
    {
        KeyedAddAndReorderProducesExactFinalOrder();
        DisposeSubtreeReleasesStateOnlyChildComponents();
        BottomUpTreeConstructionDoesNotUnregisterParent();
        RenderCoordinatorReplacesRootWhenEntryTypeChanges();
        UseMemoAritySwitchRecomputesInsteadOfReturningStaleValue();
        ScopedEffectFlushOnlyRunsEffectsInTargetSubtree();
        ConcurrentStateUpdatesAndInvalidationQueueRemainConsistent();
    }

    private static void KeyedAddAndReorderProducesExactFinalOrder()
    {
        AssertKeyedPatchSequence(
            new[] { "A", "B", "C" },
            new[] { "C", "D", "A", "B" });

        AssertKeyedPatchSequence(
            new[] { "A", "B", "C", "D", "E" },
            new[] { "C", "D", "E", "B", "A" });

        AssertKeyedPatchSequence(
            new[] { "A", "B", "C" },
            new[] { "X", "B", "Y", "A", "Z" });

        AssertKeyedPatchSequence(
            new[] { "A", "B", "C", "D" },
            new[] { "D", "C", "A", "B" });
    }

    private static void AssertKeyedPatchSequence(string[] oldKeys, string[] newKeys)
    {
        var oldParent = new VirtualEntry(
            "Div",
            children: oldKeys.Select(k => new VirtualEntry("Text", key: k)).ToList())
            .WithIdentity("root", null);

        var newParent = new VirtualEntry(
            "Div",
            children: newKeys.Select(k => new VirtualEntry("Text", key: k)).ToList())
            .WithIdentity("root", null);

        var operations = VirtualTreeDiff.Diff(oldParent, newParent);

        // Simulate a retained renderer applying patches by child identity / indices.
        var simulated = oldParent.Children.ToList();
        var simulatedByIndex = oldParent.Children.ToList();

        foreach (var op in operations)
        {
            switch (op)
            {
                case RemoveChildPatch remove:
                    simulated.RemoveAll(e => e.Id == remove.Child.Id);
                    simulatedByIndex.RemoveAll(e => e.Id == remove.Child.Id);
                    break;
                case MoveChildPatch move:
                {
                    var idx = simulated.FindIndex(e => e.Id == move.Child.Id);
                    if (idx < 0)
                        throw new InvalidOperationException($"MoveChild target '{move.Child.Id}' not found.");
                    var item = simulated[idx];
                    simulated.RemoveAt(idx);
                    simulated.Insert(move.NewIndex, item);

                    var itemByIdx = simulatedByIndex[move.OldIndex];
                    if (itemByIdx.Id != move.Child.Id)
                        throw new InvalidOperationException($"MoveChild OldIndex {move.OldIndex} pointed to '{itemByIdx.Id}', expected '{move.Child.Id}'.");
                    simulatedByIndex.RemoveAt(move.OldIndex);
                    simulatedByIndex.Insert(move.NewIndex, itemByIdx);
                    break;
                }
                case AddChildPatch add:
                    simulated.Insert(add.Index, add.Child);
                    simulatedByIndex.Insert(add.Index, add.Child);
                    break;
            }
        }

        var actualKeys = simulated.Select(e => e.Key).ToArray();
        var actualKeysByIndex = simulatedByIndex.Select(e => e.Key).ToArray();
        if (!actualKeys.SequenceEqual(newKeys))
            throw new InvalidOperationException($"Expected [{string.Join(",", newKeys)}], got [{string.Join(",", actualKeys)}].");
        if (!actualKeysByIndex.SequenceEqual(newKeys))
            throw new InvalidOperationException($"Index-based move expected [{string.Join(",", newKeys)}], got [{string.Join(",", actualKeysByIndex)}].");
    }

    private static void DisposeSubtreeReleasesStateOnlyChildComponents()
    {
        var child = new StateOnlyProbe();
        var parent = Component.Div(child);
        parent.LoadNodeNumber("leak_test", 0);
        ElementTree<IElement, AnimationValue>.AssignDescendantIds(parent.Id, parent);

        child.Render();
        child.CompleteRenderHooks();
        child.SetCount(42);

        var secondRender = new StateOnlyProbe();
        var parent2 = Component.Div(secondRender);
        parent2.LoadNodeNumber("leak_test", 0);
        ElementTree<IElement, AnimationValue>.AssignDescendantIds(parent2.Id, parent2);
        secondRender.Render();
        secondRender.CompleteRenderHooks();
        AssertEqual(42, secondRender.ObservedCount, "State should persist before disposal.");

        ComponentLifecycle.DisposeSubtree(parent2.Id);

        // Stale setter must be a no-op after subtree disposal.
        child.SetCount(99);

        // Remounting at the exact same ID must start from initial state (0), proving StateStore entry was removed.
        var remounted = new StateOnlyProbe();
        var parent3 = Component.Div(remounted);
        parent3.LoadNodeNumber("leak_test", 0);
        ElementTree<IElement, AnimationValue>.AssignDescendantIds(parent3.Id, parent3);
        remounted.Render();
        remounted.CompleteRenderHooks();
        AssertEqual(0, remounted.ObservedCount, "State-only child component must not leak in StateStore after parent subtree disposal.");

        ComponentLifecycle.DisposeSubtree(parent3.Id);
    }

    private static void BottomUpTreeConstructionDoesNotUnregisterParent()
    {
        var leaf = Component.Text("leaf");
        var inner = Component.Div(leaf);
        var stateChild = new StateOnlyProbe();
        var outer = Component.Div(inner, stateChild);

        // Build bottom-up first, then mount under a real root.
        outer.LoadNodeNumber("bottomup", 0);
        ElementTree<IElement, AnimationValue>.AssignDescendantIds(outer.Id, outer);

        stateChild.Render();
        stateChild.CompleteRenderHooks();
        var invalidated = false;
        stateChild.StateChanged += (_, _) => invalidated = true;
        stateChild.SetCount(7);

        AssertEqual(true, invalidated, "Component registered during bottom-up construction must stay registered after parent re-indexing.");
        ComponentLifecycle.DisposeSubtree(outer.Id);
    }

    private static void RenderCoordinatorReplacesRootWhenEntryTypeChanges()
    {
        var useTextRoot = false;
        var rootFactory = () => useTextRoot
            ? new VirtualEntry("Text").WithIdentity("r_0", null)
            : new VirtualEntry("Div").WithIdentity("r_0", null);

        var runtime = new ApplicationRuntime<VirtualEntry>(rootFactory, e => e);
        var renderer = new RootReplaceTestRenderer();
        var host = new RootReplaceTestHost();
        string? currentRoot = null;
        var beforeReplaceCalled = false;

        var coordinator = new RenderCoordinator<VirtualEntry, string>(
            runtime,
            renderer,
            host,
            () => currentRoot,
            r => currentRoot = r,
            _ => { },
            onBeforeRootReplace: (_, _) => beforeReplaceCalled = true);

        coordinator.Initialize();
        AssertEqual("Div", currentRoot, "Initial root should be Div.");
        AssertEqual("Div", host.Content, "Host should receive initial Div root.");

        useTextRoot = true;
        coordinator.RebuildAll();

        AssertEqual(true, beforeReplaceCalled, "onBeforeRootReplace should be invoked on root replacement.");
        AssertEqual("Text", currentRoot, "Coordinator must update current root on root replacement.");
        AssertEqual("Text", host.Content, "Host must receive replaced root.");
        AssertEqual(0, renderer.ApplyDiffCalls, "Root replacement should rebuild and swap host content instead of calling ApplyDiff.");
    }

    private static void UseMemoAritySwitchRecomputesInsteadOfReturningStaleValue()
    {
        var probe = new MemoArityProbe();
        probe.LoadNodeNumber("memo_arity", 0);

        probe.Mode = 1;
        probe.Render();
        probe.CompleteRenderHooks();
        AssertEqual(1, probe.ComputeCount, "Initial 1-dep memo should compute once.");

        // Switch to 2-dep overload where d1 matches previous d1 and d2 is null (matching default field value).
        probe.Mode = 2;
        probe.Render();
        probe.CompleteRenderHooks();
        AssertEqual(2, probe.ComputeCount, "Switching memo arity must recompute even if extra dependency is null.");

        ComponentLifecycle.DisposeSubtree(probe.Id);
    }

    private static void ScopedEffectFlushOnlyRunsEffectsInTargetSubtree()
    {
        var aRan = 0;
        var bRan = 0;

        var compA = new EffectProbe(() => aRan++);
        var compB = new EffectProbe(() => bRan++);
        compA.LoadNodeNumber("scopeA", 0);
        compB.LoadNodeNumber("scopeB", 0);

        compA.Render();
        compA.CompleteRenderHooks();
        compB.Render();
        compB.CompleteRenderHooks();

        ComponentLifecycle.FlushPendingEffects(compA.Id);
        AssertEqual(1, aRan, "Scoped flush for A must run A's effect.");
        AssertEqual(0, bRan, "Scoped flush for A must not run B's pending effect.");

        ComponentLifecycle.FlushPendingEffects(compB.Id);
        AssertEqual(1, bRan, "Scoped flush for B must run B's pending effect.");

        ComponentLifecycle.DisposeSubtree(compA.Id);
        ComponentLifecycle.DisposeSubtree(compB.Id);
    }

    private static void ConcurrentStateUpdatesAndInvalidationQueueRemainConsistent()
    {
        var probe = new StateOnlyProbe();
        probe.LoadNodeNumber("concurrent", 0);
        probe.Render();
        probe.CompleteRenderHooks();

        var queue = new ComponentInvalidationQueue();
        probe.StateChanged += (_, _) => queue.Enqueue(probe);

        const int threads = 4;
        const int incrementsPerThread = 250;
        var tasks = new Task[threads];
        for (var t = 0; t < threads; t++)
        {
            tasks[t] = Task.Run(() =>
            {
                for (var i = 0; i < incrementsPerThread; i++)
                {
                    probe.Increment();
                    if ((i & 31) == 0)
                        _ = queue.DrainCoveredByParents();
                }
            });
        }

        Task.WaitAll(tasks);
        _ = queue.DrainCoveredByParents();

        probe.ResetStateIndexForRender();
        probe.Render();
        probe.CompleteRenderHooks();
        AssertEqual(threads * incrementsPerThread, probe.ObservedCount, "Concurrent functional setState updates must not lose increments.");

        ComponentLifecycle.DisposeSubtree(probe.Id);
    }

    private static void AssertEqual<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{message} Expected '{expected}', got '{actual}'.");
    }

    private sealed class StateOnlyProbe : Component
    {
        private Action<Func<int, int>>? _setCount;
        public int ObservedCount { get; private set; }

        public void SetCount(int value) => _setCount?.Invoke(_ => value);
        public void Increment() => _setCount?.Invoke(c => c + 1);

        public override IElement Render()
        {
            var (count, setCount) = useState(0);
            ObservedCount = count;
            _setCount = setCount;
            return Text(count.ToString());
        }
    }

    private sealed class MemoArityProbe : Component
    {
        public int Mode { get; set; } = 1;
        public int ComputeCount { get; private set; }

        public override IElement Render()
        {
            var value = Mode == 1
                ? useMemo(() => ++ComputeCount, "same")
                : useMemo(() => ++ComputeCount, "same", (string?)null);
            return Text(value.ToString());
        }
    }

    private sealed class EffectProbe : Component
    {
        private readonly Action _onRun;
        public EffectProbe(Action onRun) => _onRun = onRun;

        public override IElement Render()
        {
            useEffect(() =>
            {
                _onRun();
                return null;
            });
            return Text("effect");
        }
    }

    private sealed class RootReplaceTestRenderer : IRendererAdapter<string>
    {
        public int ApplyDiffCalls { get; private set; }
        public string Build(VirtualEntry entry) => entry.Type;
        public void ApplyDiff(string root, IReadOnlyList<PatchOperation> operations) => ApplyDiffCalls++;
    }

    private sealed class RootReplaceTestHost : IHostAdapter<string>
    {
        public string? Content { get; private set; }
        public void SetContent(string root) => Content = root;
    }
}
