using System;
using System.Collections.Generic;
using Nuri.UI;
using Nuri.UI.Dsl;
using Nuri.UI.Styles;
using Nuri.UI.Values;

namespace Nuri.VirtualDom
{
    public static class VirtualEntryBuilder
    {
        public static VirtualEntry ToVirtualEntry(IElement element)
        {
            if (element == null)
                throw new ArgumentNullException(nameof(element));

            if (element is Component component)
                return ToVirtualEntry(component);

            StyleManager.Apply(element);

            List<KeyValuePair<string, object?>>? properties = null;
            if (element.Properties.Count > 0)
            {
                properties = new List<KeyValuePair<string, object?>>(element.Properties.Count);
                foreach (var property in element.Properties)
                    properties.Add(new KeyValuePair<string, object?>(property.Key, property.Value));
            }

            List<KeyValuePair<string, object?>>? animations = null;
            if (element.Animations.Count > 0)
            {
                animations = new List<KeyValuePair<string, object?>>(element.Animations.Count);
                foreach (var animation in element.Animations)
                    animations.Add(new KeyValuePair<string, object?>(animation.Key, animation.Value));
            }

            List<VirtualEntry>? children = null;
            if (element.Children.Count > 0)
            {
                children = new List<VirtualEntry>(element.Children.Count);
                foreach (var child in element.Children)
                    children.Add(ToVirtualEntry(child));
            }

            List<KeyValuePair<string, object?>>? events = null;
            var eventCount = element.Events.Count + element.VirtualEvents.Count;
            if (eventCount > 0)
            {
                events = new List<KeyValuePair<string, object?>>(eventCount);
                foreach (var evt in element.Events)
                    events.Add(new KeyValuePair<string, object?>(evt.Key, evt.Value));
                foreach (var evt in element.VirtualEvents)
                    events.Add(new KeyValuePair<string, object?>(evt.Key, evt.Value));
            }

            var entry = new VirtualEntry(
                element.Type,
                kind: element.Kind,
                key: GetKey(element.Key, element.Name),
                properties: properties,
                events: events,
                animations: animations,
                children: children);

            return entry.WithIdentity(
                string.IsNullOrWhiteSpace(element.Id) ? "0" : element.Id,
                element.ParentId,
                rewriteChildren: false);
        }

        public static IElement RenderComponentSubtree(Component component, string componentId, string? parentId)
        {
            if (component == null)
                throw new ArgumentNullException(nameof(component));

            component.Id = componentId;
            component.ParentId = parentId ?? string.Empty;
            component.ResetStateIndexForRender();
            var rendered = component.Render();
            component.CompleteRenderHooks();

            PropagateComponentMetadata(component, rendered);

            var renderedId = GetRenderedRootId(component, rendered);
            rendered.ParentId = component.ParentId;
            rendered.Id = renderedId;
            ElementTree<IElement, AnimationValue>.AssignDescendantIds(renderedId, rendered);
            return rendered;
        }

        private static VirtualEntry ToVirtualEntry(Component component)
        {
            component.ResetStateIndexForRender();
            var rendered = component.Render();
            component.CompleteRenderHooks();

            PropagateComponentMetadata(component, rendered);

            var renderedId = GetRenderedRootId(component, rendered);
            rendered.ParentId = component.ParentId;
            rendered.Id = renderedId;
            ElementTree<IElement, AnimationValue>.AssignDescendantIds(renderedId, rendered);

            return ToVirtualEntry(rendered).WithComponentId(component.Id);
        }

        private static void PropagateComponentMetadata(Component component, IElement rendered)
        {
            foreach (var property in component.Properties)
            {
                if (!rendered.Properties.ContainsKey(property.Key))
                    rendered.Properties[property.Key] = property.Value;
            }

            if (string.IsNullOrWhiteSpace(rendered.StyleName) && !string.IsNullOrWhiteSpace(component.StyleName))
                rendered.StyleName = component.StyleName;

            if (string.IsNullOrWhiteSpace(rendered.Key) && !string.IsNullOrWhiteSpace(component.Key))
                rendered.Key = component.Key;
        }

        private static string GetRenderedRootId(Component component, IElement rendered)
        {
            if (!string.IsNullOrWhiteSpace(component.Key)
                && string.Equals(component.Key, rendered.Key, StringComparison.Ordinal))
                return component.Id;

            return !string.IsNullOrWhiteSpace(rendered.Key)
                ? component.Id + "#key:" + rendered.Key
                : component.Id;
        }

        private static string? GetKey(string key, string name)
        {
            if (!string.IsNullOrWhiteSpace(key))
                return key;

            return string.IsNullOrWhiteSpace(name) ? null : name;
        }
    }
}
