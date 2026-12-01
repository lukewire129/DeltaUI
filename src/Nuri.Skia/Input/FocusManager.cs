using System;
using Nuri.Constants;
using Nuri.Skia.Rendering;

namespace Nuri.Skia.Input
{
    public sealed class FocusManager
    {
        private SkiaNode? _focused;
        private SkiaNode? _hovered;
        private SkiaNode? _pressed;

        public SkiaNode? Focused => _focused;

        public SkiaNode? Hovered => _hovered;

        public SkiaNode? Pressed => _pressed;

        public event Action<SkiaNode?, SkiaNode?>? FocusChanged;

        public event Action<SkiaNode?, SkiaNode?>? HoverChanged;

        public bool SetFocus(SkiaNode? node)
        {
            if (ReferenceEquals(_focused, node))
                return false;

            var old = _focused;
            if (old != null)
                old.IsFocused = false;

            _focused = node;
            if (_focused != null)
                _focused.IsFocused = true;

            FocusChanged?.Invoke(old, node);
            return true;
        }

        public bool SetHovered(SkiaNode? node)
        {
            if (ReferenceEquals(_hovered, node))
                return false;

            var old = _hovered;
            if (old != null)
                old.IsHovered = false;

            _hovered = node;
            if (_hovered != null)
                _hovered.IsHovered = true;

            HoverChanged?.Invoke(old, node);
            return true;
        }

        public void SetPressed(SkiaNode? node)
        {
            if (_pressed != null && !ReferenceEquals(_pressed, node))
                _pressed.IsPressed = false;

            _pressed = node;
            if (_pressed != null)
                _pressed.IsPressed = true;
        }

        public void ClearPressed()
        {
            if (_pressed != null)
                _pressed.IsPressed = false;

            _pressed = null;
        }

        public static bool IsFocusable(SkiaNode? node)
        {
            if (node == null)
                return false;

            if (node.IsEditable)
                return true;

            return node.Events.ContainsKey(EventKeys.KeyDown)
                || node.Events.ContainsKey(EventKeys.PreviewKeyDown)
                || node.Events.ContainsKey(EventKeys.KeyUp)
                || node.Events.ContainsKey(EventKeys.PreviewKeyUp)
                || node.Events.ContainsKey(EventKeys.TextChanged)
                || node.Events.ContainsKey(EventKeys.GotFocus);
        }

        public void PruneStale(SkiaNode? root)
        {
            if (_focused != null && !IsAlive(root, _focused))
            {
                _focused.IsFocused = false;
                _focused = null;
            }

            if (_hovered != null && !IsAlive(root, _hovered))
            {
                _hovered.IsHovered = false;
                _hovered = null;
            }

            if (_pressed != null && !IsAlive(root, _pressed))
            {
                _pressed.IsPressed = false;
                _pressed = null;
            }
        }

        private static bool IsAlive(SkiaNode? root, SkiaNode node)
        {
            var current = node;
            while (current != null)
            {
                if (ReferenceEquals(current, root))
                    return true;

                current = current.Parent;
            }

            return false;
        }
    }
}
