using System;
using System.Collections.Generic;
using System.Diagnostics;
using Nuri.Skia.Rendering;
using Nuri.UI.Controls;
using Nuri.UI.Values;
using Nuri.VirtualDom;

namespace Nuri.Skia.Rendering.Layout
{
    internal static class LayoutEngine
    {
        [ThreadStatic]
        private static Func<VirtualEntry, SkiaNode>? _buildItemNode;

        [ThreadStatic]
        private static Action<SkiaNode>? _evictItemNode;

        internal static Func<VirtualEntry, SkiaNode>? BuildItemNode => _buildItemNode;

        internal static Action<SkiaNode>? EvictItemNode => _evictItemNode;

        public static void Arrange(
            SkiaNode root,
            double availableWidth,
            double availableHeight,
            Func<VirtualEntry, SkiaNode>? buildItemNode = null,
            Action<SkiaNode>? evictItemNode = null)
        {
            if (root == null)
                return;

            var prevBuild = _buildItemNode;
            var prevEvict = _evictItemNode;
            if (buildItemNode != null)
                _buildItemNode = buildItemNode;
            if (evictItemNode != null)
                _evictItemNode = evictItemNode;

            try
            {
                Measure(root, availableWidth, availableHeight);
                ArrangeNode(root, 0, 0, ClampW(root, availableWidth), ClampH(root, availableHeight));
            }
            finally
            {
                _buildItemNode = prevBuild;
                _evictItemNode = prevEvict;
            }
        }

        private static void Measure(SkiaNode node, double availW, double availH)
        {
            var pad = node.Padding;
            var contentW = Math.Max(0, availW - pad.Left - pad.Right);
            var contentH = Math.Max(0, availH - pad.Top - pad.Bottom);

            double desiredW;
            double desiredH;

            if (node.VirtualizedSource != null)
            {
                (desiredW, desiredH) = VirtualizedHost.Measure(node, availW, availH);
                desiredW += pad.Left + pad.Right;
                desiredH += pad.Top + pad.Bottom;
            }
            else if (node.Type == VirtualControlTypes.Div || node.Type == VirtualControlTypes.Window)
            {
                switch (node.Kind)
                {
                    case DivTypes.Column:
                        MeasureColumn(node, contentW, out desiredW, out desiredH);
                        break;
                    case DivTypes.Row:
                        MeasureRow(node, contentW, out desiredW, out desiredH);
                        break;
                    case DivTypes.Grid:
                        MeasureGrid(node, contentW, contentH, out desiredW, out desiredH);
                        break;
                    case DivTypes.Absolute:
                        MeasureAbsolute(node, out desiredW, out desiredH);
                        break;
                    case DivTypes.Scroll:
                    case DivTypes.Viewport:
                        MeasureScroll(node, contentW, out desiredW, out desiredH);
                        break;
                    case DivTypes.Wrap:
                        MeasureWrap(node, contentW, out desiredW, out desiredH);
                        break;
                    default:
                        MeasureBlock(node, contentW, contentH, out desiredW, out desiredH);
                        break;
                }

                desiredW += pad.Left + pad.Right;
                desiredH += pad.Top + pad.Bottom;
            }
            else
            {
                MeasureLeaf(node, availW, out desiredW, out desiredH);
                desiredW += pad.Left + pad.Right;
                desiredH += pad.Top + pad.Bottom;
            }

            node.DesiredWidth = ClampW(node, node.ExplicitWidth ?? desiredW);
            node.DesiredHeight = ClampH(node, node.ExplicitHeight ?? desiredH);
        }

