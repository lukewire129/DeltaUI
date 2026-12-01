using System;
using System.Collections.Generic;
using System.Diagnostics;
using Nuri.Constants;
using Nuri.Skia.Rendering.Text;
using Nuri.UI.Values;
using SkiaSharp;

namespace Nuri.Skia.Rendering
{
    internal static class SkiaProperties
    {
        public static void ApplyProperty(SkiaNode node, string propertyName, object? value)
        {
            if (value is null)
            {
                ResetProperty(node, propertyName);
                return;
            }

            switch (propertyName)
            {
                case PropertyKeys.Background:
                    node.BackgroundColor = ToSKColor(value);
                    break;

                case PropertyKeys.Foreground:
                    node.ForegroundColor = ToSKColor(value);
                    break;

                case PropertyKeys.Text:
                    node.Text = value.ToString();
                    SyncEditText(node);
                    break;

                case "Content":
                    node.Text = value.ToString();
                    SyncEditText(node);
                    break;

                case PropertyKeys.IsChecked:
                    if (value is bool isChecked)
                        node.IsChecked = isChecked;
                    break;

                case "FontSize":
                    node.FontSize = ToFloat(value, node.FontSize);
                    break;

                case "FontWeight":
                    node.FontWeight = ToFontWeight(value);
                    break;

                case "FontFamily":
                    if (value is FontFamilyValue familyValue)
                        node.FontFamily = familyValue.Source;
                    else if (value is string familyString && !string.IsNullOrEmpty(familyString))
                        node.FontFamily = familyString;
                    break;

                case "HorizontalContentAlignment":
                case "HorizontalAlignment":
                    if (value is HorizontalAlignmentValue alignmentValue)
                    {
                        node.TextAlign = alignmentValue.Kind switch
                        {
                            LayoutAlignmentKind.Center => TextAlignment.Center,
                            LayoutAlignmentKind.End => TextAlignment.End,
                            _ => TextAlignment.Start
                        };
                    }
                    break;

                case PropertyKeys.TextOverflow:
                    if (value is TextOverflowValue overflowValue)
                        node.TextOverflow = overflowValue.Kind;
                    break;

                case PropertyKeys.Width:
                    node.ExplicitWidth = ToDouble(value);
                    if (node.ExplicitWidth.HasValue)
                        node.Width = (float)node.ExplicitWidth.Value;
                    break;

                case PropertyKeys.Height:
                    node.ExplicitHeight = ToDouble(value);
                    if (node.ExplicitHeight.HasValue)
                        node.Height = (float)node.ExplicitHeight.Value;
                    break;

                case PropertyKeys.MinWidth:
                    node.MinWidth = ToDouble(value);
                    break;

                case PropertyKeys.MinHeight:
                    node.MinHeight = ToDouble(value);
                    break;

                case PropertyKeys.MaxWidth:
                    node.MaxWidth = ToDouble(value);
                    break;

                case PropertyKeys.MaxHeight:
                    node.MaxHeight = ToDouble(value);
                    break;

                case "CornerRadius":
                    node.CornerRadius = ToCornerRadius(value, node.CornerRadius);
                    break;

                case "BorderBrush":
                    node.BorderColor = ToSKColor(value);
                    break;

                case "BorderThickness":
                    node.BorderThickness = ToBorderThickness(value);
                    break;

                case "Opacity":
                    node.Opacity = Math.Max(0, Math.Min(1, ToFloat(value, node.Opacity)));
                    break;

                case "TranslateX":
                    node.TranslateX = ToFloat(value, node.TranslateX);
                    break;

                case "TranslateY":
                    node.TranslateY = ToFloat(value, node.TranslateY);
                    break;

                case "ScaleX":
                    node.ScaleX = ToFloat(value, node.ScaleX);
                    break;

                case "ScaleY":
                    node.ScaleY = ToFloat(value, node.ScaleY);
                    break;

                case "Rotate":
                    node.Rotation = ToFloat(value, node.Rotation);
                    break;

                case "Margin":
                    if (value is ThicknessValue margin)
                        node.Padding = margin;
                    break;

                case "IsVisible":
                    if (value is bool isVisible)
                        node.IsVisible = isVisible;
                    break;

                case "Padding":
                    if (value is ThicknessValue padding)
                        node.Padding = padding;
                    break;

                case PropertyKeys.Spacing:
                    node.Spacing = ToDouble(value) ?? node.Spacing;
                    break;

                case PropertyKeys.RowSpacing:
                    node.RowSpacing = ToDouble(value) ?? node.RowSpacing;
                    break;

                case PropertyKeys.ColumnSpacing:
                    node.ColumnSpacing = ToDouble(value) ?? node.ColumnSpacing;
                    break;

                case PropertyKeys.Grow:
                    node.Grow = ToDouble(value) ?? node.Grow;
                    break;

                case PropertyKeys.PositionX:
                    node.OffsetX = ToDouble(value) ?? node.OffsetX;
                    break;

                case PropertyKeys.PositionY:
                    node.OffsetY = ToDouble(value) ?? node.OffsetY;
                    break;

                case PropertyKeys.ViewportOffsetX:
                    node.ScrollX = ToDouble(value) ?? node.ScrollX;
                    break;

                case PropertyKeys.ViewportOffsetY:
                    node.ScrollY = ToDouble(value) ?? node.ScrollY;
                    break;

                case "Grid.Row":
                    node.GridRow = ToInt(value, node.GridRow);
                    break;

                case "Grid.Column":
                    node.GridColumn = ToInt(value, node.GridColumn);
                    break;

                case "Grid.RowSpan":
                    node.GridRowSpan = Math.Max(1, ToInt(value, node.GridRowSpan));
                    break;

                case "Grid.ColumnSpan":
                    node.GridColumnSpan = Math.Max(1, ToInt(value, node.GridColumnSpan));
                    break;

                case "RowDefinitions":
                    SetLengths(node.RowDefinitions, value);
                    break;

                case "ColumnDefinitions":
                    SetLengths(node.ColumnDefinitions, value);
                    break;

                case PropertyKeys.Title:
                    break;

                case PropertyKeys.VirtualizedItemsSource:
                    if (value is Nuri.UI.Virtualization.IVirtualizedItemsSource source)
                        node.VirtualizedSource = source;
                    break;

                default:
                    Debug.WriteLine($"[Nuri.Skia] Unmapped property: {propertyName}");
                    break;
            }
        }

