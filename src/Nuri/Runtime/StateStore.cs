using System;
using System.Collections.Generic;

namespace Nuri.Runtime
{
    public sealed class StateStore
    {
        private readonly object _syncRoot = new object();
        private readonly Dictionary<RuntimeTreeIdentity.RuntimeTreeNode, Dictionary<int, object?>> _store =
            new Dictionary<RuntimeTreeIdentity.RuntimeTreeNode, Dictionary<int, object?>>();

        public T GetOrCreateState<T>(string componentId, int index, T initialValue)
            => GetOrCreateState(RuntimeTreeIdentity.GetNode(componentId), index, initialValue);

        internal T GetOrCreateState<T>(RuntimeTreeIdentity.RuntimeTreeNode component, int index, T initialValue)
        {
            lock (_syncRoot)
            {
                if (!_store.TryGetValue(component, out var states))
                {
                    states = new Dictionary<int, object?>();
                    _store[component] = states;
                }

                if (!states.TryGetValue(index, out var value))
                {
                    states[index] = initialValue;
                    return initialValue;
                }

                if (value is StateSlot<T> slot)
                    return slot.Value;

                return (T)value!;
            }
        }

        internal Dictionary<int, object?> GetOrCreateComponentStateEntries(RuntimeTreeIdentity.RuntimeTreeNode component)
        {
            lock (_syncRoot)
            {
                if (!_store.TryGetValue(component, out var states))
                {
                    states = new Dictionary<int, object?>();
                    _store[component] = states;
                }

                return states;
            }
        }

        internal TSlot GetOrCreateSlot<TSlot>(
            RuntimeTreeIdentity.RuntimeTreeNode component,
            int index,
            Func<object?, TSlot> factory)
            where TSlot : class
        {
            lock (_syncRoot)
            {
                if (!_store.TryGetValue(component, out var states))
                {
                    states = new Dictionary<int, object?>();
                    _store[component] = states;
                }

                if (states.TryGetValue(index, out var existing) && existing is TSlot typedSlot)
                    return typedSlot;

                var created = factory(existing);
                states[index] = created;
                return created;
            }
        }

        public void UpdateState<T>(string componentId, int index, T newValue)
            => UpdateState(RuntimeTreeIdentity.GetNode(componentId), index, newValue);

        internal void UpdateState<T>(RuntimeTreeIdentity.RuntimeTreeNode component, int index, T newValue)
        {
            lock (_syncRoot)
            {
                if (!_store.TryGetValue(component, out var states))
                    throw new InvalidOperationException($"Component {component.Id} not found.");

                if (states.TryGetValue(index, out var existingValue) && existingValue is StateSlot<T> slot)
                {
                    slot.Value = newValue;
                    return;
                }

                if (existingValue != null && !(existingValue is T))
                    throw new InvalidOperationException($"Cannot change state type at index {index} from {existingValue.GetType()} to {typeof(T)}.");

                states[index] = newValue;
            }
        }

        internal bool TryTransformState<T>(
            RuntimeTreeIdentity.RuntimeTreeNode component,
            int index,
            T initialValue,
            Func<T, T> transform)
        {
            lock (_syncRoot)
            {
                if (!_store.TryGetValue(component, out var states))
                {
                    states = new Dictionary<int, object?>();
                    _store[component] = states;
                }

                T current;
                if (!states.TryGetValue(index, out var existing))
                    current = initialValue;
                else if (existing is StateSlot<T> slot)
                    current = slot.Value;
                else
                    current = (T)existing!;

                var updated = transform(current);
                if (EqualityComparer<T>.Default.Equals(current, updated))
                    return false;

                if (existing is StateSlot<T> existingSlot)
                    existingSlot.Value = updated;
                else
                    states[index] = updated;

                return true;
            }
        }

        public void RemoveComponentState(string componentId)
        {
            if (RuntimeTreeIdentity.TryGetNode(componentId, out var node))
                RemoveComponentState(node);
        }

        internal void RemoveComponentState(RuntimeTreeIdentity.RuntimeTreeNode component)
        {
            lock (_syncRoot)
                _store.Remove(component);
        }

        internal void CopyComponentNodesTo(HashSet<RuntimeTreeIdentity.RuntimeTreeNode> destination)
        {
            lock (_syncRoot)
                destination.UnionWith(_store.Keys);
        }

        internal int TrackedComponentCount
        {
            get
            {
                lock (_syncRoot)
                    return _store.Count;
            }
        }

        public void TrimComponentState(string componentId, int usedHookCount)
        {
            if (RuntimeTreeIdentity.TryGetNode(componentId, out var node))
                TrimComponentState(node, usedHookCount);
        }

        internal void TrimComponentState(RuntimeTreeIdentity.RuntimeTreeNode component, int usedHookCount)
        {
            lock (_syncRoot)
            {
                if (!_store.TryGetValue(component, out var states))
                    return;

                foreach (var index in new List<int>(states.Keys))
                {
                    if (index >= usedHookCount)
                        states.Remove(index);
                }

                if (states.Count == 0)
                    _store.Remove(component);
            }
        }

        public void Clear()
        {
            lock (_syncRoot)
                _store.Clear();
        }

        internal class StateSlot<T>
        {
            public StateSlot(T value)
            {
                Value = value;
            }

            public T Value { get; set; }
        }
    }
}
