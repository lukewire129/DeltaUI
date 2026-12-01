using Nuri.UI.Dsl;
using Nuri.VirtualDom;

namespace Nuri.Avalonia
{
    public static class VirtualEntryAdapter
    {
        public static VirtualEntry ToVirtualEntry(this IElement element)
        {
            return VirtualEntryBuilder.ToVirtualEntry(element);
        }
    }
}
