using System;
using System.Collections.Generic;
using System.Diagnostics;
using Nuri.Constants;
using Nuri.Skia.Rendering;
using Nuri.Skia.Rendering.Text;
using Nuri.UI.Controls;
using Nuri.UI.Events;
using SkiaSharp;

namespace Nuri.Skia.Input
{
    public sealed class InputRouter
    {
        private SkiaNode? _root;

        public InputRouter()
        {
            Focus.HoverChanged += OnHoverChanged;
            Focus.FocusChanged += OnFocusChanged;
        }

        public FocusManager Focus { get; } = new FocusManager();

        public Action? InvalidateRequested { get; set; }

        public Action<bool>? CaretTimerRequested { get; set; }

        public Action<int, int>? CompositionWindowRequested { get; set; }

        public void SetRoot(SkiaNode? root)
        {
            _root = root;
            Focus.PruneStale(root);
        }

        public void RouteMouseDown(MouseInputEvent mouse)
        {
            if (_root == null)
                return;

            var target = HitTester.HitTest(_root, mouse.X, mouse.Y);
            Debug.WriteLine($"[Nuri.Skia] MouseDown {mouse.Button} at ({mouse.X},{mouse.Y}) -> {target?.Id ?? "none"}");

            if (target != null && TryBeginThumbDrag(target, mouse.X, mouse.Y))
            {
                Focus.SetPressed(target);
                return;
            }

            Focus.SetPressed(target);

            if (target != null && FocusManager.IsFocusable(target))
                Focus.SetFocus(target);

            if (target == null)
                return;

            if (target.IsEditable)
            {
                target.CaretIndex = CaretIndexFromX(target, mouse.X);
                target.CaretVisible = true;
                UpdateCompositionWindow(target);
            }

            var invoked = new HashSet<VirtualEvent>();
            var bubble = HitTester.BuildBubblePath(target);
            var tunnel = HitTester.BuildTunnelPath(target);
            var changedButton = ToPointerButton(mouse.Button);

            EventDispatcher.DispatchTunnel(
                tunnel,
                ToButtonPreviewDownKey(mouse.Button),
                node => EventDispatcher.ToPointerEvent(mouse, node, changedButton),
                invoked);

            EventDispatcher.DispatchBubble(
                bubble,
                ToButtonDownKey(mouse.Button),
                node => EventDispatcher.ToPointerEvent(mouse, node, changedButton),
                invoked);

            RequestInvalidate();
        }

        public void RouteMouseMove(float x, float y)
        {
            if (_root == null)
                return;

            var modifiers = EventDispatcher.GetCurrentModifiers();
            var buttons = EventDispatcher.GetCurrentButtons(null, isDown: false);
            var invoked = new HashSet<VirtualEvent>();

            if (_thumbDragNode != null)
            {
                DragThumb(_thumbDragNode, y);
                return;
            }

            if (Focus.Pressed != null)
            {
                var captured = Focus.Pressed;
                var move = new MouseInputEvent(x, y, MouseInputButton.None, buttons, modifiers);
                var bubble = HitTester.BuildBubblePath(captured);
                EventDispatcher.DispatchBubble(
                    bubble,
                    EventKeys.MouseMove,
                    node => EventDispatcher.ToPointerEvent(move, node),
                    invoked);
                return;
            }

            var target = HitTester.HitTest(_root, x, y);
            if (Focus.SetHovered(target))
                RequestInvalidate();

            if (target == null)
                return;

            var tunnel = HitTester.BuildTunnelPath(target);
            EventDispatcher.DispatchTunnel(
                tunnel,
                EventKeys.PreviewMouseMove,
                node => EventDispatcher.ToPointerEvent(
                    new MouseInputEvent(x, y, MouseInputButton.None, buttons, modifiers), node),
                invoked);

            var moveEvent = new MouseInputEvent(x, y, MouseInputButton.None, buttons, modifiers);
            var path = HitTester.BuildBubblePath(target);
            EventDispatcher.DispatchBubble(
                path,
                EventKeys.MouseMove,
                node => EventDispatcher.ToPointerEvent(moveEvent, node),
                invoked);
        }

