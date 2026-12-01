using Nuri.UI.Events;

namespace Nuri.Skia.Input
{
    public enum MouseInputButton
    {
        None,
        Primary,
        Secondary,
        Middle
    }

    public sealed class MouseInputEvent
    {
        public MouseInputEvent(float x, float y, MouseInputButton button, PointerButtons buttons, KeyModifiers modifiers)
        {
            X = x;
            Y = y;
            Button = button;
            Buttons = buttons;
            Modifiers = modifiers;
        }

        public float X { get; }

        public float Y { get; }

        public MouseInputButton Button { get; }

        public PointerButtons Buttons { get; }

        public KeyModifiers Modifiers { get; }
    }

    public sealed class WheelInputEvent
    {
        public WheelInputEvent(float x, float y, int delta, PointerButtons buttons, KeyModifiers modifiers)
        {
            X = x;
            Y = y;
            Delta = delta;
            Buttons = buttons;
            Modifiers = modifiers;
        }

        public float X { get; }

        public float Y { get; }

        public int Delta { get; }

        public PointerButtons Buttons { get; }

        public KeyModifiers Modifiers { get; }
    }

    public sealed class KeyInputEvent
    {
        public KeyInputEvent(int virtualKeyCode, KeyboardKey key, KeyModifiers modifiers, bool isRepeat)
        {
            VirtualKeyCode = virtualKeyCode;
            Key = key;
            Modifiers = modifiers;
            IsRepeat = isRepeat;
        }

        public int VirtualKeyCode { get; }

        public KeyboardKey Key { get; }

        public KeyModifiers Modifiers { get; }

        public bool IsRepeat { get; }
    }
}