        private static void MeasureLeaf(SkiaNode node, double availW, out double w, out double h)
        {
            var measureText = node.Text;
            if (string.IsNullOrEmpty(measureText) && node.IsEditable)
                measureText = " ";

            if (!string.IsNullOrEmpty(measureText))
            {
                var wrapWidth = node.ExplicitWidth
                    ?? (node.TextOverflow != TextOverflowKind.Clip && !double.IsInfinity(availW)
                        ? availW
                        : double.PositiveInfinity);
                var measured = TextMeasurer.Measure(measureText, node.FontSize, node.FontWeight, node.FontFamily, wrapWidth, node.TextOverflow);
                w = measured.Width + node.TextOffsetX;
                h = measured.Height;
                return;
            }

            w = 0;
            h = 0;
        }

        private static List<SkiaNode> VisibleChildren(SkiaNode node)
        {
            var result = new List<SkiaNode>(node.Children.Count);
            foreach (var child in node.Children)
            {
                if (child.IsVisible)
                    result.Add(child);
            }

            return result;
        }

        private static void MeasureColumn(SkiaNode node, double contentW, out double w, out double h)
        {
            var children = VisibleChildren(node);
            var maxW = 0.0;
            var totalH = 0.0;

            foreach (var child in children)
            {
                Measure(child, contentW, double.PositiveInfinity);
                maxW = Math.Max(maxW, child.DesiredWidth);
                totalH += child.DesiredHeight;
            }

            if (children.Count > 1)
                totalH += node.Spacing * (children.Count - 1);

            w = maxW;
            h = totalH;
        }

        private static void MeasureRow(SkiaNode node, double contentH, out double w, out double h)
        {
            var children = VisibleChildren(node);
            var totalW = 0.0;
            var maxH = 0.0;

            foreach (var child in children)
            {
                Measure(child, double.PositiveInfinity, contentH);
                totalW += child.DesiredWidth;
                maxH = Math.Max(maxH, child.DesiredHeight);
            }

            if (children.Count > 1)
                totalW += node.Spacing * (children.Count - 1);

            w = totalW;
            h = maxH;
        }

        private static void MeasureBlock(SkiaNode node, double contentW, double contentH, out double w, out double h)
        {
            var children = VisibleChildren(node);
            var maxW = 0.0;
            var maxH = 0.0;

            foreach (var child in children)
            {
                Measure(child, contentW, contentH);
                maxW = Math.Max(maxW, child.DesiredWidth);
                maxH = Math.Max(maxH, child.DesiredHeight);
            }

            w = maxW;
            h = maxH;
        }

        private static void MeasureAbsolute(SkiaNode node, out double w, out double h)
        {
            var maxW = 0.0;
            var maxH = 0.0;

            foreach (var child in VisibleChildren(node))
            {
                Measure(child, double.PositiveInfinity, double.PositiveInfinity);
                maxW = Math.Max(maxW, child.OffsetX + child.DesiredWidth);
                maxH = Math.Max(maxH, child.OffsetY + child.DesiredHeight);
            }

            w = maxW;
            h = maxH;
        }

        private static void MeasureScroll(SkiaNode node, double contentW, out double w, out double h)
        {
            var children = VisibleChildren(node);
            if (children.Count == 0)
            {
                w = 0;
                h = 0;
                return;
            }

            var child = children[0];
            var childAvailW = node.ExplicitWidth.HasValue ? contentW : double.PositiveInfinity;
            Measure(child, childAvailW, double.PositiveInfinity);

            w = double.IsInfinity(contentW) ? child.DesiredWidth : Math.Min(child.DesiredWidth, contentW);
            h = child.DesiredHeight;
        }