        public void RouteMouseUp(MouseInputEvent mouse)
        {
            if (_root == null)
                return;

            if (_thumbDragNode != null)
            {
                _thumbDragNode = null;
                Focus.ClearPressed();
                RequestInvalidate();
                return;
            }

            var pressed = Focus.Pressed;
            var target = pressed ?? HitTester.HitTest(_root, mouse.X, mouse.Y);
            Debug.WriteLine($"[Nuri.Skia] MouseUp {mouse.Button} at ({mouse.X},{mouse.Y}) -> {target?.Id ?? "none"}");

            Focus.ClearPressed();

            if (target == null)
                return;

            var invoked = new HashSet<VirtualEvent>();
            var bubble = HitTester.BuildBubblePath(target);
            var tunnel = HitTester.BuildTunnelPath(target);
            var changedButton = ToPointerButton(mouse.Button);

            EventDispatcher.DispatchTunnel(
                tunnel,
                ToButtonPreviewUpKey(mouse.Button),
                node => EventDispatcher.ToPointerEvent(mouse, node, changedButton),
                invoked);

            EventDispatcher.DispatchBubble(
                bubble,
                ToButtonUpKey(mouse.Button),
                node => EventDispatcher.ToPointerEvent(mouse, node, changedButton),
                invoked);

            if (pressed != null && ReferenceEquals(pressed, HitTester.HitTest(_root, mouse.X, mouse.Y)))
            {
                if (!ToggleCheckable(bubble))
                    DispatchClick(target, invoked);
            }

            RequestInvalidate();
        }

        private SkiaNode? _thumbDragNode;
        private float _thumbGrabOffsetY;

        public void RouteMouseWheel(WheelInputEvent wheel)
        {
            if (_root == null)
                return;

            var target = HitTester.HitTest(_root, wheel.X, wheel.Y);
            if (target == null)
                return;

            Debug.WriteLine($"[Nuri.Skia] MouseWheel delta={wheel.Delta} at ({wheel.X},{wheel.Y}) -> {target.Id}");

            if (ScrollAncestor(target, out var scrollNode))
            {
                var max = Math.Max(0, scrollNode.ContentHeight - scrollNode.Height);
                scrollNode.ScrollY = Math.Max(0, Math.Min(max, scrollNode.ScrollY - wheel.Delta / 120.0 * 60));
                Debug.WriteLine($"[Nuri.Skia] Scrolled {scrollNode.Id} to {scrollNode.ScrollY}");
                RequestInvalidate();
                return;
            }

            var invoked = new HashSet<VirtualEvent>();
            var tunnel = HitTester.BuildTunnelPath(target);
            EventDispatcher.DispatchTunnel(
                tunnel,
                EventKeys.PreviewMouseWheel,
                node => EventDispatcher.ToPointerWheelEvent(wheel, node),
                invoked);

            var bubble = HitTester.BuildBubblePath(target);
            EventDispatcher.DispatchBubble(
                bubble,
                EventKeys.MouseWheel,
                node => EventDispatcher.ToPointerWheelEvent(wheel, node),
                invoked);
        }

        public void RouteMouseLeaveWindow()
        {
            if (Focus.SetHovered(null))
                RequestInvalidate();
        }

        public void RouteCharInput(char c)
        {
            var target = Focus.Focused;
            if (target == null || !target.IsEditable)
                return;

            if (c < 0x20 || c == 0x7F)
                return;

            target.EditText = target.EditText.Insert(target.CaretIndex, c.ToString());
            target.CaretIndex++;
            target.EditSyncedLength = target.EditText.Length;
            target.CaretVisible = true;
            Debug.WriteLine($"[Nuri.Skia] CharInput '{c}' -> \"{target.EditText}\"");
            EventDispatcher.DispatchDirect(target, EventKeys.TextChanged, target.EditText);
            UpdateCompositionWindow(target);
            RequestInvalidate();
        }

        public void RouteCaretBlink()
        {
            var target = Focus.Focused;
            if (target == null || !target.IsEditable)
                return;

            target.CaretVisible = !target.CaretVisible;
            RequestInvalidate();
        }

        public void RouteImeResult(string text)
        {
            text = (text ?? string.Empty).Replace("\0", string.Empty);

            var target = Focus.Focused;
            if (target == null || !target.IsEditable || string.IsNullOrEmpty(text))
                return;

            target.EditText = target.EditText.Insert(target.CaretIndex, text);
            target.CaretIndex += text.Length;
            target.EditSyncedLength = target.EditText.Length;
            target.ImeComposition = string.Empty;
            target.CaretVisible = true;
            Debug.WriteLine($"[Nuri.Skia] ImeResult \"{text}\" -> \"{target.EditText}\"");
            EventDispatcher.DispatchDirect(target, EventKeys.TextChanged, target.EditText);
            UpdateCompositionWindow(target);
            RequestInvalidate();
        }

