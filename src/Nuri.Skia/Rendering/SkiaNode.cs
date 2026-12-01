using System;
using System.Collections.Generic;
using Nuri.Skia.Rendering.Text;
using Nuri.UI.Controls;
using Nuri.UI.Values;
using SkiaSharp;

namespace Nuri.Skia.Rendering
{
    public sealed class SkiaNode
    {
        private readonly List<SkiaNode> _children = new();

        public string Id { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;

        public float X { get; set; }
        public float Y { get; set; }
        public float Width { get; set; }
        public float Height { get; set; }

        public SKColor BackgroundColor { get; set; } = SKColors.Transparent;
        public SKColor ForegroundColor { get; set; } = SKColors.Black;
        public float CornerRadius { get; set; }
        public SKColor BorderColor { get; set; } = SKColors.Transparent;
        public float BorderThickness { get; set; }
        public float FontSize { get; set; } = 14;
        public SKFontStyleWeight FontWeight { get; set; } = SKFontStyleWeight.Normal;
        public string? FontFamily { get; set; }
        public string? Text { get; set; }
        public TextAlignment TextAlign { get; set; } = TextAlignment.Start;
        public TextOverflowKind TextOverflow { get; set; } = TextOverflowKind.Clip;
        public bool IsChecked { get; set; }
        public bool IsEditable { get; set; }
        public bool IsPassword { get; set; }
        public string EditText { get; set; } = string.Empty;
        public int CaretIndex { get; set; }
        public int EditSyncedLength { get; set; }
        public string ImeComposition { get; set; } = string.Empty;
        public int ImeCursorPos { get; set; }
        public bool CaretVisible { get; set; }
        public float TextOffsetX { get; set; }
        public double ContentWidth { get; set; }
        public double ContentHeight { get; set; }
        public Nuri.UI.Virtualization.IVirtualizedItemsSource? VirtualizedSource { get; set; }
        public Nuri.UI.Virtualization.IVirtualizedItemsSource? RealizedSource { get; private set; }
        public int RealizedFrom { get; private set; } = -1;
        public int RealizedCount { get; private set; }

        public void ClearChildren()
        {
            foreach (var child in _children)
                child.Parent = null;

            _children.Clear();
        }

        public void SetRealizedRange(Nuri.UI.Virtualization.IVirtualizedItemsSource source, int from, int count)
        {
            RealizedSource = source;
            RealizedFrom = from;
            RealizedCount = count;
        }
        public bool IsVisible { get; set; } = true;
        public bool IsHovered { get; set; }
        public bool IsPressed { get; set; }
        public bool IsFocused { get; set; }
        public bool ClipToBounds { get; set; }

        public double? ExplicitWidth { get; set; }
        public double? ExplicitHeight { get; set; }
        public double? MinWidth { get; set; }
        public double? MinHeight { get; set; }
        public double? MaxWidth { get; set; }
        public double? MaxHeight { get; set; }
        public ThicknessValue Padding { get; set; }
        public double Spacing { get; set; }
        public double RowSpacing { get; set; }
        public double ColumnSpacing { get; set; }
        public double Grow { get; set; }
        public int GridRow { get; set; }
        public int GridColumn { get; set; }
        public int GridRowSpan { get; set; } = 1;
        public int GridColumnSpan { get; set; } = 1;
        public List<LengthValue> RowDefinitions { get; } = new();
        public List<LengthValue> ColumnDefinitions { get; } = new();
        public double OffsetX { get; set; }
        public double OffsetY { get; set; }
        public double ScrollX { get; set; }
        public double ScrollY { get; set; }
        public float Opacity { get; set; } = 1;
        public float TranslateX { get; set; }
        public float TranslateY { get; set; }
        public float ScaleX { get; set; } = 1;
        public float ScaleY { get; set; } = 1;
        public float Rotation { get; set; }
        public double DesiredWidth { get; set; }
        public double DesiredHeight { get; set; }

        public Dictionary<string, object?> Events { get; } = new(StringComparer.Ordinal);

        private bool HasHoverFeedback
        {
            get
            {
                if (Type == VirtualControlTypes.Input)
                    return true;

                return Events.ContainsKey(Nuri.Constants.EventKeys.Click)
                    || Events.ContainsKey(Nuri.Constants.EventKeys.MouseLeftButtonDown)
                    || Events.ContainsKey(Nuri.Constants.EventKeys.MouseEnter);
            }
        }

        public IReadOnlyList<SkiaNode> Children => _children;

        public SkiaNode? Parent { get; set; }

        public void SetAnimatedColor(string propertyName, SKColor color)
        {
            if (propertyName == Nuri.Constants.PropertyKeys.Foreground)
                ForegroundColor = color;
            else
                BackgroundColor = color;
        }

        public void SetEvents(IReadOnlyDictionary<string, object?> events)
        {
            Events.Clear();
            foreach (var pair in events)
                Events[pair.Key] = pair.Value;
        }

        public void AddEvent(string eventKey, object? handler)
        {
            Events[eventKey] = handler;
        }

        public void RemoveEvent(string eventKey)
        {
            Events.Remove(eventKey);
        }

        public void AddChild(SkiaNode child)
        {
            child.Parent = this;
            _children.Add(child);
        }

        public void InsertChild(int index, SkiaNode child)
        {
            child.Parent = this;
            _children.Insert(index, child);
        }

        public void RemoveChild(SkiaNode child)
        {
            child.Parent = null;
            _children.Remove(child);
        }

        public void RemoveChildAt(int index)
        {
            if (index >= 0 && index < _children.Count)
            {
                _children[index].Parent = null;
                _children.RemoveAt(index);
            }
        }

        public void MoveChild(int oldIndex, int newIndex)
        {
            if (oldIndex == newIndex || oldIndex < 0 || oldIndex >= _children.Count)
                return;

            var child = _children[oldIndex];
            _children.RemoveAt(oldIndex);
            _children.Insert(newIndex, child);
        }

        public void Draw(SKCanvas canvas)
        {
            if (!IsVisible || Opacity <= 0)
                return;

            var useLayer = Opacity < 1;
            if (useLayer)
            {
                using var layerPaint = new SKPaint
                {
                    Color = new SKColor(255, 255, 255, (byte)(Opacity * 255))
                };
                canvas.SaveLayer(layerPaint);
            }

            try
            {
                var transformed = Math.Abs(Rotation) > 0.001f
                    || Math.Abs(ScaleX - 1) > 0.001f
                    || Math.Abs(ScaleY - 1) > 0.001f;

                if (transformed)
                {
                    canvas.Save();
                    canvas.Translate(Width / 2, Height / 2);
                    canvas.RotateDegrees(Rotation);
                    canvas.Scale(ScaleX, ScaleY);
                    canvas.Translate(-Width / 2, -Height / 2);
                }

                try
                {
                    DrawBackground(canvas);
                    DrawInputChrome(canvas);
                    DrawText(canvas);
                    DrawCaret(canvas);
                    DrawImeComposition(canvas);
                    DrawChildren(canvas);
                    DrawScrollbar(canvas);
                    DrawStateOverlay(canvas);
                }
                finally
                {
                    if (transformed)
                        canvas.Restore();
                }
            }
            finally
            {
                if (useLayer)
                    canvas.Restore();
            }
        }

        public float GetCaretPixelX()
        {
            var spec = new FontSpec(FontFamily, FontSize, FontWeight);
            var run = TextShaper.Shape(DisplayText, spec.Family, spec.Size, spec.Weight);
            var caretIndex = Math.Max(0, Math.Min(CaretIndex, EditText.Length));

            var caretX = 0f;
            for (var i = 0; i < run.Count; i++)
            {
                if (run.Clusters[i] >= (uint)caretIndex)
                    break;

                caretX += run.Advances[i];
            }

            if (!string.IsNullOrEmpty(ImeComposition))
            {
                var composition = TextShaper.Shape(ImeComposition, spec.Family, spec.Size, spec.Weight);
                caretX += composition.Width;
            }

            return (float)(Padding.Left + TextOffsetX + caretX);
        }

        private void DrawImeComposition(SKCanvas canvas)
        {
            if (!IsEditable || string.IsNullOrEmpty(ImeComposition) || ForegroundColor.Alpha == 0)
                return;

            var pad = Padding;
            var spec = new FontSpec(FontFamily, FontSize, FontWeight);
            var run = TextShaper.Shape(ImeComposition, spec.Family, spec.Size, spec.Weight);
            var (_, lineHeight) = FontManager.GetLineMetrics(spec.Family, spec.Size, spec.Weight);

            using var paint = new SKPaint { Color = ForegroundColor, IsAntialias = true };

            var previewX = GetCaretPixelX() - run.Width;
            var baseline = (float)(pad.Top + (Height - pad.Top - pad.Bottom - lineHeight) / 2 - FontManager.GetLineMetrics(spec.Family, spec.Size, spec.Weight).Ascent);

            DrawShapedSpans(canvas, paint, run, 0, run.Count, previewX, baseline);

            using var underline = new SKPaint { Color = new SKColor(0x60, 0xA5, 0xFA), Style = SKPaintStyle.Fill };
            canvas.DrawRect(previewX, baseline + 2, run.Width, 2, underline);
        }

        public bool IsScrollable => ClipToBounds && ContentHeight > Height + 1;

        public SKRect GetScrollThumb()
        {
            const float trackWidth = 10f;
            if (!IsScrollable)
                return SKRect.Empty;

            var trackH = Height;
            var thumbH = Math.Max(24f, Height * (Height / (float)ContentHeight));
            var maxY = Math.Max(1, (float)ContentHeight - Height);
            var thumbY = (float)(ScrollY / maxY * (trackH - thumbH));
            return new SKRect(Width - trackWidth, thumbY, Width, thumbY + thumbH);
        }

        public bool IsInScrollbar(float localX, float localY)
        {
            if (!IsScrollable)
                return false;

            return localX >= Width - 12 && localX <= Width && localY >= 0 && localY <= Height;
        }

        private void DrawScrollbar(SKCanvas canvas)
        {
            if (!IsScrollable)
                return;

            using var track = new SKPaint { Color = new SKColor(255, 255, 255, 18), Style = SKPaintStyle.Fill };
            canvas.DrawRect(Width - 10, 0, 10, Height, track);

            using var thumb = new SKPaint { Color = new SKColor(148, 163, 184, 160), Style = SKPaintStyle.Fill, IsAntialias = true };
            var thumbRect = GetScrollThumb();
            canvas.DrawRoundRect(thumbRect, 4, 4, thumb);
        }

        private string DisplayText
        {
            get
            {
                if (!IsEditable)
                    return Text ?? string.Empty;

                if (IsPassword)
                    return new string('•', EditText.Length);

                return EditText;
            }
        }

        private void DrawCaret(SKCanvas canvas)
        {
            if (!IsEditable || !IsFocused || !CaretVisible)
                return;

            var pad = Padding;
            var spec = new FontSpec(FontFamily, FontSize, FontWeight);
            var (_, lineHeight) = FontManager.GetLineMetrics(spec.Family, spec.Size, spec.Weight);
            var x = GetCaretPixelX();
            var y = (float)(pad.Top + (Height - pad.Top - pad.Bottom - lineHeight) / 2);

            using var caret = new SKPaint { Color = ForegroundColor, Style = SKPaintStyle.Fill };
            canvas.DrawRect(x, y, 2, lineHeight, caret);
        }

        private void DrawInputChrome(SKCanvas canvas)
        {
            if (Type != VirtualControlTypes.Input)
                return;

            switch (Kind)
            {
                case InputTypes.Checkbox:
                    DrawCheckBox(canvas);
                    break;
                case InputTypes.Radio:
                    DrawRadio(canvas);
                    break;
                case InputTypes.Toggle:
                    DrawToggle(canvas);
                    break;
            }
        }

        private void DrawCheckBox(SKCanvas canvas)
        {
            var boxSize = 18f;
            var boxX = 4f;
            var boxY = (Height - boxSize) / 2;

            using var border = new SKPaint
            {
                Color = new SKColor(0x60, 0x5E, 0x5C),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1.5f,
                IsAntialias = true
            };
            using var fill = new SKPaint
            {
                Color = new SKColor(0x00, 0x78, 0xD4),
                Style = SKPaintStyle.Fill,
                IsAntialias = true
            };

            var rect = new SKRect(boxX, boxY, boxX + boxSize, boxY + boxSize);
            if (IsChecked)
                canvas.DrawRoundRect(rect, 4, 4, fill);
            canvas.DrawRoundRect(rect, 4, 4, border);

            if (!IsChecked)
                return;

            using var check = new SKPaint
            {
                Color = SKColors.White,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 2.5f,
                StrokeCap = SKStrokeCap.Round,
                IsAntialias = true
            };
            using var path = new SKPath();
            path.MoveTo(boxX + 4, boxY + 9);
            path.LineTo(boxX + 8, boxY + 13);
            path.LineTo(boxX + 14, boxY + 5);
            canvas.DrawPath(path, check);
        }

        private void DrawRadio(SKCanvas canvas)
        {
            var centerX = 13f;
            var centerY = Height / 2;
            var radius = 9f;

            using var border = new SKPaint
            {
                Color = new SKColor(0x60, 0x5E, 0x5C),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1.5f,
                IsAntialias = true
            };
            canvas.DrawCircle(centerX, centerY, radius, border);

            if (!IsChecked)
                return;

            using var dot = new SKPaint
            {
                Color = new SKColor(0x00, 0x78, 0xD4),
                Style = SKPaintStyle.Fill,
                IsAntialias = true
            };
            canvas.DrawCircle(centerX, centerY, 4.5f, dot);
        }

        private void DrawToggle(SKCanvas canvas)
        {
            var trackW = 40f;
            var trackH = 20f;
            var trackX = 2f;
            var trackY = (Height - trackH) / 2;
            var centerY = trackY + trackH / 2;
            var trackRect = new SKRect(trackX, trackY, trackX + trackW, trackY + trackH);

            if (IsChecked)
            {
                using var track = new SKPaint
                {
                    Color = new SKColor(0x00, 0x78, 0xD4),
                    Style = SKPaintStyle.Fill,
                    IsAntialias = true
                };
                canvas.DrawRoundRect(trackRect, 10, 10, track);

                using var knob = new SKPaint { Color = SKColors.White, Style = SKPaintStyle.Fill, IsAntialias = true };
                canvas.DrawCircle(trackX + trackW - 10, centerY, 6, knob);
            }
            else
            {
                using var outline = new SKPaint
                {
                    Color = new SKColor(0x60, 0x5E, 0x5C),
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = 1.5f,
                    IsAntialias = true
                };
                canvas.DrawRoundRect(trackRect, 10, 10, outline);

                using var knob = new SKPaint
                {
                    Color = new SKColor(0x60, 0x5E, 0x5C),
                    Style = SKPaintStyle.Fill,
                    IsAntialias = true
                };
                canvas.DrawCircle(trackX + 10, centerY, 6, knob);
            }

            TextOffsetX = trackW + 8;
        }

        private void DrawChildren(SKCanvas canvas)
        {
            if (ClipToBounds)
            {
                canvas.Save();
                canvas.ClipRect(new SKRect(0, 0, Width, Height));
            }

            foreach (var child in _children)
            {
                canvas.Save();
                canvas.Translate(child.X + child.TranslateX, child.Y + child.TranslateY);
                child.Draw(canvas);
                canvas.Restore();
            }

            if (ClipToBounds)
                canvas.Restore();
        }

        private void DrawBackground(SKCanvas canvas)
        {
            if (BackgroundColor.Alpha != 0)
            {
                using var paint = new SKPaint
                {
                    Color = BackgroundColor,
                    IsAntialias = true,
                    Style = SKPaintStyle.Fill
                };

                if (CornerRadius > 0)
                {
                    var rect = new SKRect(0, 0, Width, Height);
                    canvas.DrawRoundRect(rect, CornerRadius, CornerRadius, paint);
                }
                else
                {
                    canvas.DrawRect(0, 0, Width, Height, paint);
                }
            }

            if (BorderColor.Alpha != 0 && BorderThickness > 0)
            {
                var half = BorderThickness / 2;
                using var border = new SKPaint
                {
                    Color = BorderColor,
                    IsAntialias = true,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = BorderThickness
                };

                if (CornerRadius > 0)
                {
                    var radius = Math.Max(0, CornerRadius - half);
                    canvas.DrawRoundRect(new SKRect(half, half, Width - half, Height - half), radius, radius, border);
                }
                else
                {
                    canvas.DrawRect(half, half, Width - BorderThickness, Height - BorderThickness, border);
                }
            }
        }

        private void DrawStateOverlay(SKCanvas canvas)
        {
            if (IsPressed && HasHoverFeedback)
            {
                using var dim = new SKPaint { Color = new SKColor(0, 0, 0, 60), Style = SKPaintStyle.Fill };
                canvas.DrawRect(0, 0, Width, Height, dim);
            }
            else if (IsHovered && HasHoverFeedback && BackgroundColor.Alpha != 0)
            {
                using var highlight = new SKPaint { Color = new SKColor(255, 255, 255, 28), Style = SKPaintStyle.Fill };
                canvas.DrawRect(0, 0, Width, Height, highlight);
            }

            if (IsFocused)
            {
                using var ring = new SKPaint
                {
                    Color = new SKColor(0x00, 0x78, 0xD4),
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = 2,
                    IsAntialias = true
                };
                canvas.DrawRect(1, 1, Width - 2, Height - 2, ring);
            }
        }

        private void DrawText(SKCanvas canvas)
        {
            var displayText = DisplayText;
            if (string.IsNullOrEmpty(displayText) || ForegroundColor.Alpha == 0)
                return;

            var pad = Padding;
            var contentW = (float)Math.Max(0, Width - pad.Left - pad.Right - TextOffsetX);
            var spec = new FontSpec(FontFamily, FontSize, FontWeight);
            var maxWidth = TextOverflow == TextOverflowKind.Clip ? float.PositiveInfinity : contentW;
            var block = TextLayout.Layout(displayText, spec, maxWidth, TextOverflow);

            using var paint = new SKPaint
            {
                Color = ForegroundColor,
                IsAntialias = true
            };

            var clipText = TextOverflow != TextOverflowKind.Wrap;
            if (clipText)
            {
                canvas.Save();
                canvas.ClipRect(new SKRect(0, 0, Width, Height));
            }

            try
            {
                var baseline = (float)(pad.Top + (Height - pad.Top - pad.Bottom - block.Height) / 2 - block.Ascent);
                for (var i = 0; i < block.Lines.Count; i++)
                {
                    var line = block.Lines[i];
                    if (line.GlyphCount == 0)
                        continue;

                    var lineX = (float)(pad.Left + TextOffsetX + TextLayout.AlignOffset(TextAlign, contentW, line.Width));
                    DrawShapedLine(canvas, paint, line, lineX, baseline + i * block.LineHeight);
                }
            }
            finally
            {
                if (clipText)
                    canvas.Restore();
            }
        }

        private void DrawShapedLine(
            SKCanvas canvas,
            SKPaint paint,
            TextLine line,
            float x,
            float baselineY)
        {
            DrawShapedSpans(canvas, paint, line.Run, line.GlyphStart, line.GlyphCount, x, baselineY);
        }

        private void DrawShapedSpans(
            SKCanvas canvas,
            SKPaint paint,
            ShapedRun run,
            int glyphStart,
            int glyphCount,
            float x,
            float baselineY)
        {
            var penX = x;
            var spanStart = 0;

            for (var i = 0; i <= glyphCount; i++)
            {
                var boundary = i == glyphCount
                    || run.FontIndices[glyphStart + i] != run.FontIndices[glyphStart + spanStart];

                if (!boundary || i == spanStart)
                    continue;

                penX += DrawGlyphSpan(canvas, paint, run, glyphStart + spanStart, i - spanStart, penX, baselineY);
                spanStart = i;
            }
        }

        private float DrawGlyphSpan(
            SKCanvas canvas,
            SKPaint paint,
            ShapedRun run,
            int spanStart,
            int spanCount,
            float spanX,
            float baselineY)
        {
            var family = run.Fonts[run.FontIndices[spanStart]];
            using var font = FontManager.CreateFont(family, FontSize, FontWeight);

            var glyphs = new ushort[spanCount];
            var positions = new SKPoint[spanCount];
            var width = 0f;

            for (var i = 0; i < spanCount; i++)
            {
                var source = spanStart + i;
                glyphs[i] = (ushort)run.Glyphs[source];
                positions[i] = new SKPoint(width + run.XOffsets[source], run.YOffsets[source]);
                width += run.Advances[source];
            }

            using var builder = new SKTextBlobBuilder();
            builder.AddPositionedRun(glyphs, font, positions);
            using var blob = builder.Build();
            if (blob != null)
                canvas.DrawText(blob, spanX, baselineY, paint);

            return width;
        }

        public SkiaNode? HitTest(float x, float y)
        {
            if (!IsVisible)
                return null;

            if (x < 0 || x > Width || y < 0 || y > Height)
                return null;

            for (int i = _children.Count - 1; i >= 0; i--)
            {
                var child = _children[i];
                var localX = x - child.X;
                var localY = y - child.Y;
                var hit = child.HitTest(localX, localY);
                if (hit != null)
                    return hit;
            }

            return this;
        }
    }
}