        private static void MeasureWrap(SkiaNode node, double contentW, out double w, out double h)
        {
            var children = VisibleChildren(node);
            if (children.Count == 0)
            {
                w = 0;
                h = 0;
                return;
            }

            foreach (var child in children)
                Measure(child, double.PositiveInfinity, double.PositiveInfinity);

            if (double.IsInfinity(contentW))
            {
                var totalW = 0.0;
                var maxH = 0.0;
                foreach (var child in children)
                {
                    totalW += child.DesiredWidth;
                    maxH = Math.Max(maxH, child.DesiredHeight);
                }

                w = totalW + node.Spacing * (children.Count - 1);
                h = maxH;
                return;
            }

            var lineW = 0.0;
            var lineH = 0.0;
            var totalH = 0.0;
            var firstInLine = true;

            foreach (var child in children)
            {
                var advance = (firstInLine ? 0 : node.Spacing) + child.DesiredWidth;
                if (!firstInLine && lineW + advance > contentW)
                {
                    totalH += lineH + node.Spacing;
                    lineW = 0;
                    lineH = 0;
                    firstInLine = true;
                    advance = child.DesiredWidth;
                }

                lineW += advance;
                lineH = Math.Max(lineH, child.DesiredHeight);
                firstInLine = false;
            }

            totalH += lineH;
            w = contentW;
            h = totalH;
        }

        private static void MeasureGrid(
            SkiaNode node,
            double contentW,
            double contentH,
            out double w,
            out double h)
        {
            var children = VisibleChildren(node);
            var placement = ResolvePlacement(node, children);
            var colCount = placement.ColumnCount;
            var rowCount = placement.RowCount;

            var colWidths = ResolveTracks(node.ColumnDefinitions, colCount, contentW, node.ColumnSpacing,
                index => MaxCellWidth(children, placement, index, isColumn: true));
            var rowHeights = ResolveTracks(node.RowDefinitions, rowCount, contentH, node.RowSpacing,
                index => MaxCellHeight(children, placement, index, isColumn: false));

            w = Sum(colWidths) + node.ColumnSpacing * Math.Max(0, colCount - 1);
            h = Sum(rowHeights) + node.RowSpacing * Math.Max(0, rowCount - 1);
        }

        private sealed class GridPlacement
        {
            public int ColumnCount;
            public int RowCount;
            public readonly Dictionary<SkiaNode, (int Row, int Column)> Cells = new();
        }

        private static GridPlacement ResolvePlacement(SkiaNode node, List<SkiaNode> children)
        {
            var placement = new GridPlacement();
            placement.ColumnCount = Math.Max(1, node.ColumnDefinitions.Count);

            var autoRow = 0;
            var autoColumn = 0;

            foreach (var child in children)
            {
                var hasRow = child.GridRow != 0 || HasExplicitGridPlacement(child, isRow: true);
                var hasColumn = child.GridColumn != 0 || HasExplicitGridPlacement(child, isRow: false);
                var row = hasRow ? child.GridRow : autoRow;
                var column = hasColumn ? child.GridColumn : autoColumn;

                if (!hasRow || !hasColumn)
                {
                    row = autoRow;
                    column = autoColumn;
                    autoColumn++;
                    if (autoColumn >= placement.ColumnCount)
                    {
                        autoColumn = 0;
                        autoRow++;
                    }
                }

                placement.Cells[child] = (row, column);
                placement.RowCount = Math.Max(placement.RowCount, row + Math.Max(1, child.GridRowSpan));
            }

            placement.RowCount = Math.Max(placement.RowCount, node.RowDefinitions.Count);
            if (placement.RowCount == 0 && children.Count > 0)
                placement.RowCount = autoRow + (autoColumn > 0 ? 1 : 0);

            return placement;
        }

        private static bool HasExplicitGridPlacement(SkiaNode child, bool isRow)
        {
            return isRow
                ? child.GridRow != 0 || child.GridRowSpan != 1
                : child.GridColumn != 0 || child.GridColumnSpan != 1;
        }

        private static double MaxCellWidth(
            List<SkiaNode> children,
            GridPlacement placement,
            int column,
            bool isColumn)
        {
            var max = 0.0;
            foreach (var child in children)
            {
                if (!placement.Cells.TryGetValue(child, out var cell))
                    continue;
                if (cell.Column != column)
                    continue;

                Measure(child, double.PositiveInfinity, double.PositiveInfinity);
                max = Math.Max(max, child.DesiredWidth);
            }

            return max;
        }

