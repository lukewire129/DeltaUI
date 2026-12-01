using System;
using System.Collections.Generic;
using System.Diagnostics;
using Nuri.Skia.Rendering;
using Nuri.Skia.Win32;
using Nuri.UI.Events;

namespace Nuri.Skia.Input
{
    internal static class EventDispatcher
    {
        public static void DispatchBubble(
            IReadOnlyList<SkiaNode> bubblePath,
            string eventKey,
            Func<SkiaNode, object?> payloadFor,
            ISet<VirtualEvent>? invoked = null)
        {
            foreach (var node in bubblePath)
            {
                if (!node.Events.TryGetValue(eventKey, out var value) || value is not VirtualEvent virtualEvent)
                    continue;

                if (invoked != null && !invoked.Add(virtualEvent))
                    continue;

                var payload = payloadFor(node);
                Invoke(virtualEvent, payload);

                if (payload is PointerEvent pointerEvent && pointerEvent.Handled)
                    break;
            }
        }

        public static void DispatchTunnel(
            IReadOnlyList<SkiaNode> tunnelPath,
            string eventKey,
            Func<SkiaNode, object?> payloadFor,
            ISet<VirtualEvent>? invoked = null)
        {
            foreach (var node in tunnelPath)
            {
                if (!node.Events.TryGetValue(eventKey, out var value) || value is not VirtualEvent virtualEvent)
                    continue;

                if (invoked != null && !invoked.Add(virtualEvent))
                    continue;

                var payload = payloadFor(node);
                Invoke(virtualEvent, payload);

                if (payload is PointerEvent pointerEvent && pointerEvent.Handled)
                    break;
            }
        }

        public static void DispatchDirect(
            SkiaNode? node,
            string eventKey,
            object? payload,
            ISet<VirtualEvent>? invoked = null)
        {
            if (node == null)
                return;

            if (!node.Events.TryGetValue(eventKey, out var value) || value is not VirtualEvent virtualEvent)
                return;

            if (invoked != null && !invoked.Add(virtualEvent))
                return;

            Invoke(virtualEvent, payload);
        }

        public static PointerEvent ToPointerEvent(
            MouseInputEvent mouse,
            SkiaNode source,
            PointerButton? changedButton = null)
        {
            ToLocal(mouse.X, mouse.Y, source, out var localX, out var localY);
            return new PointerEvent(
                mouse.X,
                mouse.Y,
                mouse.Buttons,
                mouse.Modifiers,
                changedButton,
                localX,
                localY);
        }

        public static PointerWheelEvent ToPointerWheelEvent(WheelInputEvent wheel, SkiaNode source)
        {
            ToLocal(wheel.X, wheel.Y, source, out var localX, out var localY);
            return new PointerWheelEvent(
                wheel.X,
                wheel.Y,
                0,
                wheel.Delta,
                wheel.Buttons,
                wheel.Modifiers,
                localX,
                localY);
        }

        public static KeyboardKey ToKeyboardKey(int virtualKeyCode)
        {
            return virtualKeyCode switch
            {
                NativeMethods.VK_UP => KeyboardKey.Up,
                NativeMethods.VK_DOWN => KeyboardKey.Down,
                NativeMethods.VK_LEFT => KeyboardKey.Left,
                NativeMethods.VK_RIGHT => KeyboardKey.Right,
                NativeMethods.VK_RETURN => KeyboardKey.Enter,
                NativeMethods.VK_ESCAPE => KeyboardKey.Escape,
                NativeMethods.VK_TAB => KeyboardKey.Tab,
                NativeMethods.VK_SPACE => KeyboardKey.Space,
                NativeMethods.VK_BACK => KeyboardKey.Backspace,
                NativeMethods.VK_DELETE => KeyboardKey.Delete,
                _ => KeyboardKey.Unknown
            };
        }

        public static KeyModifiers GetCurrentModifiers()
        {
            var modifiers = KeyModifiers.None;
            if ((NativeMethods.GetKeyState(NativeMethods.VK_CONTROL) & 0x8000) != 0)
                modifiers |= KeyModifiers.Control;
            if ((NativeMethods.GetKeyState(NativeMethods.VK_SHIFT) & 0x8000) != 0)
                modifiers |= KeyModifiers.Shift;
            if ((NativeMethods.GetKeyState(NativeMethods.VK_MENU) & 0x8000) != 0)
                modifiers |= KeyModifiers.Alt;
            return modifiers;
        }

        public static PointerButtons GetCurrentButtons(MouseInputButton? pressedButton, bool isDown)
        {
            var buttons = PointerButtons.None;
            if ((NativeMethods.GetKeyState(0x01) & 0x8000) != 0)
                buttons |= PointerButtons.Primary;
            if ((NativeMethods.GetKeyState(0x02) & 0x8000) != 0)
                buttons |= PointerButtons.Secondary;
            if ((NativeMethods.GetKeyState(0x04) & 0x8000) != 0)
                buttons |= PointerButtons.Middle;

            if (pressedButton != null && isDown)
            {
                buttons |= pressedButton switch
                {
                    MouseInputButton.Primary => PointerButtons.Primary,
                    MouseInputButton.Secondary => PointerButtons.Secondary,
                    MouseInputButton.Middle => PointerButtons.Middle,
                    _ => PointerButtons.None
                };
            }

            return buttons;
        }

        private static void ToLocal(float x, float y, SkiaNode source, out double localX, out double localY)
        {
            var absoluteX = 0f;
            var absoluteY = 0f;
            var current = source;
            while (current != null)
            {
                absoluteX += current.X;
                absoluteY += current.Y;
                current = current.Parent;
            }

            localX = x - absoluteX;
            localY = y - absoluteY;
        }

        private static void Invoke(VirtualEvent virtualEvent, object? payload)
        {
            try
            {
                var handler = virtualEvent.Handler;
                var parameters = handler.Method.GetParameters();

                if (parameters.Length == 0 || payload == null)
                {
                    handler.DynamicInvoke();
                    return;
                }

                handler.DynamicInvoke(payload);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Nuri.Skia] Event handler failed ({virtualEvent.Kind}): {ex.Message}");
            }
        }
    }
}
