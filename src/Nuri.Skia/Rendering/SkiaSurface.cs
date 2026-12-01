using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Nuri.Skia.Win32;
using SkiaSharp;

namespace Nuri.Skia.Rendering
{
    public sealed class SkiaSurface : IDisposable
    {
        private SKBitmap? _bitmap;
        private SKSurface? _surface;
        private SKCanvas? _canvas;
        private bool _disposed;

        public SKCanvas? Canvas => _canvas;
        public int Width { get; private set; }
        public int Height { get; private set; }

        public bool EnsureSurface(int width, int height)
        {
            if (width <= 0 || height <= 0)
                return false;

            if (_surface != null && Width == width && Height == height)
                return false;

            _surface?.Dispose();
            _bitmap?.Dispose();

            _bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque);
            var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque);
            _surface = SKSurface.Create(info, _bitmap.GetPixels(), _bitmap.RowBytes);

            if (_surface == null)
            {
                Debug.WriteLine($"[Nuri.Skia] Failed to create SKSurface: {width}x{height}");
                _canvas = null;
                return false;
            }

            _canvas = _surface.Canvas;
            Width = width;
            Height = height;

            Debug.WriteLine($"[Nuri.Skia] SKSurface created: {width}x{height}");
            return true;
        }

        public void Clear(SKColor color)
        {
            _canvas?.Clear(color);
        }

        public void Flush()
        {
            _surface?.Flush();
        }

        public bool Present(nint hdc)
        {
            return Present(hdc, 0, 0, Width, Height);
        }

        public bool Present(nint hdc, int x, int y, int width, int height)
        {
            if (_bitmap == null || Width <= 0 || Height <= 0)
                return false;

            var clampedX = Math.Max(0, x);
            var clampedY = Math.Max(0, y);
            var clampedRight = Math.Min(Width, x + width);
            var clampedBottom = Math.Min(Height, y + height);
            var clampedWidth = clampedRight - clampedX;
            var clampedHeight = clampedBottom - clampedY;

            if (clampedWidth <= 0 || clampedHeight <= 0)
                return true;

            var info = new NativeMethods.BITMAPINFO
            {
                Header = new NativeMethods.BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<NativeMethods.BITMAPINFOHEADER>(),
                    biWidth = Width,
                    biHeight = -Height,
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0,
                    biSizeImage = 0,
                    biXPelsPerMeter = 0,
                    biYPelsPerMeter = 0,
                    biClrUsed = 0,
                    biClrImportant = 0
                },
                Colors = 0
            };

            var lines = NativeMethods.SetDIBitsToDevice(
                hdc,
                clampedX, clampedY,
                (uint)clampedWidth, (uint)clampedHeight,
                clampedX, clampedY,
                (uint)clampedY, (uint)clampedHeight,
                _bitmap.GetPixels(),
                ref info,
                0);

            if (lines != clampedHeight)
                Debug.WriteLine($"[Nuri.Skia] Present drew {lines}/{clampedHeight} lines (error={Marshal.GetLastWin32Error()})");

            return lines == clampedHeight;
        }

        public SKColor GetPixel(int x, int y)
        {
            if (_bitmap == null || x < 0 || y < 0 || x >= Width || y >= Height)
                return SKColors.Transparent;

            return _bitmap.GetPixel(x, y);
        }

        public SKImage? Snapshot()
        {
            return _surface?.Snapshot();
        }

        public bool SaveToFile(string path)
        {
            if (_surface == null)
                return false;

            try
            {
                using var image = _surface.Snapshot();
                using var data = image.Encode(SKEncodedImageFormat.Png, 100);
                using var stream = System.IO.File.OpenWrite(path);
                data.SaveTo(stream);
                Debug.WriteLine($"[Nuri.Skia] Surface saved to {path}");
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Nuri.Skia] Failed to save surface: {ex.Message}");
                return false;
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _canvas = null;
            _surface?.Dispose();
            _surface = null;
            _bitmap?.Dispose();
            _bitmap = null;
            Debug.WriteLine("[Nuri.Skia] SkiaSurface disposed");
        }
    }
}