        public void RouteImeComposition(string composition, int cursorPos)
        {
            composition = (composition ?? string.Empty).Replace("\0", string.Empty);

            var target = Focus.Focused;
            if (target == null || !target.IsEditable)
                return;

            target.ImeComposition = composition;
            target.ImeCursorPos = Math.Max(0, cursorPos);
            target.CaretVisible = true;
            UpdateCompositionWindow(target);
            RequestInvalidate();
        }

        public void RouteImeCompositionEnd()
        {
            var target = Focus.Focused;
            if (target == null)
                return;

            if (!string.IsNullOrEmpty(target.ImeComposition))
            {
                target.ImeComposition = string.Empty;
                RequestInvalidate();
            }
        }

        private void UpdateCompositionWindow(SkiaNode target)
        {
            if (CompositionWindowRequested == null)
                return;

            var absX = 0f;
            var absY = 0f;
            var current = target;
            while (current != null)
            {
                absX += current.X;
                absY += current.Y;
                current = current.Parent;
            }

            CompositionWindowRequested((int)(absX + target.GetCaretPixelX()), (int)(absY + target.Height));
        }

        public void RouteKeyDown(KeyInputEvent key)
        {
            var target = Focus.Focused ?? _root;
            if (target == null)
                return;

            Debug.WriteLine($"[Nuri.Skia] KeyDown vk=0x{key.VirtualKeyCode:X} key={key.Key} repeat={key.IsRepeat}");

            if (Focus.Focused != null && Focus.Focused.IsEditable && HandleEditingKey(Focus.Focused, key))
            {
                UpdateCompositionWindow(Focus.Focused);
                RequestInvalidate();
                return;
            }

            if ((key.Key == KeyboardKey.Enter || key.Key == KeyboardKey.Space) && !key.IsRepeat)
            {
                if (ActivateFocused(target))
                {
                    RequestInvalidate();
                    return;
                }
            }

            var invoked = new HashSet<VirtualEvent>();
            var tunnel = HitTester.BuildTunnelPath(target);
            EventDispatcher.DispatchTunnel(
                tunnel,
                EventKeys.PreviewKeyDown,
                _ => key.Key,
                invoked);

            var bubble = HitTester.BuildBubblePath(target);
            EventDispatcher.DispatchBubble(
                bubble,
                EventKeys.KeyDown,
                _ => key.Key,
                invoked);
        }

        public void RouteKeyUp(KeyInputEvent key)
        {
            var target = Focus.Focused ?? _root;
            if (target == null)
                return;

            var invoked = new HashSet<VirtualEvent>();
            var tunnel = HitTester.BuildTunnelPath(target);
            EventDispatcher.DispatchTunnel(
                tunnel,
                EventKeys.PreviewKeyUp,
                _ => key.Key,
                invoked);

            var bubble = HitTester.BuildBubblePath(target);
            EventDispatcher.DispatchBubble(
                bubble,
                EventKeys.KeyUp,
                _ => key.Key,
                invoked);
        }

        public void RouteNodesAdded(IReadOnlyList<SkiaNode> nodes)
        {
            foreach (var node in nodes)
                EventDispatcher.DispatchDirect(node, EventKeys.Loaded, null);
        }

        public void RouteNodesRemoved(IReadOnlyList<SkiaNode> nodes)
        {
            foreach (var node in nodes)
                EventDispatcher.DispatchDirect(node, EventKeys.Unloaded, null);
        }

