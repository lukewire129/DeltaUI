using Nuri.WPF;
using HelloNuri.Components;

namespace HelloNuri;

internal static class Program
{
    private static void Main()
    {
        NuriApplication.Run<AppComponent>("Hello Nuri", width: 480, height: 360);
    }
}