        private static double MaxCellHeight(
            List<SkiaNode> children,
            GridPlacement placement,
            int row,
            bool isColumn)
        {
            var max = 0.0;
            foreach (var child in children)
            {
                if (!placement.Cells.TryGetValue(child, out var cell))
                    continue;
                if (cell.Row != row)
                    continue;

                Measure(child, double.PositiveInfinity, double.PositiveInfinity);
                max = Math.Max(max, child.DesiredHeight);
            }

            return max;
        }

        private static double[] ResolveTracks(
            List<LengthValue> definitions,
            int count,
            double available,
            double spacing,
            Func<int, double> autoSize)
        {
            var tracks = new double[Math.Max(count, 0)];
            if (tracks.Length == 0)
                return tracks;

            var totalStar = 0.0;
            var fixedTotal = 0.0;

            for (var i = 0; i < tracks.Length; i++)
            {
                var definition = i < definitions.Count ? definitions[i] : LengthValue.Auto();
                switch (definition.Unit)
                {
                    case LengthUnit.Pixel:
                        tracks[i] = Math.Max(0, definition.Value);
                        fixedTotal += tracks[i];
                        break;
                    case LengthUnit.Star:
                        totalStar += definition.Value;
                        break;
                    default:
                        tracks[i] = Math.Max(0, autoSize(i));
                        fixedTotal += tracks[i];
                        break;
                }
            }

            if (totalStar > 0)
            {
                var remaining = double.IsInfinity(available)
                    ? 0
                    : Math.Max(0, available - fixedTotal - spacing * Math.Max(0, tracks.Length - 1));

                for (var i = 0; i < tracks.Length; i++)
                {
                    var definition = i < definitions.Count ? definitions[i] : LengthValue.Auto();
                    if (definition.Unit == LengthUnit.Star)
                        tracks[i] = remaining * definition.Value / totalStar;
                }
            }

            return tracks;
        }

        private static double Sum(double[] values)
        {
            var total = 0.0;
            foreach (var value in values)
                total += value;
            return total;
        }

        internal static void ArrangeNode(SkiaNode node, double x, double y, double w, double h)
        {
            node.X = (float)x;
            node.Y = (float)y;
            node.Width = (float)ClampW(node, w);
            node.Height = (float)ClampH(node, h);

            if (node.VirtualizedSource != null)
            {
                VirtualizedHost.Arrange(node);
                return;
            }

            if (node.Type != VirtualControlTypes.Div && node.Type != VirtualControlTypes.Window)
                return;

            var pad = node.Padding;
            var contentX = x + pad.Left;
            var contentY = y + pad.Top;
            var contentW = Math.Max(0, node.Width - pad.Left - pad.Right);
            var contentH = Math.Max(0, node.Height - pad.Top - pad.Bottom);

            switch (node.Kind)
            {
                case DivTypes.Column:
                    ArrangeColumn(node, contentX, contentY, contentW, contentH);
                    break;
                case DivTypes.Row:
                    ArrangeRow(node, contentX, contentY, contentW, contentH);
                    break;
                case DivTypes.Grid:
                    ArrangeGrid(node, contentX, contentY, contentW, contentH);
                    break;
                case DivTypes.Absolute:
                    ArrangeAbsolute(node, contentX, contentY);
                    break;
                case DivTypes.Scroll:
                case DivTypes.Viewport:
                    ArrangeScroll(node, contentX, contentY, contentW);
                    break;
                case DivTypes.Wrap:
                    ArrangeWrap(node, contentX, contentY, contentW);
                    break;
                default:
                    ArrangeBlock(node, contentX, contentY, contentW, contentH);
                    break;
            }
        }