        private static bool HandleEditingKey(SkiaNode target, KeyInputEvent key)
        {
            switch (key.Key)
            {
                case KeyboardKey.Backspace:
                    if (target.CaretIndex > 0)
                    {
                        target.EditText = target.EditText.Remove(target.CaretIndex - 1, 1);
                        target.CaretIndex--;
                        target.EditSyncedLength = target.EditText.Length;
                        EventDispatcher.DispatchDirect(target, EventKeys.TextChanged, target.EditText);
                    }
                    target.CaretVisible = true;
                    return true;
                case KeyboardKey.Delete:
                    if (target.CaretIndex < target.EditText.Length)
                    {
                        target.EditText = target.EditText.Remove(target.CaretIndex, 1);
                        target.EditSyncedLength = target.EditText.Length;
                        EventDispatcher.DispatchDirect(target, EventKeys.TextChanged, target.EditText);
                    }
                    target.CaretVisible = true;
                    return true;
                case KeyboardKey.Left:
                    target.CaretIndex = Math.Max(0, target.CaretIndex - 1);
                    target.CaretVisible = true;
                    return true;
                case KeyboardKey.Right:
                    target.CaretIndex = Math.Min(target.EditText.Length, target.CaretIndex + 1);
                    target.CaretVisible = true;
                    return true;
                default:
                    if (key.VirtualKeyCode == 0x24)
                    {
                        target.CaretIndex = 0;
                        target.CaretVisible = true;
                        return true;
                    }
                    if (key.VirtualKeyCode == 0x23)
                    {
                        target.CaretIndex = target.EditText.Length;
                        target.CaretVisible = true;
                        return true;
                    }
                    return false;
            }
        }

        private bool ActivateFocused(SkiaNode target)
        {
            var bubble = HitTester.BuildBubblePath(target);
            foreach (var node in bubble)
            {
                if (IsCheckable(node))
                {
                    ToggleCheckable(bubble);
                    return true;
                }

                if (IsButtonKind(node))
                {
                    DispatchClick(node, new HashSet<VirtualEvent>());
                    return true;
                }
            }

            return false;
        }

        private static bool IsCheckable(SkiaNode node)
        {
            return node.Type == VirtualControlTypes.Input
                && (node.Kind == InputTypes.Checkbox
                    || node.Kind == InputTypes.Radio
                    || node.Kind == InputTypes.Toggle);
        }

        private static bool IsButtonKind(SkiaNode node)
        {
            return node.Type == VirtualControlTypes.Input
                && (node.Kind == InputTypes.Button
                    || node.Kind == InputTypes.Primary
                    || node.Kind == InputTypes.Secondary
                    || node.Kind == InputTypes.Submit
                    || node.Kind == InputTypes.Destructive
                    || node.Kind == InputTypes.Link);
        }

        private static bool ScrollAncestor(SkiaNode target, out SkiaNode scrollNode)
        {
            var current = target;
            while (current != null)
            {
                if (current.IsScrollable)
                {
                    scrollNode = current;
                    return true;
                }

                current = current.Parent;
            }

            scrollNode = null!;
            return false;
        }

        private static void AbsolutePosition(SkiaNode node, out float x, out float y)
        {
            x = 0;
            y = 0;
            var current = node;
            while (current != null)
            {
                x += current.X;
                y += current.Y;
                current = current.Parent;
            }
        }

        private bool TryBeginThumbDrag(SkiaNode target, float mouseX, float mouseY)
        {
            var current = target;
            while (current != null)
            {
                if (current.IsScrollable)
                {
                    AbsolutePosition(current, out var absX, out var absY);
                    if (current.IsInScrollbar(mouseX - absX, mouseY - absY))
                    {
                        var thumb = current.GetScrollThumb();
                        _thumbDragNode = current;
                        _thumbGrabOffsetY = mouseY - absY - thumb.Top;
                        Debug.WriteLine($"[Nuri.Skia] Thumb drag begin on {current.Id}");
                        RequestInvalidate();
                        return true;
                    }
                }

                current = current.Parent;
            }

            return false;
        }

        private void DragThumb(SkiaNode node, float mouseY)
        {
            AbsolutePosition(node, out _, out var absY);
            var max = Math.Max(0, node.ContentHeight - node.Height);
            var trackRange = Math.Max(1, node.Height - node.GetScrollThumb().Height);
            node.ScrollY = Math.Max(0, Math.Min(max, (mouseY - absY - _thumbGrabOffsetY) / trackRange * max));
            RequestInvalidate();
        }

        private static bool ToggleCheckable(IReadOnlyList<SkiaNode> bubble)
        {
            foreach (var node in bubble)
            {
                if (!IsCheckable(node))
                    continue;

                node.IsChecked = !node.IsChecked;
                var eventKey = node.IsChecked ? EventKeys.Checked : EventKeys.Unchecked;
                Debug.WriteLine($"[Nuri.Skia] Toggled {node.Id} -> {node.IsChecked}");
                EventDispatcher.DispatchDirect(node, eventKey, node.IsChecked);
                return true;
            }

            return false;
        }