        private static void SyncEditText(SkiaNode node)
        {
            if (!node.IsEditable)
                return;

            var incoming = node.Text ?? string.Empty;
            if (node.IsFocused)
            {
                node.CaretIndex = Math.Max(0, Math.Min(
                    node.CaretIndex + (incoming.Length - node.EditSyncedLength),
                    incoming.Length));
            }
            else
            {
                node.CaretIndex = Math.Min(node.CaretIndex, incoming.Length);
            }

            node.EditText = incoming;
            node.EditSyncedLength = incoming.Length;
        }

        public static void ResetProperty(SkiaNode node, string propertyName)
        {
            switch (propertyName)
            {
                case PropertyKeys.Background:
                    node.BackgroundColor = SKColors.Transparent;
                    break;
                case PropertyKeys.Foreground:
                    node.ForegroundColor = SKColors.Black;
                    break;
                case PropertyKeys.Text:
                    node.Text = null;
                    SyncEditText(node);
                    break;
                case "Content":
                    node.Text = null;
                    SyncEditText(node);
                    break;
                case PropertyKeys.IsChecked:
                    node.IsChecked = false;
                    break;
                case "FontSize":
                    node.FontSize = 14;
                    break;
                case "FontWeight":
                    node.FontWeight = SKFontStyleWeight.Normal;
                    break;
                case "FontFamily":
                    node.FontFamily = null;
                    break;
                case "HorizontalContentAlignment":
                case "HorizontalAlignment":
                    node.TextAlign = TextAlignment.Start;
                    break;
                case PropertyKeys.TextOverflow:
                    node.TextOverflow = TextOverflowKind.Clip;
                    break;
                case PropertyKeys.Width:
                    node.ExplicitWidth = null;
                    break;
                case PropertyKeys.Height:
                    node.ExplicitHeight = null;
                    break;
                case PropertyKeys.MinWidth:
                    node.MinWidth = null;
                    break;
                case PropertyKeys.MinHeight:
                    node.MinHeight = null;
                    break;
                case PropertyKeys.MaxWidth:
                    node.MaxWidth = null;
                    break;
                case PropertyKeys.MaxHeight:
                    node.MaxHeight = null;
                    break;
                case "CornerRadius":
                    node.CornerRadius = 0;
                    break;
                case "BorderBrush":
                    node.BorderColor = SKColors.Transparent;
                    break;
                case "BorderThickness":
                    node.BorderThickness = 0;
                    break;
                case "Opacity":
                    node.Opacity = 1;
                    break;
                case "TranslateX":
                    node.TranslateX = 0;
                    break;
                case "TranslateY":
                    node.TranslateY = 0;
                    break;
                case "ScaleX":
                    node.ScaleX = 1;
                    break;
                case "ScaleY":
                    node.ScaleY = 1;
                    break;
                case "Rotate":
                    node.Rotation = 0;
                    break;
                case "Margin":
                    node.Padding = default;
                    break;
                case "IsVisible":
                    node.IsVisible = true;
                    break;
                case "Padding":
                    node.Padding = default;
                    break;
                case PropertyKeys.Spacing:
                    node.Spacing = 0;
                    break;
                case PropertyKeys.RowSpacing:
                    node.RowSpacing = 0;
                    break;
                case PropertyKeys.ColumnSpacing:
                    node.ColumnSpacing = 0;
                    break;
                case PropertyKeys.Grow:
                    node.Grow = 0;
                    break;
                case "Grid.Row":
                    node.GridRow = 0;
                    break;
                case "Grid.Column":
                    node.GridColumn = 0;
                    break;
                case "Grid.RowSpan":
                    node.GridRowSpan = 1;
                    break;
                case "Grid.ColumnSpan":
                    node.GridColumnSpan = 1;
                    break;
                case "RowDefinitions":
                    node.RowDefinitions.Clear();
                    break;
                case "ColumnDefinitions":
                    node.ColumnDefinitions.Clear();
                    break;
            }
        }

