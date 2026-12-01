using System;
using System.Diagnostics;
using Nuri.Constants;
using Nuri.Skia.Rendering.Text;
using Nuri.UI.Controls;
using Nuri.UI.Values;
using Nuri.VirtualDom;
using SkiaSharp;

namespace Nuri.Skia.Rendering
{
    internal static class SkiaControls
    {
        public static SkiaNode Create(VirtualEntry entry)
        {
            var node = new SkiaNode
            {
                Id = entry.Id,
                Type = entry.Type,
                Kind = entry.Kind
            };

            switch (entry.Type)
            {
                case VirtualControlTypes.Div:
                    CreateDiv(node, entry);
                    break;

                case VirtualControlTypes.Text:
                    CreateText(node, entry);
                    break;

                case VirtualControlTypes.Input:
                    CreateInput(node, entry);
                    break;

                case VirtualControlTypes.Items:
                    CreateItems(node, entry);
                    break;

                case VirtualControlTypes.Window:
                    CreateWindow(node, entry);
                    break;

                default:
                    Debug.WriteLine($"[Nuri.Skia] Unknown control type: {entry.Type}");
                    break;
            }

            return node;
        }

        private static void CreateDiv(SkiaNode node, VirtualEntry entry)
        {
            node.BackgroundColor = SKColors.Transparent;
            node.ClipToBounds = entry.Kind == DivTypes.Scroll || entry.Kind == DivTypes.Viewport;

            switch (entry.Kind)
            {
                case DivTypes.Block:
                case DivTypes.Column:
                case DivTypes.Row:
                case DivTypes.Grid:
                case DivTypes.Scroll:
                case DivTypes.Absolute:
                case DivTypes.Viewport:
                case DivTypes.Wrap:
                    break;
            }
        }

        private static void CreateText(SkiaNode node, VirtualEntry entry)
        {
            node.ForegroundColor = SKColors.Black;

            if (entry.Properties.TryGetValue(PropertyKeys.Text, out var textValue))
                node.Text = textValue?.ToString();
        }

        private static void CreateInput(SkiaNode node, VirtualEntry entry)
        {
            node.ForegroundColor = SKColors.White;

            var buttonPadding = new ThicknessValue(16, 8, 16, 8);
            switch (entry.Kind)
            {
                case InputTypes.Button:
                case InputTypes.Submit:
                    node.BackgroundColor = SKColors.White;
                    node.ForegroundColor = new SKColor(0x1B, 0x1B, 0x1B);
                    node.BorderColor = new SKColor(0xC8, 0xC6, 0xC4);
                    node.BorderThickness = 1;
                    node.CornerRadius = 4;
                    node.Padding = buttonPadding;
                    break;
                case InputTypes.Primary:
                    node.BackgroundColor = new SKColor(0x00, 0x78, 0xD4);
                    node.ForegroundColor = SKColors.White;
                    node.CornerRadius = 4;
                    node.Padding = buttonPadding;
                    break;
                case InputTypes.Secondary:
                    node.BackgroundColor = SKColors.Transparent;
                    node.ForegroundColor = new SKColor(0x1B, 0x1B, 0x1B);
                    node.BorderColor = new SKColor(0xC8, 0xC6, 0xC4);
                    node.BorderThickness = 1;
                    node.CornerRadius = 4;
                    node.Padding = buttonPadding;
                    break;
                case InputTypes.Destructive:
                    node.BackgroundColor = new SKColor(0xD1, 0x34, 0x38);
                    node.ForegroundColor = SKColors.White;
                    node.CornerRadius = 4;
                    node.Padding = buttonPadding;
                    break;
                case InputTypes.Link:
                    node.BackgroundColor = SKColors.Transparent;
                    node.ForegroundColor = new SKColor(0x00, 0x67, 0xC0);
                    node.Padding = buttonPadding;
                    break;
                case InputTypes.Toggle:
                    node.BackgroundColor = SKColors.Transparent;
                    node.ForegroundColor = new SKColor(0x1B, 0x1B, 0x1B);
                    node.CornerRadius = 0;
                    node.MinWidth = 48;
                    node.MinHeight = 20;
                    node.TextOffsetX = 48;
                    break;
                case InputTypes.Checkbox:
                case InputTypes.Radio:
                    node.BackgroundColor = SKColors.Transparent;
                    node.ForegroundColor = new SKColor(0x1B, 0x1B, 0x1B);
                    node.TextOffsetX = 26;
                    node.TextAlign = Text.TextAlignment.Start;
                    break;
                case InputTypes.Text:
                case InputTypes.Password:
                    node.BackgroundColor = SKColors.White;
                    node.ForegroundColor = new SKColor(0x1B, 0x1B, 0x1B);
                    node.BorderColor = new SKColor(0x8A, 0x88, 0x86);
                    node.BorderThickness = 1;
                    node.CornerRadius = 4;
                    node.IsEditable = true;
                    node.IsPassword = entry.Kind == InputTypes.Password;
                    node.Padding = new ThicknessValue(12, 8, 12, 8);
                    break;
            }

            if (entry.Properties.TryGetValue("Content", out var contentValue))
                node.Text = contentValue?.ToString();
            if (entry.Properties.TryGetValue(PropertyKeys.Text, out var textValue))
                node.Text = textValue?.ToString();

            node.EditText = node.Text ?? string.Empty;
            node.CaretIndex = node.EditText.Length;
            node.EditSyncedLength = node.EditText.Length;

            if (entry.Properties.TryGetValue(PropertyKeys.IsChecked, out var checkedValue) && checkedValue is bool isChecked)
                node.IsChecked = isChecked;
        }

        private static void CreateItems(SkiaNode node, VirtualEntry entry)
        {
            node.BackgroundColor = SKColors.Transparent;
            node.ClipToBounds = true;

            if (entry.Properties.TryGetValue(PropertyKeys.VirtualizedItemsSource, out var sourceValue)
                && sourceValue is Nuri.UI.Virtualization.IVirtualizedItemsSource source)
                node.VirtualizedSource = source;
        }

        private static void CreateWindow(SkiaNode node, VirtualEntry entry)
        {
            node.BackgroundColor = SKColors.White;
        }
    }
}