        private void DispatchClick(SkiaNode target, ISet<VirtualEvent> invoked)
        {
            var bubble = HitTester.BuildBubblePath(target);
            foreach (var node in bubble)
            {
                if (node.Events.TryGetValue(EventKeys.Click, out _))
                {
                    EventDispatcher.DispatchDirect(node, EventKeys.Click, null, invoked);
                    return;
                }

                if (node.Events.TryGetValue(EventKeys.MouseLeftButtonDown, out _))
                {
                    EventDispatcher.DispatchDirect(node, EventKeys.MouseLeftButtonDown, null, invoked);
                    return;
                }
            }
        }

        private void OnHoverChanged(SkiaNode? old, SkiaNode? current)
        {
            EventDispatcher.DispatchDirect(old, EventKeys.MouseLeave, false);
            EventDispatcher.DispatchDirect(current, EventKeys.MouseEnter, true);
        }

        private void OnFocusChanged(SkiaNode? old, SkiaNode? current)
        {
            Debug.WriteLine($"[Nuri.Skia] Focus: {old?.Id ?? "none"} -> {current?.Id ?? "none"}");
            if (old != null && old.IsEditable)
            {
                old.CaretVisible = false;
                old.ImeComposition = string.Empty;
            }
            if (current != null && current.IsEditable)
            {
                current.CaretIndex = Math.Min(current.CaretIndex, current.EditText.Length);
                current.CaretVisible = true;
            }
            CaretTimerRequested?.Invoke(current != null && current.IsEditable);
            EventDispatcher.DispatchDirect(old, EventKeys.LostFocus, false);
            EventDispatcher.DispatchDirect(current, EventKeys.GotFocus, true);
        }

        private static int CaretIndexFromX(SkiaNode target, float mouseX)
        {
            var absX = 0f;
            var current = target;
            while (current != null)
            {
                absX += current.X;
                current = current.Parent;
            }

            var localX = mouseX - absX - (float)target.Padding.Left - target.TextOffsetX;
            if (localX <= 0)
                return 0;

            var spec = new FontSpec(target.FontFamily, target.FontSize, target.FontWeight);
            var display = target.IsPassword
                ? new string('•', target.EditText.Length)
                : target.EditText;
            var run = TextShaper.Shape(display, spec.Family, spec.Size, spec.Weight);

            var penX = 0f;
            var caret = target.EditText.Length;
            for (var i = 0; i < run.Count; i++)
            {
                if (penX + run.Advances[i] / 2 > localX)
                {
                    caret = Math.Min((int)run.Clusters[i], target.EditText.Length);
                    break;
                }

                penX += run.Advances[i];
            }

            return caret;
        }

        private void RequestInvalidate()
        {
            InvalidateRequested?.Invoke();
        }

        private static PointerButton? ToPointerButton(MouseInputButton button)
        {
            return button switch
            {
                MouseInputButton.Primary => PointerButton.Primary,
                MouseInputButton.Secondary => PointerButton.Secondary,
                _ => null
            };
        }

        private static string ToButtonDownKey(MouseInputButton button)
        {
            return button switch
            {
                MouseInputButton.Secondary => EventKeys.MouseRightButtonDown,
                _ => EventKeys.MouseLeftButtonDown
            };
        }

        private static string ToButtonPreviewDownKey(MouseInputButton button)
        {
            return button switch
            {
                MouseInputButton.Secondary => EventKeys.PreviewMouseRightButtonDown,
                _ => EventKeys.PreviewMouseLeftButtonDown
            };
        }

        private static string ToButtonUpKey(MouseInputButton button)
        {
            return button switch
            {
                MouseInputButton.Secondary => EventKeys.MouseRightButtonUp,
                _ => EventKeys.MouseLeftButtonUp
            };
        }

        private static string ToButtonPreviewUpKey(MouseInputButton button)
        {
            return button switch
            {
                MouseInputButton.Secondary => EventKeys.PreviewMouseRightButtonUp,
                _ => EventKeys.PreviewMouseLeftButtonUp
            };
        }
    }
}
