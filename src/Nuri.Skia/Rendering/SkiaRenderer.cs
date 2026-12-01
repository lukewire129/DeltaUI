using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Nuri.Skia.Rendering.Animation;
using Nuri.Platform.Abstractions;
using Nuri.UI.Values;
using Nuri.VirtualDom;

namespace Nuri.Skia.Rendering
{
    internal sealed class SkiaRenderer : IRendererAdapter<SkiaNode>
    {
        private readonly Dictionary<string, SkiaNode> _nodeIndex = new(StringComparer.Ordinal);

        public SkiaNode Build(VirtualEntry entry)
        {
            var node = SkiaControls.Create(entry);
            ApplyProperties(node, entry);
            ApplyEvents(node, entry);
            ApplyChildren(node, entry);
            IndexNode(node);
            return node;
        }

        public event Action<IReadOnlyList<SkiaNode>>? NodesAdded;

        public event Action<IReadOnlyList<SkiaNode>>? NodesRemoved;

        public event Action? VirtualizedChanged;

        public SkiaClock? AnimationClock { get; set; }

        public void ApplyDiff(SkiaNode root, IReadOnlyList<PatchOperation> operations)
        {
            var added = new List<SkiaNode>();
            var removed = new List<SkiaNode>();
            var animatedKeys = CollectAnimatedKeys(operations);

            foreach (var operation in operations)
            {
                switch (operation)
                {
                    case ReplaceEntryPatch replace:
                        ReplaceEntry(replace, added, removed);
                        break;
                    case UpdatePropertyPatch updateProperty:
                        UpdateProperty(updateProperty, animatedKeys);
                        break;
                    case RemovePropertyPatch removeProperty:
                        RemoveProperty(removeProperty, animatedKeys);
                        break;
                    case AddChildPatch addChild:
                        AddChild(addChild, added);
                        break;
                    case RemoveChildPatch removeChild:
                        RemoveChild(removeChild, removed);
                        break;
                    case MoveChildPatch moveChild:
                        MoveChild(moveChild);
                        break;
                    case UpdateVirtualizedItemsPatch updateVirtualized:
                        UpdateVirtualizedItems(updateVirtualized);
                        break;
                    case AddEventPatch addEvent:
                        AddEvent(addEvent);
                        break;
                    case RemoveEventPatch removeEvent:
                        RemoveEvent(removeEvent);
                        break;
                    case AddAnimationPatch addAnimation:
                        AddAnimation(addAnimation);
                        break;
                    case RemoveAnimationPatch removeAnimation:
                        RemoveAnimation(removeAnimation);
                        break;
                    default:
                        Debug.WriteLine($"[Nuri.Skia] Unhandled patch: {operation.GetType().Name}");
                        break;
                }
            }

            if (added.Count > 0)
                NodesAdded?.Invoke(added);
            if (removed.Count > 0)
                NodesRemoved?.Invoke(removed);
        }

        public static List<SkiaNode> CollectSubtree(SkiaNode root)
        {
            var result = new List<SkiaNode>();
            CollectInto(root, result);
            return result;
        }

        private static void CollectInto(SkiaNode node, List<SkiaNode> result)
        {
            result.Add(node);
            foreach (var child in node.Children)
                CollectInto(child, result);
        }

        private void ReplaceEntry(
            ReplaceEntryPatch operation,
            List<SkiaNode> added,
            List<SkiaNode> removed)
        {
            if (!_nodeIndex.TryGetValue(operation.OldEntry.Id, out var oldNode))
                return;

            var newNode = Build(operation.NewEntry);
            var parent = oldNode.Parent;

            if (parent != null)
            {
                var index = new List<SkiaNode>(parent.Children).IndexOf(oldNode);
                if (index >= 0)
                {
                    AnimationClock?.CancelSubtree(oldNode);
                    RemoveFromIndex(oldNode);
                    parent.RemoveChild(oldNode);
                    parent.InsertChild(index, newNode);
                    CollectInto(oldNode, removed);
                    CollectInto(newNode, added);
                }
            }
        }

        private static HashSet<(string Id, string Property)> CollectAnimatedKeys(IReadOnlyList<PatchOperation> operations)
        {
            var keys = new HashSet<(string Id, string Property)>();
            foreach (var operation in operations)
            {
                if (operation is AddAnimationPatch addAnimation)
                    keys.Add((addAnimation.Target.Id, addAnimation.Animation.Key));
            }

            return keys;
        }

