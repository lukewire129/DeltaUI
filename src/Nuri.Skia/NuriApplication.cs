using Nuri.Skia.Win32;
using Nuri.UI.Dsl;

namespace Nuri.Skia
{
    public static class NuriApplication
    {
        public static void Run<TComponent>(string title, double width = 800, double height = 600)
            where TComponent : Component, new()
        {
            using var window = new Win32Window(title, (int)width, (int)height);
            using var root = SkiaRoot.Initialize(new TComponent(), window);

            window.Show();
            Win32MessageLoop.Run();
        }

        public static SkiaRoot InitializeHeadless(IElement rootElement, double width, double height)
        {
            var root = SkiaRoot.Initialize(rootElement, window: null);
            root.Arrange(width, height);
            return root;
        }
    }
}
