using Nuri.UI.Dsl;

namespace Template.Avalonia.Components;

public sealed class CounterComponent : Component
{
    public override IElement Render()
    {
        var (count, setCount) = useState(0);

        return
            Div(
                Button($"Count: {count}", () => setCount(current => current + 1)),
                Button("Reset", () => setCount(_ => 0))
            )
            .Padding(24);
    }
}
