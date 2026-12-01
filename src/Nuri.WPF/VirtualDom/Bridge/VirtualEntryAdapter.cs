using Nuri.UI.Dsl;
using Nuri.VirtualDom;

namespace Nuri.WPF
{
    public static class VirtualEntryAdapter
    {
        public static VirtualEntry ToVirtualEntry(this IElement element)
        {
            return VirtualEntryBuilder.ToVirtualEntry(element);
        }
    }
}