        private void UpdateProperty(UpdatePropertyPatch operation, HashSet<(string Id, string Property)> animatedKeys)
        {
            if (!_nodeIndex.TryGetValue(operation.Target.Id, out var node))
                return;

            AnimationClock?.Cancel(node, operation.PropertyName);

            if (animatedKeys.Contains((operation.Target.Id, operation.PropertyName)))
                return;

            SkiaProperties.ApplyProperty(node, operation.PropertyName, operation.Value);
        }

        private void RemoveProperty(RemovePropertyPatch operation, HashSet<(string Id, string Property)> animatedKeys)
        {
            if (!_nodeIndex.TryGetValue(operation.Target.Id, out var node))
                return;

            AnimationClock?.Cancel(node, operation.PropertyName);

            if (animatedKeys.Contains((operation.Target.Id, operation.PropertyName)))
                return;

            SkiaProperties.ApplyProperty(node, operation.PropertyName, null);
        }

        private void AddAnimation(AddAnimationPatch operation)
        {
            if (!_nodeIndex.TryGetValue(operation.Target.Id, out var node))
                return;

            if (operation.Animation.Value is AnimationValue animationValue)
                AnimationClock?.Start(node, animationValue);
        }

        private void RemoveAnimation(RemoveAnimationPatch operation)
        {
            if (!_nodeIndex.TryGetValue(operation.Target.Id, out var node))
                return;

            AnimationClock?.Cancel(node, operation.Animation.Key);
        }

        private void AddChild(AddChildPatch operation, List<SkiaNode> added)
        {
            if (!_nodeIndex.TryGetValue(operation.Parent.Id, out var parent))
                return;

            var child = Build(operation.Child);
            parent.InsertChild(operation.Index, child);
            IndexNode(child);
            CollectInto(child, added);
        }

        private void RemoveChild(RemoveChildPatch operation, List<SkiaNode> removed)
        {
            if (!_nodeIndex.TryGetValue(operation.Child.Id, out var child))
                return;

            var parent = child.Parent;
            if (parent != null)
            {
                AnimationClock?.CancelSubtree(child);
                RemoveFromIndex(child);
                parent.RemoveChild(child);
                CollectInto(child, removed);
            }
        }

        private void MoveChild(MoveChildPatch operation)
        {
            if (!_nodeIndex.TryGetValue(operation.Child.Id, out var child))
                return;

            var parent = child.Parent;
            if (parent != null)
            {
                parent.MoveChild(operation.OldIndex, operation.NewIndex);
            }
        }

        private void ApplyProperties(SkiaNode node, VirtualEntry entry)
        {
            foreach (var property in entry.Properties)
            {
                SkiaProperties.ApplyProperty(node, property.Key, property.Value);
            }
        }

        private static void ApplyEvents(SkiaNode node, VirtualEntry entry)
        {
            node.SetEvents(entry.Events);
        }

        private void AddEvent(AddEventPatch operation)
        {
            if (!_nodeIndex.TryGetValue(operation.Target.Id, out var node))
                return;

            node.AddEvent(operation.Event.Key, operation.Event.Value);
        }

        private void RemoveEvent(RemoveEventPatch operation)
        {
            if (!_nodeIndex.TryGetValue(operation.Target.Id, out var node))
                return;

            node.RemoveEvent(operation.Event.Key);
        }

        private void ApplyChildren(SkiaNode node, VirtualEntry entry)
        {
            foreach (var child in entry.Children)
            {
                var childNode = Build(child);
                node.AddChild(childNode);
            }
        }

        private void IndexNode(SkiaNode node)
        {
            if (!string.IsNullOrEmpty(node.Id))
                _nodeIndex[node.Id] = node;

            foreach (var child in node.Children)
                IndexNode(child);
        }

        private void RemoveFromIndex(SkiaNode node)
        {
            if (!string.IsNullOrEmpty(node.Id))
                _nodeIndex.Remove(node.Id);

            foreach (var child in node.Children)
                RemoveFromIndex(child);
        }

        public SkiaNode? FindNodeById(string id)
        {
            return _nodeIndex.TryGetValue(id, out var node) ? node : null;
        }

        public void EvictSubtree(SkiaNode node)
        {
            RemoveFromIndex(node);
        }

        private void UpdateVirtualizedItems(UpdateVirtualizedItemsPatch operation)
        {
            if (!_nodeIndex.TryGetValue(operation.Target.Id, out var node))
                return;

            node.VirtualizedSource = operation.Source;
            VirtualizedChanged?.Invoke();
        }
    }
}