        public static SKColor ToSKColor(object? value)
        {
            if (value == null)
                return SKColors.Transparent;

            if (value is SKColor skColor)
                return skColor;

            if (value is ColorValue colorValue)
                return new SKColor(colorValue.R, colorValue.G, colorValue.B, colorValue.A);

            if (value is BrushValue.Solid solidBrush)
                return new SKColor(solidBrush.Color.R, solidBrush.Color.G, solidBrush.Color.B, solidBrush.Color.A);

            if (value is string colorString)
                return ParseColor(colorString);

            if (value is uint uintColor)
                return new SKColor(
                    (byte)((uintColor >> 16) & 0xFF),
                    (byte)((uintColor >> 8) & 0xFF),
                    (byte)(uintColor & 0xFF),
                    (byte)((uintColor >> 24) & 0xFF));

            return SKColors.Transparent;
        }

        private static void SetLengths(List<LengthValue> target, object? value)
        {
            target.Clear();
            if (value is IEnumerable<LengthValue> lengths)
            {
                foreach (var length in lengths)
                    target.Add(length);
            }
        }

        private static double? ToDouble(object? value)
        {
            return value switch
            {
                double d => d,
                float f => f,
                int i => i,
                long l => l,
                LengthValue length when length.Unit == LengthUnit.Pixel => length.Value,
                _ => null
            };
        }

        private static float ToFloat(object? value, float fallback)
        {
            return (float)(ToDouble(value) ?? fallback);
        }

        private static float ToBorderThickness(object? value)
        {
            if (value is ThicknessValue thickness)
                return (float)((thickness.Left + thickness.Top + thickness.Right + thickness.Bottom) / 4);

            return ToFloat(value, 0);
        }

        private static float ToCornerRadius(object? value, float fallback)
        {
            if (value is CornerRadiusValue radius)
                return (float)((radius.TopLeft + radius.TopRight + radius.BottomRight + radius.BottomLeft) / 4);

            return ToFloat(value, fallback);
        }

        private static int ToInt(object? value, int fallback)
        {
            return value switch
            {
                int i => i,
                double d => (int)d,
                float f => (int)f,
                long l => (int)l,
                _ => fallback
            };
        }

        private static SKColor ParseColor(string colorString)
        {
            if (string.IsNullOrEmpty(colorString))
                return SKColors.Transparent;

            try
            {
                var color = SKColor.Parse(colorString);
                return color;
            }
            catch
            {
                Debug.WriteLine($"[Nuri.Skia] Failed to parse color: {colorString}");
                return SKColors.Transparent;
            }
        }

        private static SKFontStyleWeight ToFontWeight(object? value)
        {
            if (value is FontWeightValue fontWeight)
            {
                var weight = fontWeight.OpenTypeWeight;
                return weight switch
                {
                    <= 100 => SKFontStyleWeight.Thin,
                    <= 200 => SKFontStyleWeight.Light,
                    <= 300 => SKFontStyleWeight.Light,
                    <= 400 => SKFontStyleWeight.Normal,
                    <= 500 => SKFontStyleWeight.Medium,
                    <= 600 => SKFontStyleWeight.SemiBold,
                    <= 700 => SKFontStyleWeight.Bold,
                    <= 800 => SKFontStyleWeight.Bold,
                    <= 900 => SKFontStyleWeight.Black,
                    _ => SKFontStyleWeight.Black
                };
            }

            return SKFontStyleWeight.Normal;
        }
    }
}