        private static void ArrangeColumn(SkiaNode node, double x, double y, double contentW, double contentH)
        {
            var children = VisibleChildren(node);
            if (children.Count == 0)
                return;

            var fixedTotal = 0.0;
            var growTotal = 0.0;
            foreach (var child in children)
            {
                if (child.Grow > 0)
                    growTotal += child.Grow;
                else
                    fixedTotal += child.DesiredHeight;
            }

            fixedTotal += node.Spacing * (children.Count - 1);
            var finiteH = !double.IsInfinity(contentH);
            var remaining = finiteH ? Math.Max(0, contentH - fixedTotal) : 0;

            var finiteW = !double.IsInfinity(contentW);
            var cy = node.Padding.Top;
            foreach (var child in children)
            {
                var childW = child.ExplicitWidth ?? (finiteW ? contentW : child.DesiredWidth);
                var childH = child.Grow > 0 && finiteH && growTotal > 0
                    ? remaining * child.Grow / growTotal
                    : child.DesiredHeight;

                ArrangeNode(child, node.Padding.Left, cy, childW, childH);
                cy += child.Height + node.Spacing;
            }
        }

        private static void ArrangeRow(SkiaNode node, double x, double y, double contentW, double contentH)
        {
            var children = VisibleChildren(node);
            if (children.Count == 0)
                return;

            var fixedTotal = 0.0;
            var growTotal = 0.0;
            foreach (var child in children)
            {
                if (child.Grow > 0)
                    growTotal += child.Grow;
                else
                    fixedTotal += child.DesiredWidth;
            }

            fixedTotal += node.Spacing * (children.Count - 1);
            var finiteW = !double.IsInfinity(contentW);
            var remaining = finiteW ? Math.Max(0, contentW - fixedTotal) : 0;

            var finiteH = !double.IsInfinity(contentH);
            var cx = node.Padding.Left;
            foreach (var child in children)
            {
                var childW = child.Grow > 0 && finiteW && growTotal > 0
                    ? remaining * child.Grow / growTotal
                    : child.DesiredWidth;
                var childH = child.ExplicitHeight ?? (finiteH ? contentH : child.DesiredHeight);

                ArrangeNode(child, cx, node.Padding.Top, childW, childH);
                cx += child.Width + node.Spacing;
            }
        }

        private static void ArrangeBlock(SkiaNode node, double x, double y, double contentW, double contentH)
        {
            var finiteW = !double.IsInfinity(contentW);
            var finiteH = !double.IsInfinity(contentH);

            foreach (var child in VisibleChildren(node))
            {
                var childW = child.ExplicitWidth ?? (finiteW ? contentW : child.DesiredWidth);
                var childH = child.ExplicitHeight ?? (finiteH ? contentH : child.DesiredHeight);
                ArrangeNode(child, node.Padding.Left, node.Padding.Top, childW, childH);
            }
        }

        private static void ArrangeAbsolute(SkiaNode node, double x, double y)
        {
            foreach (var child in VisibleChildren(node))
            {
                var childW = child.ExplicitWidth ?? child.DesiredWidth;
                var childH = child.ExplicitHeight ?? child.DesiredHeight;
                ArrangeNode(child, node.Padding.Left + child.OffsetX, node.Padding.Top + child.OffsetY, childW, childH);
            }
        }

        private static void ArrangeScroll(SkiaNode node, double x, double y, double contentW)
        {
            var children = VisibleChildren(node);
            if (children.Count == 0)
                return;

            var child = children[0];
            var childW = child.ExplicitWidth ?? (double.IsInfinity(contentW) ? child.DesiredWidth : Math.Max(contentW, child.DesiredWidth));
            var childH = child.ExplicitHeight ?? child.DesiredHeight;
            node.ContentWidth = childW;
            node.ContentHeight = childH;

            var viewportW = Math.Max(0, node.Width - node.Padding.Left - node.Padding.Right);
            var viewportH = Math.Max(0, node.Height - node.Padding.Top - node.Padding.Bottom);
            node.ScrollX = ClampScroll(node.ScrollX, childW, viewportW);
            node.ScrollY = ClampScroll(node.ScrollY, childH, viewportH);

            ArrangeNode(child, node.Padding.Left - node.ScrollX, node.Padding.Top - node.ScrollY, childW, childH);
        }

        private static void ArrangeWrap(SkiaNode node, double x, double y, double contentW)
        {
            var children = VisibleChildren(node);
            if (children.Count == 0)
                return;

            var cx = node.Padding.Left;
            var cy = node.Padding.Top;
            var lineH = 0.0;
            var firstInLine = true;

            foreach (var child in children)
            {
                var advance = (firstInLine ? 0 : node.Spacing) + child.DesiredWidth;
                if (!firstInLine && !double.IsInfinity(contentW) && cx - node.Padding.Left + advance > contentW)
                {
                    cx = node.Padding.Left;
                    cy += lineH + node.Spacing;
                    lineH = 0;
                    firstInLine = true;
                    advance = child.DesiredWidth;
                }

                if (!firstInLine)
                    cx += node.Spacing;

                var childW = child.ExplicitWidth ?? child.DesiredWidth;
                var childH = child.ExplicitHeight ?? child.DesiredHeight;
                ArrangeNode(child, cx, cy, childW, childH);

                cx += child.Width;
                lineH = Math.Max(lineH, child.Height);
                firstInLine = false;
            }
        }

        private static void ArrangeGrid(SkiaNode node, double x, double y, double contentW, double contentH)
        {
            var children = VisibleChildren(node);
            if (children.Count == 0)
                return;

            var placement = ResolvePlacement(node, children);
            var colWidths = ResolveTracks(node.ColumnDefinitions, placement.ColumnCount, contentW, node.ColumnSpacing,
                index => MaxCellWidth(children, placement, index, isColumn: true));
            var rowHeights = ResolveTracks(node.RowDefinitions, placement.RowCount, contentH, node.RowSpacing,
                index => MaxCellHeight(children, placement, index, isColumn: false));

            var colX = new double[colWidths.Length];
            var accX = node.Padding.Left;
            for (var i = 0; i < colWidths.Length; i++)
            {
                colX[i] = accX;
                accX += colWidths[i] + node.ColumnSpacing;
            }

            var rowY = new double[rowHeights.Length];
            var accY = node.Padding.Top;
            for (var i = 0; i < rowHeights.Length; i++)
            {
                rowY[i] = accY;
                accY += rowHeights[i] + node.RowSpacing;
            }

            foreach (var child in children)
            {
                if (!placement.Cells.TryGetValue(child, out var cell))
                    continue;

                var colSpan = Math.Min(child.GridColumnSpan, colWidths.Length - cell.Column);
                var rowSpan = Math.Min(child.GridRowSpan, rowHeights.Length - cell.Row);

                var cellW = 0.0;
                for (var i = 0; i < colSpan; i++)
                    cellW += colWidths[cell.Column + i];
                cellW += node.ColumnSpacing * Math.Max(0, colSpan - 1);

                var cellH = 0.0;
                for (var i = 0; i < rowSpan; i++)
                    cellH += rowHeights[cell.Row + i];
                cellH += node.RowSpacing * Math.Max(0, rowSpan - 1);

                ArrangeNode(child, colX[cell.Column], rowY[cell.Row],
                    child.ExplicitWidth ?? cellW,
                    child.ExplicitHeight ?? cellH);
            }
        }

        public static double ClampScroll(double offset, double contentSize, double viewportSize)
        {
            return Math.Max(0, Math.Min(offset, Math.Max(0, contentSize - viewportSize)));
        }

        private static double ClampW(SkiaNode node, double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                value = 0;

            if (node.MinWidth.HasValue)
                value = Math.Max(value, node.MinWidth.Value);
            if (node.MaxWidth.HasValue)
                value = Math.Min(value, node.MaxWidth.Value);

            return Math.Max(0, value);
        }

        private static double ClampH(SkiaNode node, double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                value = 0;

            if (node.MinHeight.HasValue)
                value = Math.Max(value, node.MinHeight.Value);
            if (node.MaxHeight.HasValue)
                value = Math.Min(value, node.MaxHeight.Value);

            return Math.Max(0, value);
        }
    }
}
